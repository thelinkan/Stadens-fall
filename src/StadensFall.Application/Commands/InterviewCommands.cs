using System.Collections.Immutable;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;

namespace StadensFall.Application.Commands;

/// <summary>
/// The single commit of one accepted interview turn (task 3.10 [M02-W04], R40.2, R40.6, R40.7, R40.9, R42.1 to R42.3, R9.2, R9.9, R37.7). It is the ONLY way an interview changes state: it replaces and
/// absorbs the M01 stand-in <c>RecordAuthoredStatement</c> (Owner decision 2026-12-30, M01-GATE question 1, option (a)).
/// <para>
/// <b>What it takes.</b> The interviewee, the turn identity (<see cref="TurnCommitId"/>, the idempotency key), the validated interpretation of the Player's text, the
/// <see cref="ResponsePlan"/> that Game_Core selected before any wording, and the answer of every unit exactly as it was delivered. It takes no model output of its own: a delivered text is
/// data, and the handler validates it again with the session's <see cref="IAnswerValidator"/> against the plan (it never trusts that the caller did). A technical state is not committable
/// and has no representation here: a turn that was not delivered is never sent.
/// </para>
/// <para>
/// <b>What it does, once.</b> For every unit whose meaning asserts something it builds the <see cref="Statement"/> <b>from the authored entry only</b> (speaker, assertions, assertion mode and the entry
/// identity, checked with <see cref="PniEntry.Permits"/>), never from the delivered text, and only for an entry whose assertions all have authored wording in the delivered answer. It appends the
/// statements, lets the Player learn them (<see cref="PlayerKnownStatements"/>, the only path besides a transcript acquisition), records the Player's claims as "the Player made this claim" and nothing
/// else, steps the interpersonal state by the provisional Core table (at most one level, and none for a turn that classifies as nothing), remembers the turn in the interview and appends the exact
/// delivered text to the transcript. Committing the same turn again changes nothing. A withholding person records nothing (the omission-statement question is open). A repeated question about an
/// entry that was already recorded records no second statement (the earlier one stands, provisional, see the tracker).
/// </para>
/// <para>
/// <b>Rejection.</b> Every check runs before the first change, so a rejected commit changes nothing (R16.3, R40.7). The Player sees only the common <see cref="RejectionReason"/>. The cause goes to
/// <see cref="ICommandDiagnostics"/>.
/// </para>
/// </summary>
public sealed record CommitInterviewTurn(
    CommandId Id,
    SessionToken Session,
    TurnCommitId Turn,
    Reference<PersonKind> Interviewee,
    ValidatedInterpretation Interpretation,
    ResponsePlan Plan,
    IReadOnlyList<DeliveredUnit> Delivered,
    ValidationContext Context,
    IReadOnlyList<PlayerAction>? Actions = null,
    IReadOnlyList<RecordId>? PresentedRecords = null,
    IReadOnlyList<StatementId>? PresentedStatements = null,
    EntityIdentity? Occasion = null) : ICommand;

internal sealed class CommitInterviewTurnHandler : ICommandHandler<CommitInterviewTurn>
{
    public CommandResult Handle(CommitInterviewTurn command, ISessionMutator session)
    {
        if (command.Interviewee is null || command.Interpretation is null || command.Plan is null || command.Delivered is null || command.Context is null
            || string.IsNullOrWhiteSpace(command.Turn.Value))
        {
            session.Reject(command.Id, nameof(CommitInterviewTurn), "A required part of the commit is missing.");
            return CommandResult.Rejected(RejectionReason.InvalidRequest);
        }

        if (session.Interviews is not { } interviews || session.AuthoredNarratives is not { } narratives)
        {
            session.Reject(command.Id, nameof(CommitInterviewTurn), "The session has no interview state or no authored narratives.");
            return CommandResult.Rejected(RejectionReason.NotAvailable);
        }

        // Idempotent: the same turn again changes nothing and returns what the first commit returned (R40.6).
        if (interviews.Committed(command.Turn) is { } earlier)
        {
            return CommandResult.Accepted(output: new CommandOutput.TurnCommitted(earlier.NewStatements));
        }

        var units = command.Interpretation.Units;
        if (command.Plan.Units.Length != units.Length || command.Plan.Units.Select(u => u.UnitIndex).Order().SequenceEqual(units.Select(u => u.Index).Order()) is false
            || command.Delivered.Count != units.Length || command.Delivered.Any(d => d is null) || command.Delivered.Select(d => d.UnitIndex).Distinct().Count() != units.Length)
        {
            session.Reject(command.Id, nameof(CommitInterviewTurn), "The interpretation, the plan and the delivered answers do not describe the same units.");
            return CommandResult.Rejected(RejectionReason.InvalidRequest);
        }

        var shaped = CooperationShaping.Shape(command.Plan, interviews.Interpersonal.For(command.Interviewee));
        var said = new List<(int Unit, PniEntry Entry, Statement? Recorded)>();
        var unitFacts = new List<(int Unit, string Words, DeliveredUnit Delivered, ImmutableArray<PniEntryId> PermittedBy, PropositionId? Topic)>();
        foreach (var unit in units)
        {
            var delivered = command.Delivered.Single(d => d.UnitIndex == unit.Index);
            var plan = command.Plan.ForUnit(unit.Index)!;
            var shapedUnit = shaped.Units.Single(s => s.UnitIndex == unit.Index);
            if (!KindFits(plan.Meaning, delivered.Kind))
            {
                session.Reject(command.Id, nameof(CommitInterviewTurn), $"Unit {unit.Index}: the kind of delivery does not fit the meaning.");
                return CommandResult.Rejected(RejectionReason.InvalidRequest);
            }

            var validation = session.AnswerValidator.Validate(shapedUnit, delivered.Text, command.Context);
            if (!validation.IsValid)
            {
                session.Reject(command.Id, nameof(CommitInterviewTurn), $"Unit {unit.Index}: the delivered answer fails validation: " + string.Join(", ", validation.Findings.Select(f => f.Kind)));
                return CommandResult.Rejected(RejectionReason.NotPossible);
            }

            var permittedBy = ImmutableArray<PniEntryId>.Empty;
            PropositionId? topic = null;
            if (plan.Meaning is ResponseMeaning.Assert assertion)
            {
                permittedBy = assertion.Entries;

                // Defence in depth: the plan may assert only what the authored entries list, and its wording may be only about that. A plan that names more is not Game_Core's plan.
                var listed = assertion.Entries.Select(narratives.Find).Where(e => e is not null).SelectMany(e => e!.Asserts).ToHashSet();
                if (assertion.Content.Any(a => !listed.Contains(a)) || assertion.Required.Concat(assertion.Optional).Any(f => !assertion.Content.Contains(f.About)))
                {
                    session.Reject(command.Id, nameof(CommitInterviewTurn), $"Unit {unit.Index}: the plan asserts or words something that its entries do not list.");
                    return CommandResult.Rejected(RejectionReason.NotPossible);
                }

                foreach (var entryId in assertion.Entries)
                {
                    var entry = narratives.Find(entryId);
                    if (entry is null || !entry.Person.Equals(command.Interviewee) || entry.Permission != DisclosurePermission.Disclose || entry.Asserts.IsEmpty
                        || entry.Asserts.Any(a => !assertion.Content.Contains(a)) || assertion.Basis.Where(b => entry.Asserts.Contains(b.Content)).Any(b => b.Mode != entry.Mode))
                    {
                        session.Reject(command.Id, nameof(CommitInterviewTurn), $"Unit {unit.Index}: the entry {entryId} is unknown, belongs to another person, does not permit disclosure or is not what the plan asserts.");
                        return CommandResult.Rejected(RejectionReason.NotPossible);
                    }

                    topic ??= entry.Topic;

                    // Only an entry whose assertions all have authored wording in the delivered answer is said. An assertion without wording is never said, recorded or implied (R38.13, R40.13).
                    if (entry.Asserts.Any(a => assertion.Required.All(r => r.About != a)))
                    {
                        continue;
                    }

                    said.Add((unit.Index, entry, session.FindRecordedStatement(entry.Id)));
                }
            }

            unitFacts.Add((unit.Index, unit.Span, delivered, permittedBy, topic));
        }

        // Every check has passed. The changes follow, in the one serialised call. The statement is built from the authored entry only, with an identity allocated now, so a rejected commit
        // allocates nothing.
        var events = new List<DomainEvent>();
        var statementOfEntry = new Dictionary<PniEntryId, Statement>();
        var newStatements = ImmutableArray.CreateBuilder<StatementId>();
        foreach (var (_, entry, recorded) in said)
        {
            if (recorded is not null)
            {
                statementOfEntry[entry.Id] = recorded;
                continue;
            }

            if (statementOfEntry.ContainsKey(entry.Id))
            {
                continue;
            }

            // Task 3.12 (Owner decision 2027-01-01): a change of account, a partial admission and a confession are each a NEW statement built from their own authored entry, exactly like any
            // other. When the entry explicitly replaces an earlier account (<see cref="PniEntry.Replaces"/>) and a statement of that account was actually RECORDED, the new statement supersedes it:
            // the earlier statement and its transcript stay unchanged, and the link is the one the Player's statement projections already show. An account that was never spoken has no statement,
            // so nothing is fabricated and no link is set. A statement that is already superseded is not superseded twice.
            StatementId? supersedes = null;
            if (entry.Replaces is { } replacedId
                && narratives.Find(replacedId) is { } replacedEntry
                && AccountTransitions.Replaced(entry, [replacedEntry]) is not null
                && session.FindSupersedable(replacedId) is { } previous)
            {
                supersedes = previous.Id;
            }

            var statement = new Statement(
                session.NewStatementId(),
                entry.Person,
                StatementKind.Assertion,
                entry.Asserts,
                Known.Unknown<TimeKnown>(),
                session.Now,
                session.StatedCertainty.For(entry),
                entry.Mode,
                supersedes,
                permittedBy: entry.Id,
                occasion: command.Occasion);
            if (!entry.Permits(statement) || session.RecordHeardStatement(statement) != StatementAppendOutcome.Appended)
            {
                throw new InvalidOperationException("A statement built from its own entry was refused. This is a programming error, and nothing is hidden.");
            }

            statementOfEntry[entry.Id] = statement;
            newStatements.Add(statement.Id);
            events.Add(new DomainEvent.StatementRecorded(statement.Id, statement.Speaker));
        }

        var transcriptUnits = unitFacts.Select(f => new TranscriptUnit(
            f.Unit,
            f.Words,
            f.Delivered.Text,
            f.Delivered.Kind,
            f.PermittedBy,
            f.Topic,
            [.. said.Where(s => s.Unit == f.Unit).Select(s => statementOfEntry[s.Entry.Id].Id).Distinct()])).ToList();

        var interview = interviews.SessionFor(command.Interviewee);
        foreach (var unit in units.Where(u => u.Intent == UnitIntent.Assertion))
        {
            ConversationAcquisition.RecordPlayerClaim(interview, command.Interviewee, unit, interviews.Claims, session.Now, command.Occasion);
        }

        var approaches = InterpersonalRules.Classify(command.Interpretation, command.Actions);
        interviews.Interpersonal.CommitAcceptedTurn(command.Interviewee, command.Turn, InterpersonalRules.Step(approaches, interviews.Approaches));
        interview.RememberTurn(command.Interpretation);
        interviews.Transcripts.Append(new TranscriptTurn(
            command.Turn,
            command.Interviewee,
            session.Now,
            command.Interpretation.PlayerText,
            [.. transcriptUnits.OrderBy(t => t.UnitIndex)],
            [.. command.PresentedRecords ?? []],
            [.. command.PresentedStatements ?? []],
            command.Occasion));
        var created = newStatements.ToImmutable();
        interviews.MarkCommitted(command.Turn, new CommittedTurn(created));
        events.Add(new DomainEvent.InterviewTurnCommitted(command.Interviewee));
        return CommandResult.Accepted(events, new CommandOutput.TurnCommitted(created));
    }

    private static bool KindFits(ResponseMeaning meaning, DeliveryKind kind) => meaning switch
    {
        ResponseMeaning.Assert => kind is DeliveryKind.ProviderWording or DeliveryKind.AuthoredFragments,
        ResponseMeaning.Clarify => kind is DeliveryKind.ProviderWording or DeliveryKind.Clarification,
        _ => kind is DeliveryKind.ProviderWording or DeliveryKind.NeutralResponse,
    };
}
