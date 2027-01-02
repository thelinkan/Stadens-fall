using StadensFall.Core.Archive;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// A small world for the tests of task 3.12 (perceived evidence, change of account and confession): a visitors' book with two pages that can be photographed separately, a letter, a knife
/// and a hotel receipt, and the real <see cref="InvestigationState"/> that acquires and presents them. Nothing here is a fake of the code under test.
/// </summary>
internal sealed class EvidenceWorld
{
    private const string Career = "0123456789abcdef0123456789abcdef";

    public static readonly EntityId Book = EntityId.Authored(EntityKind.Record, Info.Authored("test:record/besoksbok"));
    public static readonly EntityId Letter = EntityId.Authored(EntityKind.Record, Info.Authored("test:record/brev"));
    public static readonly EntityId Knife = EntityId.Authored(EntityKind.Object, Info.Authored("test:object/kniv"));
    public static readonly EntityId Receipt = EntityId.Authored(EntityKind.Record, Info.Authored("test:record/hotellkvitto"));
    public static readonly EntityId Place = EntityId.Authored(EntityKind.Location, Info.Authored("test:location/hamnkontoret"));
    public static readonly CaptureAreaId Page1 = new(Info.Authored("test:area/sida-1"));
    public static readonly CaptureAreaId Page2 = new(Info.Authored("test:area/sida-2"));
    public static readonly Reference<PersonKind> Investigator = Info.Person("utredaren");
    public static readonly WorldInstant Now = new(10_000);

    private long _next = 100;

    public EvidenceWorld()
    {
        State = new InvestigationState(
        [
            new Source(Book, SourceKind.Document, Place, SourceState.Accessible, Custody.InSitu, AcquisitionMethods.Photograph | AcquisitionMethods.Copy, Text("Sida 1: registrering 19.55. Sida 2: annat."),
                [new CaptureArea(Page1, Text("Sida 1: registrering 19.55.")), new CaptureArea(Page2, Text("Sida 2: annat."))]),
            new Source(Letter, SourceKind.Document, Place, SourceState.Accessible, Custody.InSitu, AcquisitionMethods.Photograph | AcquisitionMethods.Copy, Text("Jag kommer på torsdag.")),
            new Source(Knife, SourceKind.PhysicalItem, Place, SourceState.Accessible, Custody.InSitu, AcquisitionMethods.Photograph | AcquisitionMethods.Secure, Text("En kniv.")),
            new Source(Receipt, SourceKind.Document, Place, SourceState.Accessible, Custody.InSitu, AcquisitionMethods.Photograph | AcquisitionMethods.Copy, Text("Hotellkvitto.")),
        ]);
    }

    /// <summary>A world over an investigation state that the test built itself (for example a source whose areas change over time).</summary>
    public EvidenceWorld(InvestigationState state)
    {
        State = state;
    }

    public InvestigationState State { get; }

    public static History<string> Text(string text) => Text(text, TimeInterval.StartingAt(new WorldInstant(0)));

    public static History<string> Text(string text, TimeInterval valid)
    {
        var history = new History<string>();
        history.Append(new Dated<string>(text, valid, ValueSource.Authored));
        return history;
    }

    public RecordId Acquire(EntityId source, AcquisitionMethod method, CaptureAreaId? area = null, WorldInstant? at = null)
    {
        var result = State.Acquire(source, method, Investigator, at ?? Now, () => new RecordId(EntityIdentity.From(new GeneratedId(CareerId.Parse(Career).Value, ++_next))), area);
        Assert.True(result.IsAcquired, result.Outcome.ToString());
        return result.Record!.Id;
    }

    public void Present(RecordId record, Reference<PersonKind> to) => Assert.True(State.RecordPresentation(record, to, Now));

    public static DisclosureCondition Shown(EntityId source, CaptureAreaId? area = null) => DisclosureCondition.Presented(new EvidenceOrigin.Source(source), area);
}

/// <summary>An interviewee with every part of the holdings kept separate, and the authored entries of a person, for the tests of task 3.12.</summary>
internal sealed class Witness
{
    private int _entries;

    public Witness(string name, PersonProvenance provenance = PersonProvenance.Authored)
    {
        Reference = Info.Person(name);
        Profile = new PersonProfile(Reference.Target, provenance, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        Knowledge = new KnowledgeState(Reference);
        Beliefs = new BeliefState(Reference);
    }

    public Reference<PersonKind> Reference { get; }

    public PersonProfile Profile { get; }

    public KnowledgeState Knowledge { get; }

    public BeliefState Beliefs { get; }

    public StatementLog Log { get; } = new();

    public PermittedNarrativeInformation Pni { get; } = new();

    public Witness Knows(Assertion assertion)
    {
        Knowledge.Grant(Info.Entry(assertion), Info.Assigned());
        return this;
    }

    public PniEntry Adds(string id, PropositionId topic, AssertionMode mode, IEnumerable<Assertion> asserts, DisclosureCondition? condition = null, IEnumerable<PropositionId>? contraryTo = null, AuthoredId? exemption = null, DisclosurePermission permission = DisclosurePermission.Disclose, PniEntry? replaces = null)
    {
        var entry = new PniEntry(new PniEntryId(Info.Authored($"test:pni/{id}")), Reference, topic, mode, permission, PniAuthorship.AuthoredByMystery, asserts, condition, contraryTo, exemption, replaces: replaces?.Id);
        Assert.True(Pni.Add(entry));
        _entries++;
        return entry;
    }

    /// <summary>Records that the person made the statement of an entry (what the single commit does), so that a later condition can follow it.</summary>
    public Statement Says(PniEntry entry, long id, long at = 5_000, StatementId? supersedes = null)
    {
        var statement = new Statement(Info.Stmt(id), Reference, StatementKind.Assertion, entry.Asserts, Known.Unknown<TimeKnown>(), Info.At(at), Certainty.Medium, entry.Mode, supersedes, entry.Id);
        Assert.Equal(StatementAppendOutcome.Appended, Log.Append(statement));
        return statement;
    }

    public IntervieweeHoldings Holdings(IEnumerable<EventId>? occurred = null) =>
        new(Profile, Knowledge, Beliefs, [], Log, Pni, occurredEvents: occurred);
}

/// <summary>The strong Kleene connectives over the three outcomes, with a replaceable meaning of a leaf. Used by the test-only broken evaluators, never by the code under test.</summary>
internal sealed class KleeneEvaluator(Func<PniEntry, DisclosureCondition, ConditionOutcome> leaf) : IDisclosureConditionEvaluator
{
    public ConditionOutcome Evaluate(PniEntry entry) => entry.Condition is null ? ConditionOutcome.Satisfied : Run(entry, entry.Condition);

    private ConditionOutcome Run(PniEntry entry, DisclosureCondition condition)
    {
        switch (condition)
        {
            case DisclosureCondition.AllOf all:
                return Fold(entry, all.Operands, ConditionOutcome.NotSatisfied, ConditionOutcome.Satisfied);
            case DisclosureCondition.AnyOf any:
                return Fold(entry, any.Operands, ConditionOutcome.Satisfied, ConditionOutcome.NotSatisfied);
            default:
                return leaf(entry, condition);
        }
    }

    private ConditionOutcome Fold(PniEntry entry, IEnumerable<DisclosureCondition> operands, ConditionOutcome decisive, ConditionOutcome otherwise)
    {
        var unevaluable = false;
        foreach (var operand in operands)
        {
            var outcome = Run(entry, operand);
            if (outcome == decisive)
            {
                return decisive;
            }

            unevaluable |= outcome == ConditionOutcome.Unevaluable;
        }

        return unevaluable ? ConditionOutcome.Unevaluable : otherwise;
    }
}
