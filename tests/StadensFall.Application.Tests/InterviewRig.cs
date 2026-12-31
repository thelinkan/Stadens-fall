using StadensFall.Application.Commands;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Application.Tests;

/// <summary>
/// A small interview world for the question interpretation tests (task 3.5): an interviewee (Gunnel), people that the Player knows (Ragnar with an alias, Siv, and two
/// Karlssons so that a surname is ambiguous), a place, a thing, and one person that exists in the world but that nobody listed (Tore, the hidden one). Real investigation
/// state comes from <see cref="InvestigationFixture"/>.
/// </summary>
internal sealed class InterviewRig
{
    public static AuthoredId Authored(string text) => AuthoredId.Parse(text).Value;

    public static Reference<PersonKind> Person(string slug) => new(EntityId.Authored(EntityKind.Person, Authored($"test:person/{slug}")));

    public static readonly Reference<PersonKind> Gunnel = Person("gunnel");
    public static readonly Reference<PersonKind> Ragnar = Person("ragnar");
    public static readonly Reference<PersonKind> Siv = Person("siv");
    public static readonly Reference<PersonKind> Gustav = Person("gustav-karlsson");
    public static readonly Reference<PersonKind> Eva = Person("eva-karlsson");

    /// <summary>Exists in the world, is not listed by anyone, so the context must never contain it.</summary>
    public static readonly Reference<PersonKind> Tore = Person("tore-nyman");

    public static readonly EntityId Boathouse = EntityId.Authored(EntityKind.Location, Authored("test:location/bathuset"));
    public static readonly EntityId Key = EntityId.Authored(EntityKind.Object, Authored("test:object/nyckeln"));

    public InvestigationFixture Fixture { get; } = new();

    public InterviewSession Interview { get; } = new(Gunnel);

    public List<KnownEntity> PlayerKnown { get; } =
    [
        new(Ragnar.Target, "Ragnar Ek", ["Ragge"]),
        new(Siv.Target, "Siv Holm"),
        new(Gustav.Target, "Gustav Karlsson"),
        new(Eva.Target, "Eva Karlsson"),
        new(Boathouse, "Båthuset"),
        new(Key, "nyckeln"),
    ];

    private long _statement;

    public InterpretationContext Context(string playerText, InterviewSession? session = null, IEnumerable<KnownEntity>? known = null) =>
        InterpretationContext.Build(session ?? Interview, "Gunnel Strand", known ?? PlayerKnown, [], Fixture.State, Fixture.KnownStatements, Fixture.Statements, playerText);

    public static string Handle(InterpretationContext context, string label) =>
        context.Entries.Single(e => e.Label == label).Handle;

    public static string HandleStarting(InterpretationContext context, string labelPrefix) =>
        context.Entries.Single(e => e.Label.StartsWith(labelPrefix, StringComparison.Ordinal)).Handle;

    /// <summary>Adds a statement to the log. When <paramref name="known"/> the Player has legitimately heard it.</summary>
    public Statement AddStatement(Reference<PersonKind> speaker, bool known)
    {
        var id = new StatementId(EntityIdentity.From(new GeneratedId(CareerId.Parse(InvestigationFixture.CareerHex).Value, 500 + ++_statement)));
        var statement = new Statement(
            id,
            speaker,
            StatementKind.Assertion,
            [new Assertion(new PropositionId(Authored("test:proposition/baten")), Polarity.Affirms)],
            Known.Unknown<TimeKnown>(),
            new WorldInstant(0),
            Certainty.Medium,
            AssertionMode.Observation);
        Assert.Equal(StatementAppendOutcome.Appended, Fixture.Statements.Append(statement));
        if (known)
        {
            Fixture.KnownStatements.Learn(id);
        }

        return statement;
    }

    /// <summary>Acquires the letter as a copy and returns the record.</summary>
    public AcquiredRecord AcquireLetter()
    {
        Assert.True(Fixture.Acquire(InvestigationFixture.Letter, AcquisitionMethod.Copy).IsAccepted);
        return Fixture.State.Records[^1];
    }

    // ----- Proposal builders -----

    public static ProposedReference Named(string mention, string? handle = null, params string[] candidates) => new(mention, ReferenceHow.Named, handle, candidates);

    public static ProposedReference Described(string mention, string? handle, params string[] candidates) => new(mention, ReferenceHow.Descriptive, handle, candidates);

    public static ProposedReference Pronoun(string mention, string? handle, params string[] candidates) => new(mention, ReferenceHow.Pronoun, handle, candidates);

    public static ProposedReference Elided(string? handle) => new(null, ReferenceHow.Elided, handle, []);

    public static ProposedReference Addressee(string? mention = "du") => new(mention, ReferenceHow.Addressee, null, []);

    /// <summary>A clear question unit. Use <c>with</c> for another intent, a time, <c>Clear = false</c> or <c>ContinuesPending = true</c>.</summary>
    public static ProposedUnit Unit(string span, params ProposedReference[] references) =>
        new(span, UnitIntent.Question, true, false, null, references);

    public static ProposedInterpretation Proposal(params ProposedUnit[] units) => new(units);

    public static ValidatedInterpretation Valid(InterpretationValidation result) =>
        Assert.IsType<InterpretationValidation.Valid>(result).Interpretation;

    public static UnusableReason Unusable(InterpretationValidation result) =>
        Assert.IsType<InterpretationValidation.Unusable>(result).Reason;

    /// <summary>Everything the investigation layer and the statement layer hold, as text, to prove that interpretation changed nothing.</summary>
    public string Fingerprint() =>
        InvestigationFixture.Fingerprint(Fixture.State)
        + "#" + string.Join("|", Fixture.Statements.Entries.Select(s => s.Id.ToString()))
        + "#" + string.Join("|", Fixture.Statements.Entries.Select(s => Fixture.KnownStatements.Knows(s.Id)));
}
