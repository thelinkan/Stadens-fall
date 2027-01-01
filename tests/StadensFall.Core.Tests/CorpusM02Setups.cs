using System.Text.Json;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

// Task 3.9 follow-up B (Owner decision 2027-01-01): the corpus-only setups of the four M02 demonstrations (tests/fixtures/dialogue-corpus/corpus-m02-setups.json) and the test-side builder
// that turns them into real Core objects. The data is hand-built and is not a content form: no package, schema or production type reads it. Nothing here is a population generator, an
// activity scheduler, a spatial simulation or a relationship system. Every holding and every permission is written out explicitly in the file, and the builder adds none.

internal sealed class M02File
{
    public string Status { get; init; } = "";

    public string TimeNote { get; init; } = "";

    public List<M02Setup> Setups { get; init; } = [];
}

internal sealed class M02Setup
{
    public string Id { get; init; } = "";

    public string Demonstrates { get; init; } = "";

    public string Title { get; init; } = "";

    public List<M02Person> Persons { get; init; } = [];

    public M02Event? Event { get; init; }

    public List<M02Presence> Presence { get; init; } = [];

    public List<M02Objective> Objective { get; init; } = [];

    public List<M02Attitude> Attitudes { get; init; } = [];

    public List<string> HiddenCaseRelevant { get; init; } = [];

    public string? Motive { get; init; }

    public List<M02Vocabulary> Vocabulary { get; init; } = [];

    public List<M02Scope> OpenScopes { get; init; } = [];

    public M02Person Person(string id) => Persons.Single(p => p.Id == id);
}

internal sealed class M02Person
{
    public string Id { get; init; } = "";

    public string DisplayName { get; init; } = "";

    public string Provenance { get; init; } = "authored";

    public bool Involved { get; init; }

    public List<M02Held> Knowledge { get; init; } = [];

    public List<M02Held> Beliefs { get; init; } = [];

    public List<M02Entry> Entries { get; init; } = [];
}

internal sealed class M02Held
{
    public string Prop { get; init; } = "";

    public string Polarity { get; init; } = "affirms";

    public string Source { get; init; } = "direct_observation";

    public long? ObtainedAt { get; init; }

    public string? Certainty { get; init; }

    public M02Period? Period { get; init; }
}

internal sealed class M02Period
{
    public string Kind { get; init; } = "unknown";

    public long? From { get; init; }

    public long? To { get; init; }

    public string? Qualifier { get; init; }
}

internal sealed class M02Assertion
{
    public string Prop { get; init; } = "";

    public string Polarity { get; init; } = "affirms";
}

internal sealed class M02Entry
{
    public string Id { get; init; } = "";

    public string Topic { get; init; } = "";

    public string Mode { get; init; } = "report";

    public string Permission { get; init; } = "disclose";

    public List<M02Assertion> Asserts { get; init; } = [];

    public M02Period? Period { get; init; }
}

internal sealed class M02Event
{
    public string Prop { get; init; } = "";

    public string Place { get; init; } = "";

    public long From { get; init; }

    public long To { get; init; }
}

internal sealed class M02Presence
{
    public string Person { get; init; } = "";

    public string Area { get; init; } = "";

    public long From { get; init; }

    public long To { get; init; }

    public bool OpportunityToObserve { get; init; }

    public bool Generated { get; init; }
}

internal sealed class M02Objective
{
    public string Kind { get; init; } = "";

    public string A { get; init; } = "";

    public string B { get; init; } = "";

    public string Prop { get; init; } = "";

    public long From { get; init; }
}

internal sealed class M02Attitude
{
    public string Holder { get; init; } = "";

    public string Towards { get; init; } = "";

    public string Attitude { get; init; } = "";
}

internal sealed class M02Vocabulary
{
    public string Topic { get; init; } = "";

    public List<string> Terms { get; init; } = [];

    public bool Protected { get; init; }
}

internal sealed class M02Scope
{
    public string Topic { get; init; } = "";

    public List<string> Members { get; init; } = [];
}

/// <summary>Loads the corpus-only setups and builds the real Core holdings from them.</summary>
internal static class M02
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, WriteIndented = false };

    public static readonly EntityId Case = EntityId.Authored(EntityKind.Mystery, Info.Authored("corpus:mystery/m02"));

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "StadensFall.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root (the directory with StadensFall.slnx) was not found.");
    }

    public static string FilePath => Path.Combine(RepositoryRoot(), "tests", "fixtures", "dialogue-corpus", "corpus-m02-setups.json");

    public static M02File Load() => Parse(File.ReadAllText(FilePath));

    public static M02File Parse(string json) => JsonSerializer.Deserialize<M02File>(json, Options) ?? throw new InvalidOperationException("The M02 corpus file is empty.");

    public static string Serialise(M02File file) => JsonSerializer.Serialize(file, Options);

    public static M02Setup Setup(string id) => Load().Setups.Single(s => s.Id == id);

    public static PropositionId Prop(string id) => new(Info.Authored(id));

    public static Reference<PersonKind> PersonRef(string id) => new(EntityId.Authored(EntityKind.Person, Info.Authored(id)));

    public static Assertion Assertion(string prop, string polarity) => new(Prop(prop), polarity == "denies" ? Polarity.Denies : Polarity.Affirms);

    private static InformationSourceKind SourceKind(string text) => text switch
    {
        "direct_observation" => InformationSourceKind.DirectObservation,
        "communication" => InformationSourceKind.Communication,
        "public_report" => InformationSourceKind.PublicReport,
        "record" => InformationSourceKind.Record,
        "inference" => InformationSourceKind.Inference,
        "prior_experience" => InformationSourceKind.PriorExperience,
        "authored_assignment" => InformationSourceKind.AuthoredAssignment,
        _ => throw new InvalidOperationException($"Unknown source '{text}'."),
    };

    private static Certainty CertaintyOf(string? text) => text switch
    {
        "low" => Certainty.Low,
        "medium" or null => Certainty.Medium,
        "high" => Certainty.High,
        "certain" => Certainty.Certain,
        _ => throw new InvalidOperationException($"Unknown certainty '{text}'."),
    };

    private static AssertionMode ModeOf(string text) => text switch
    {
        "observation" => AssertionMode.Observation,
        "belief" => AssertionMode.Belief,
        "report" => AssertionMode.Report,
        "lie" => AssertionMode.IntentionallyContraryToBelief,
        "omission" => AssertionMode.Omission,
        _ => throw new InvalidOperationException($"Unknown mode '{text}'."),
    };

    private static PersonProvenance ProvenanceOf(string text) => text switch
    {
        "authored" => PersonProvenance.Authored,
        "reviewed_generated" => PersonProvenance.ReviewedGenerated,
        "runtime_generated" => PersonProvenance.RuntimeGenerated,
        _ => throw new InvalidOperationException($"Unknown provenance '{text}'."),
    };

    /// <summary>The period of the file as a Known value. Null when the file gives none. An approximation and an unknown period stay what they are and are never turned into an interval.</summary>
    public static Known<TimeInterval>? PeriodOf(M02Period? period) => period?.Kind switch
    {
        null => null,
        "exact" => Known.Of(Interval(period.From, period.To)),
        "approximate" => Known.Approximately(Approximation<TimeInterval>.Described(period.Qualifier ?? "ungefär")),
        "unknown" => Known.Unknown<TimeInterval>(),
        _ => throw new InvalidOperationException($"Unknown period kind '{period.Kind}'."),
    };

    public static TimeInterval Interval(long? from, long? to) => (from, to) switch
    {
        ({ } f, { } t) => TimeInterval.Between(new WorldInstant(f), new WorldInstant(t)),
        ({ } f, null) => TimeInterval.StartingAt(new WorldInstant(f)),
        (null, { } t) => TimeInterval.EndingBefore(new WorldInstant(t)),
        _ => throw new InvalidOperationException("A period needs at least one end."),
    };

    public static Known<TimeInterval> Asked(long from, long to) => Known.Of(Interval(from, to));

    private static Known<TimeKnown> ObtainedAt(M02Held held) => held.ObtainedAt is { } at ? Info.KnownTime(at) : Known.Unknown<TimeKnown>();

    /// <summary>
    /// The holdings of one person exactly as the file writes them. <paramref name="asOf"/> makes the holdings time-dependent: a holding that the person obtained after that instant is not held yet,
    /// and neither is the permission (entry) about the same topic. This is a test-side stand-in for the holdings of a person at a moment, which the relationship and population models will provide.
    /// </summary>
    public static IntervieweeHoldings Holdings(M02Person data, long? asOf = null)
    {
        var person = PersonRef(data.Id);
        var knowledge = new KnowledgeState(person);
        var beliefs = new BeliefState(person);
        var notYet = new HashSet<string>();
        foreach (var held in data.Knowledge.Concat(data.Beliefs).Where(h => asOf is { } now && h.ObtainedAt is { } at && at > now))
        {
            notYet.Add(held.Prop);
        }

        foreach (var held in data.Knowledge.Where(h => !notYet.Contains(h.Prop)))
        {
            knowledge.Grant(Entry(held), Info.Assigned());
        }

        foreach (var held in data.Beliefs.Where(h => !notYet.Contains(h.Prop)))
        {
            beliefs.Add(new BeliefEntry(Entry(held), CertaintyOf(held.Certainty)));
        }

        var pni = new PermittedNarrativeInformation();
        foreach (var entry in data.Entries.Where(e => !notYet.Contains(e.Topic)))
        {
            Assert.True(pni.Add(ToEntry(person, entry)));
        }

        var profile = new PersonProfile(person.Target, ProvenanceOf(data.Provenance), HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        return new IntervieweeHoldings(profile, knowledge, beliefs, [], new StatementLog(), pni, data.Involved ? [new CaseInvolvement(Case, person.Target, InvolvementRole.Witness)] : null);
    }

    public static InformationEntry Entry(M02Held held) =>
        new(Assertion(held.Prop, held.Polarity), new InformationSource(SourceKind(held.Source), ObtainedAt(held)), appliesDuring: PeriodOf(held.Period));

    public static PniEntry ToEntry(Reference<PersonKind> person, M02Entry entry) => new(
        new PniEntryId(Info.Authored(entry.Id)),
        person,
        Prop(entry.Topic),
        ModeOf(entry.Mode),
        entry.Permission == "withhold" ? DisclosurePermission.Withhold : DisclosurePermission.Disclose,
        PniAuthorship.AuthoredByMystery,
        entry.Asserts.Select(a => Assertion(a.Prop, a.Polarity)),
        appliesDuring: PeriodOf(entry.Period));

    // ---- canonical text of a meaning, for comparisons ----

    public static string PeriodText(Known<TimeInterval>? period) => period switch
    {
        null => "-",
        Known<TimeInterval>.Exact e => $"[{e.Item.From?.Milliseconds.ToString() ?? ".."},{e.Item.ToExclusive?.Milliseconds.ToString() ?? ".."})",
        Known<TimeInterval>.Approximate a => $"~{a.Approximation.Qualifier}",
        Known<TimeInterval>.Unknown => "unknown",
        _ => "absent",
    };

    public static string TimeText(Known<TimeKnown>? time) => time switch
    {
        null => "-",
        Known<TimeKnown>.Exact e => $"@{e.Item.Earliest.Milliseconds}",
        Known<TimeKnown>.Unknown => "unknown",
        _ => "other",
    };

    public static string Canon(ResponseMeaning meaning) => meaning switch
    {
        ResponseMeaning.Assert a => "assert|" + string.Join(",", a.Entries) + "|" + string.Join(",", a.Content.Select(Disclosure.Text)) + "|"
            + string.Join(",", a.Basis.Select(b => $"{b.Mode}/{b.HeldAs}/{b.Source?.ToString() ?? "-"}/{b.HeldCertainty?.ToString() ?? "-"}/{PeriodText(b.AppliesDuring)}/{TimeText(b.AcquiredAt)}")),
        ResponseMeaning.Avoid v => "avoid:" + v.Reason,
        ResponseMeaning.HasNothingToTell => "nothing",
        ResponseMeaning.NoContent n => "nocontent:" + n.Reason,
        _ => throw new InvalidOperationException("Unexpected meaning."),
    };

    public static string Canon(OpenQuestionPlan plan) =>
        plan.Parts.IsEmpty
            ? "fallback:" + Canon(plan.Fallback!)
            : string.Join("#", plan.Parts.Select(p => $"{p.Topic}=>{Canon(p.Meaning)}"));
}
