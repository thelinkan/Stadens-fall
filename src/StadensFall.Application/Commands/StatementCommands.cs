using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Application.Commands;

/// <summary>
/// The authored Permitted_Narrative_Information of the active Mystery as the session may read it (task 2.34, Owner decision 2026-12-30). It is a read-only snapshot of values
/// that the caller builds from the locked content, in the same way as <see cref="CaseEvaluationAccess"/> and <see cref="ArchiveAccess"/> are supplied. A handler can look an
/// entry up by person and topic. It cannot add, change or remove one, and it never holds anything that dialogue generated (R40.10).
/// </summary>
public sealed class AuthoredNarrativeAccess
{
    private readonly ImmutableArray<PniEntry> _entries;

    public AuthoredNarrativeAccess(IEnumerable<PniEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        _entries = [.. entries];
    }

    internal IReadOnlyList<PniEntry> For(Reference<PersonKind> person, PropositionId topic) =>
        [.. _entries.Where(e => e.Person.Equals(person) && e.Topic.Equals(topic))];
}

/// <summary>
/// Records what a person authored-ly discloses about a topic as a statement that the Player has heard (R9.2, R9.4, R9.9, R16.2, R16.6). It is the minimal M01 command that lets
/// the investigation loop obtain a statement through the one serialised session path before the interview command exists.
/// <para>
/// <b>What it does.</b> The handler finds the authored narrative entry for <paramref name="Person"/> and <paramref name="Topic"/> and requires that exactly one such entry
/// exists, that it has the <see cref="DisclosurePermission.Disclose"/> permission and that it has no condition (a condition cannot be evaluated before the scenario tasks, so a
/// conditional entry is not recorded). It then builds the <see cref="Statement"/> <b>from the authored entry only</b>: speaker, assertions, assertion mode and the entry identity. It never
/// takes text from a reply, so dialogue can neither invent a case fact nor change what is recorded. The statement is appended to the <see cref="StatementLog"/> and the Player learns
/// it (<see cref="PlayerKnownStatements"/>) in the same call. Asking the same person about the same topic again records nothing new and returns the earlier statement.
/// </para>
/// <para>
/// <b>Rejection.</b> A missing argument is an invalid request. A session without authored narratives, an unknown person or topic, a missing entry and a withholding entry are all
/// rejected with the same <see cref="RejectionReason.NotAvailable"/> and no state change, so the Player cannot tell a withholding person from one without an entry. The cause goes only to
/// <see cref="ICommandDiagnostics"/>.
/// </para>
/// <para>
/// <b>Not an interview.</b> The command has no cooperation, mood, time cost, transcript or omission statement. Those belong to the interview command (task 3.10, in-world task 7.5), which
/// replaces or absorbs this command. The time of the statement is the session time and the time it claims is unknown. The stated certainty is a fixed M01 mapping of the assertion mode
/// (observation high, report medium, an authored lie certain, a belief low), which task 3.10 decides properly.
/// </para>
/// </summary>
public sealed record RecordAuthoredStatement(CommandId Id, SessionToken Session, Reference<PersonKind> Person, PropositionId Topic) : ICommand;

internal sealed class RecordAuthoredStatementHandler : ICommandHandler<RecordAuthoredStatement>
{
    public CommandResult Handle(RecordAuthoredStatement command, ISessionMutator session)
    {
        if (command.Person is null || command.Topic is null)
        {
            session.Reject(command.Id, nameof(RecordAuthoredStatement), "Person or topic missing.");
            return CommandResult.Rejected(RejectionReason.InvalidRequest);
        }

        if (session.AuthoredNarratives is not { } narratives)
        {
            session.Reject(command.Id, nameof(RecordAuthoredStatement), "The session has no authored narratives.");
            return CommandResult.Rejected(RejectionReason.NotAvailable);
        }

        var entries = narratives.For(command.Person, command.Topic);
        if (entries.Count != 1)
        {
            session.Reject(command.Id, nameof(RecordAuthoredStatement), entries.Count == 0 ? "No authored entry for this person and topic." : "More than one authored entry for this person and topic.");
            return CommandResult.Rejected(RejectionReason.NotAvailable);
        }

        var entry = entries[0];
        if (entry.Permission != DisclosurePermission.Disclose || entry.Condition is not null || entry.Asserts.IsEmpty != (entry.Mode == AssertionMode.Omission))
        {
            session.Reject(command.Id, nameof(RecordAuthoredStatement), "The authored entry withholds, is conditional or is not a statement.");
            return CommandResult.Rejected(RejectionReason.NotAvailable);
        }

        // Asking again records nothing new: no id is allocated and nothing changes.
        if (session.FindRecordedStatement(entry.Id) is { } earlier)
        {
            return CommandResult.Accepted(output: new CommandOutput.StatementHeard(earlier.Id, earlier.Speaker));
        }

        var statement = new Statement(
            session.NewStatementId(),
            entry.Person,
            StatementKind.Assertion,
            entry.Asserts,
            Known.Unknown<StadensFall.Core.Time.TimeKnown>(),
            session.Now,
            StatedCertaintyOf(entry.Mode),
            entry.Mode,
            permittedBy: entry.Id);
        if (session.RecordHeardStatement(statement) != StatementAppendOutcome.Appended)
        {
            session.Reject(command.Id, nameof(RecordAuthoredStatement), "The statement log refused the statement.");
            return CommandResult.Rejected(RejectionReason.NotPossible);
        }

        return CommandResult.Accepted([new DomainEvent.StatementRecorded(statement.Id, statement.Speaker)], new CommandOutput.StatementHeard(statement.Id, statement.Speaker));
    }

    private static Certainty StatedCertaintyOf(AssertionMode mode) => mode switch
    {
        AssertionMode.Observation => Certainty.High,
        AssertionMode.Report => Certainty.Medium,
        AssertionMode.IntentionallyContraryToBelief => Certainty.Certain,
        _ => Certainty.Low,
    };
}
