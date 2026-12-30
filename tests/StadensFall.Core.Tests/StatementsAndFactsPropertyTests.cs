using CsCheck;
using StadensFall.Application.Commands;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Property 1: Statements do not alter objective facts. Validates R9.2, R9.4, R9.9.
/// Commands cover statement, correction, retraction and authored lie. Task 2.20 adds the presentation commands
/// (<c>PresentRecord</c>, <c>PresentStatement</c>) together with acquisition and reading, in a second property that runs
/// them through a real <see cref="GameSession"/> (see <see cref="Property_1_presentation_commands_do_not_alter_facts_or_statements"/>).
/// </summary>
public class StatementsAndFactsPropertyTests
{
    private const int PropositionCount = 4;
    private const int SpeakerCount = 3;

    private enum CommandKind
    {
        Statement,
        Correction,
        Retraction,
        AuthoredLie,
    }

    private sealed record Command(CommandKind Kind, int Speaker, int Proposition, bool Affirms, AssertionMode Mode);

    private sealed record InitialEvent(int Proposition, bool Truth, EventProvenance Provenance);

    private static readonly Gen<Command> CommandGen = Gen.Select(
        Gen.Int[0, 3], Gen.Int[0, SpeakerCount - 1], Gen.Int[0, PropositionCount - 1], Gen.Bool, Gen.Int[0, 3],
        (kind, speaker, prop, affirms, mode) => new Command(
            (CommandKind)kind,
            speaker,
            prop,
            affirms,
            mode switch
            {
                0 => AssertionMode.Observation,
                1 => AssertionMode.Belief,
                2 => AssertionMode.Report,
                _ => AssertionMode.IntentionallyContraryToBelief,
            }));

    private static readonly Gen<InitialEvent> InitialEventGen = Gen.Select(
        Gen.Int[0, PropositionCount - 1], Gen.Bool, Gen.Int[0, 3],
        (prop, truth, provenance) => new InitialEvent(prop, truth, (EventProvenance)provenance));

    private static PropositionId Prop(int i) => Info.Prop("p" + i);

    private static Reference<PersonKind> Speaker(int i) => Info.Person("s" + i);

    private static WorldFacts BuildWorld(IReadOnlyList<InitialEvent> events)
    {
        var facts = new WorldFacts();
        for (var i = 0; i < events.Count; i++)
        {
            facts.Apply(Info.WorldEvent(Info.Event("init" + i), events[i].Provenance, Info.Set(Prop(events[i].Proposition), events[i].Truth)));
        }

        return facts;
    }

    private static (Known<bool> Truth, FactRecord? Record)[] Snapshot(WorldFacts facts) =>
        [.. Enumerable.Range(0, PropositionCount).Select(i => (facts.Truth(Prop(i)), facts.Record(Prop(i))))];

    private static bool SameSnapshot(WorldFacts facts, (Known<bool> Truth, FactRecord? Record)[] before, IReadOnlyList<WorldEvent> appliedBefore) =>
        Snapshot(facts).SequenceEqual(before) && facts.AppliedEvents.SequenceEqual(appliedBefore);

    /// <summary>Runs one command against the log. Returns the statement appended, or null when nothing applies.</summary>
    private static Statement? Run(Command c, int index, WorldFacts facts, StatementLog log, out Statement? corrected)
    {
        corrected = null;
        var speaker = Speaker(c.Speaker);
        var id = 1000 + index;
        var madeAt = 1000 + index;
        var occasion = EntityIdentity.From(Info.Authored("test:interview/i" + index));
        var proposition = Prop(c.Proposition);
        var standing = log.StandingStatementsBy(speaker).LastOrDefault();

        Statement statement;
        switch (c.Kind)
        {
            case CommandKind.Correction when standing is not null:
                statement = new Statement(Info.Stmt(id), speaker, StatementKind.Assertion,
                    [new Assertion(proposition, c.Affirms ? Polarity.Affirms : Polarity.Denies)],
                    Known.Unknown<StadensFall.Core.Time.TimeKnown>(), Info.At(madeAt), Certainty.Medium, AssertionMode.Belief,
                    supersedes: standing.Id, occasion: occasion);
                corrected = standing;
                break;
            case CommandKind.Retraction when standing is not null:
                statement = new Statement(Info.Stmt(id), speaker, StatementKind.Retraction, [],
                    Known.Unknown<StadensFall.Core.Time.TimeKnown>(), Info.At(madeAt), Certainty.Medium, AssertionMode.Belief,
                    supersedes: standing.Id, occasion: occasion);
                corrected = standing;
                break;
            case CommandKind.AuthoredLie:
                // Contradicts the objective truth where one is known, so the lie really is a lie.
                var polarity = facts.Truth(proposition).TryGetValue(out var truth)
                    ? (truth ? Polarity.Denies : Polarity.Affirms)
                    : (c.Affirms ? Polarity.Affirms : Polarity.Denies);
                statement = new Statement(Info.Stmt(id), speaker, StatementKind.Assertion, [new Assertion(proposition, polarity)],
                    Known.Unknown<StadensFall.Core.Time.TimeKnown>(), Info.At(madeAt), Certainty.High,
                    AssertionMode.IntentionallyContraryToBelief,
                    permittedBy: new PniEntryId(Info.Authored("test:pni/lie" + index)), occasion: occasion);
                break;
            default:
                statement = new Statement(Info.Stmt(id), speaker, StatementKind.Assertion,
                    [new Assertion(proposition, c.Affirms ? Polarity.Affirms : Polarity.Denies)],
                    Known.Unknown<StadensFall.Core.Time.TimeKnown>(), Info.At(madeAt), Certainty.Medium, c.Mode, occasion: occasion);
                break;
        }

        return log.Append(statement) == StatementAppendOutcome.Appended ? statement : null;
    }

    /// <summary>**Validates: Requirements R9.2, R9.4, R9.9**</summary>
    [Fact]
    public void Property_1_statements_do_not_alter_objective_facts_and_every_statement_is_retained()
    {
        Gen.Select(InitialEventGen.List[0, 6], CommandGen.List[1, 16], (events, commands) => (events, commands)).Sample(t =>
        {
            var facts = BuildWorld(t.events);
            var before = Snapshot(facts);
            var appliedBefore = facts.AppliedEvents.ToArray();
            var log = new StatementLog();
            var accepted = new List<Statement>();

            for (var i = 0; i < t.commands.Count; i++)
            {
                var appended = Run(t.commands[i], i, facts, log, out var corrected);
                if (appended is null)
                {
                    return false; // every generated command is valid, so it must be accepted
                }

                accepted.Add(appended);

                // Objective facts identical after every step (R9.2, R9.9).
                if (!SameSnapshot(facts, before, appliedBefore))
                {
                    return false;
                }

                // A correction or retraction and the statement it supersedes are both present and linked (R9.4).
                if (corrected is not null
                    && (!log.Entries.Contains(corrected) || !log.Entries.Contains(appended)
                        || appended.Supersedes != corrected.Id || log.SupersededBy(corrected.Id) != appended))
                {
                    return false;
                }

                // Every statement made so far is retained unchanged, in order, with its provenance (R9.4).
                if (!log.Entries.SequenceEqual(accepted)
                    || accepted.Any(s => log.Find(s.Id) != s || log.Find(s.Id)!.Occasion is null))
                {
                    return false;
                }
            }

            // Delivered lies keep the authoring permission that allowed them (R9.9).
            return accepted
                .Where(s => s.AssertionMode == AssertionMode.IntentionallyContraryToBelief && s.Kind == StatementKind.Assertion)
                .All(s => log.Find(s.Id) == s)
                && log.Count == t.commands.Count;
        });
    }

    private sealed record Step(int Kind, Command Statement, int Pick, int Recipient);

    private static readonly Gen<Step> StepGen = Gen.Select(Gen.Int[0, 4], CommandGen, Gen.Int[0, 1000], Gen.Int[0, SpeakerCount - 1],
        (kind, statement, pick, recipient) => new Step(kind, statement, pick, recipient));

    private sealed class FixedClock : IWorldClock
    {
        public WorldInstant Now => new(5_000);
    }

    /// <summary>
    /// **Validates: Requirements R9.2, R9.4, R9.9** (Property 1 extension, task 2.20).
    /// For all generated sequences that mix statements, corrections, retractions, authored lies, reading, acquisition and
    /// the presentation commands, no presentation command (accepted or rejected) alters <c>WorldFacts</c> (<c>Truth</c>,
    /// <c>Record</c>, <c>AppliedEvents</c>) or any earlier statement-log entry, and every statement stays in the log in order.
    /// </summary>
    [Fact]
    public void Property_1_presentation_commands_do_not_alter_facts_or_statements()
    {
        var token = new SessionToken(Guid.Parse("33333333-3333-3333-3333-333333333333"));
        var career = CareerId.Parse("0123456789abcdef0123456789abcdef").Value;
        var letter = EntityId.Authored(EntityKind.Record, Info.Authored("test:record/letter"));
        var location = EntityId.Authored(EntityKind.Location, Info.Authored("test:location/hall"));

        Gen.Select(InitialEventGen.List[0, 6], StepGen.List[1, 24], (events, steps) => (events, steps)).Sample(t =>
        {
            var content = new History<string>();
            content.Append(new Dated<string>("Text.", TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
            var investigation = new InvestigationState([new Source(letter, SourceKind.Document, location, SourceState.Accessible, Custody.InSitu,
                AcquisitionMethods.Photograph | AcquisitionMethods.Copy, content)]);
            var facts = BuildWorld(t.events);
            var log = new StatementLog();
            var known = new PlayerKnownStatements();
            var learned = new List<Statement>();
            var session = new GameSession(token, new FixedClock(), investigation, log, new SequentialGeneratedIdSource(career), knownStatements: known);
            var before = Snapshot(facts);
            var appliedBefore = facts.AppliedEvents.ToArray();
            var accepted = new List<Statement>();
            long commandId = 0;
            var presentations = 0;

            for (var i = 0; i < t.steps.Count; i++)
            {
                var step = t.steps[i];
                var recipient = Speaker(step.Recipient);
                var recordsBefore = investigation.Records.ToArray();
                CommandResult? result = null;
                switch (step.Kind)
                {
                    case 0:
                        var appended = Run(step.Statement, i, facts, log, out _);
                        if (appended is null)
                        {
                            return false;
                        }

                        accepted.Add(appended);

                        // Only some statements are ones the Player has legitimately heard (decision 8 of the 2.20 follow-up).
                        if (step.Pick % 2 == 0)
                        {
                            known.Learn(appended.Id);
                            learned.Add(appended);
                        }

                        break;
                    case 1:
                        result = session.Execute(new Acquire(new CommandId(++commandId), token, letter, AcquisitionMethod.Photograph, recipient));
                        if (!result.IsAccepted || investigation.Records.Count != recordsBefore.Length + 1)
                        {
                            return false;
                        }

                        break;
                    case 2:
                        var haveRecord = investigation.Records.Count > 0;
                        var recordId = haveRecord
                            ? investigation.Records[step.Pick % investigation.Records.Count].Id
                            : new RecordId(EntityIdentity.From(new GeneratedId(career, 9_000_000)));
                        result = session.Execute(new PresentRecord(new CommandId(++commandId), token, recordId, recipient));
                        if (result.IsAccepted != haveRecord)
                        {
                            return false;
                        }

                        presentations += haveRecord ? 1 : 0;
                        break;
                    case 3:
                        // A statement in the log that the Player does not know, and one that does not exist, must both be rejected (no existence leak).
                        var candidate = accepted.Count > 0 && step.Pick % 7 != 0 ? accepted[step.Pick % accepted.Count] : null;
                        var haveStatement = candidate is not null && learned.Contains(candidate);
                        var statementId = candidate is not null ? candidate.Id : Info.Stmt(9_000_000);
                        result = session.Execute(new PresentStatement(new CommandId(++commandId), token, statementId, recipient));
                        if (result.IsAccepted != haveStatement)
                        {
                            return false;
                        }

                        presentations += haveStatement ? 1 : 0;
                        break;
                    default:
                        result = session.Execute(new InspectSource(new CommandId(++commandId), token, letter));
                        if (!result.IsAccepted)
                        {
                            return false;
                        }

                        break;
                }

                // Objective facts are identical after every step, whatever was presented, read or acquired (R9.2, R9.9).
                if (!SameSnapshot(facts, before, appliedBefore))
                {
                    return false;
                }

                // Every earlier statement is retained unchanged and in order (R9.4).
                if (!log.Entries.SequenceEqual(accepted) || accepted.Any(s => log.Find(s.Id) != s))
                {
                    return false;
                }

                // Presentation neither adds nor changes records, and only an accepted presentation is logged.
                if (step.Kind is 2 or 3 or 4 && !investigation.Records.SequenceEqual(recordsBefore))
                {
                    return false;
                }

                if (investigation.Presentations.Count != presentations)
                {
                    return false;
                }
            }

            return true;
        }, iter: 200);
    }

    [Fact]
    public void An_authored_lie_against_a_true_fact_is_kept_and_the_fact_stays_true()
    {
        var facts = BuildWorld([new InitialEvent(0, true, EventProvenance.Authored)]);
        var log = new StatementLog();
        var lie = Run(new Command(CommandKind.AuthoredLie, 0, 0, false, AssertionMode.Belief), 0, facts, log, out _)!;
        Assert.Equal(Polarity.Denies, lie.Content[0].Polarity);
        Assert.NotNull(lie.PermittedBy);
        Assert.Equal(Known.Of(true), facts.Truth(Prop(0)));
        Assert.Single(log.Entries);
    }
}
