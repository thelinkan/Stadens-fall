using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.Tests;

/// <summary>Small builders shared by the information-layer tests.</summary>
internal static class Info
{
    private const string Career = "0123456789abcdef0123456789abcdef";

    public static AuthoredId Authored(string text) => AuthoredId.Parse(text).Value;

    public static PropositionId Prop(string local) => new(Authored("test:prop/" + local));

    public static Reference<PersonKind> Person(string local) =>
        new(EntityId.Authored(EntityKind.Person, Authored("test:person/" + local)));

    public static EventId Event(string local) => new(EntityIdentity.From(Authored("test:event/" + local)));

    public static EventId GeneratedEvent(long counter) =>
        new(EntityIdentity.From(new GeneratedId(CareerId.Parse(Career).Value, counter)));

    public static StatementId Stmt(long counter) =>
        new(EntityIdentity.From(new GeneratedId(CareerId.Parse(Career).Value, counter)));

    public static ObservationId Obs(string local) => new(EntityIdentity.From(Authored("test:obs/" + local)));

    public static WorldInstant At(long ms) => new(ms);

    public static TimeKnown Exact(long ms) => new(At(ms), At(ms));

    public static Known<TimeKnown> KnownTime(long ms) => Known.Of(Exact(ms));

    public static Assertion Yes(PropositionId p) => new(p, Polarity.Affirms);

    public static Assertion No(PropositionId p) => new(p, Polarity.Denies);

    public static InformationSource Source(InformationSourceKind kind = InformationSourceKind.DirectObservation) =>
        new(kind, Known.Unknown<TimeKnown>());

    public static InformationEntry Entry(Assertion content, InformationSourceKind kind = InformationSourceKind.DirectObservation) =>
        new(content, Source(kind));

    public static KnowledgeGrant Assigned() => KnowledgeGrant.ByAuthoredAssignment(Authored("test:assign/a"));

    public static Statement Say(
        long id,
        Reference<PersonKind> speaker,
        IEnumerable<Assertion> content,
        long madeAt = 1000,
        AssertionMode mode = AssertionMode.Belief,
        StatementId? supersedes = null,
        StatementKind kind = StatementKind.Assertion) =>
        new(Stmt(id), speaker, kind, content, Known.Unknown<TimeKnown>(), At(madeAt), Certainty.Medium, mode, supersedes);

    public static WorldEvent WorldEvent(
        EventId id,
        EventProvenance provenance,
        params FactChange[] changes) =>
        new(id, provenance, Exact(0), changes);

    public static FactChange Set(PropositionId p, bool truth) => new(p, Known.Of(truth));
}
