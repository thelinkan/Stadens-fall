using System.Text.Json;
using StadensFall.Application.Dialogue;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using StadensFall.SyntheticCase;

namespace StadensFall.DialogueEvaluation;

// Witness content from the ResponsePlan (task 3.6, Owner decision 1 of 2026-12-30, "the substantive turns get answerable content only from the ResponsePlan").
//
// WHAT THIS IS. An alternative IPermittedContextSource. For the interviewee it builds the holdings that Game_Core would have (profile, knowledge, belief, permitted narrative entries),
// asks the real ResponsePlanner for the meaning of every topic that the person has an entry for, and gives the model the wording only of the meanings that assert something. A withheld
// topic, an unmet condition, an inconsistent entry or a generated-resident restriction gives the model nothing. The harness invents no meaning.
//
// WHAT THIS IS NOT, and the report says so. It is NOT per turn: the mapping from a Player question to a topic is an open Owner decision (3.6 report, blocked item 1), so the context
// holds the meanings of ALL the person's topics and the model still decides from the Player text which one the question touches. The pipeline stays the provisional one-call adapter
// (no interpretation, no validator, no retry, no fallback, no commit) and is labelled so until task 3.10. Quality figures from it are not a model qualification.
//
// WORDING (Owner decision 2026-12-31). The only wording is the authored Player-safe surface fragments of the planned entries (contracts 3.13): for the corpus-only persons the text in
// corpus-profiles.json, which is loaded as fragments, and for a synthetic person the `surface` of its narrative entries (the approved synthetic fixtures have none, so the model gets no
// content for them and the note says so). A proposition identifier and a proposition `note` are never used as wording, and the evaluation oracle is never a prompt source.

/// <summary>One fact of a corpus-only profile: what the person holds, the entry that permits it, and the wording that the harness may give the model.</summary>
public sealed record CorpusFact(string Entry, string Proposition, string Polarity, string Mode, string Source, string Text);

public sealed record CorpusBirth(string? Described);

public sealed record CorpusPersonFile(
    string Id,
    string DisplayName,
    List<string> CorpusSetups,
    string World,
    string Provenance,
    string Presence,
    string Recurrence,
    CorpusBirth Birth,
    List<CorpusFact> Facts);

/// <summary>A corpus-only person (CO-01, CO-03, CO-04) as Core types: the profile, the attributes (all unknown except what the corpus states), the holdings and the wording of each fact.</summary>
public sealed class CorpusResident
{
    internal CorpusResident(CorpusPersonFile file, PersonProfile profile, SemanticAttributes attributes, IntervieweeHoldings holdings, IReadOnlyDictionary<PropositionId, string> texts, IReadOnlyList<PropositionId> topics)
    {
        Id = file.Id;
        DisplayName = file.DisplayName;
        World = file.World;
        CorpusSetups = file.CorpusSetups;
        Profile = profile;
        Attributes = attributes;
        Holdings = holdings;
        Texts = texts;
        Topics = topics;
    }

    public string Id { get; }

    public string DisplayName { get; }

    public string World { get; }

    public IReadOnlyList<string> CorpusSetups { get; }

    public PersonProfile Profile { get; }

    public SemanticAttributes Attributes { get; }

    public IntervieweeHoldings Holdings { get; }

    /// <summary>The wording that the harness may give a model for the proposition of a fact. Corpus-only prose, not content.</summary>
    public IReadOnlyDictionary<PropositionId, string> Texts { get; }

    public IReadOnlyList<PropositionId> Topics { get; }
}

/// <summary>Reads <c>corpus-profiles.json</c> of the corpus folder. The profiles are corpus-only and are never added to the approved synthetic fixtures or to a content package.</summary>
public sealed class CorpusProfiles
{
    public const string FileName = "corpus-profiles.json";

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private sealed record ProfileFile(string Status, List<CorpusPersonFile> Persons);

    private readonly Dictionary<string, CorpusResident> _residents;

    private CorpusProfiles(Dictionary<string, CorpusResident> residents) => _residents = residents;

    public IReadOnlyCollection<CorpusResident> Residents => _residents.Values;

    public static CorpusProfiles Load(string? directory = null)
    {
        directory ??= CorpusLoader.DefaultDirectory;
        var path = Path.Combine(directory, FileName);
        var file = JsonSerializer.Deserialize<ProfileFile>(File.ReadAllText(path), Options) ?? throw new InvalidOperationException($"{path} is empty.");
        var residents = new Dictionary<string, CorpusResident>(StringComparer.Ordinal);
        foreach (var person in file.Persons)
        {
            residents.Add(person.Id, Build(person));
        }

        return new CorpusProfiles(residents);
    }

    public bool TryGet(string personId, out CorpusResident resident) => _residents.TryGetValue(personId, out resident!);

    private static AuthoredId Id(string text) => AuthoredId.Parse(text) is { IsSuccess: true } parsed ? parsed.Value : throw new InvalidOperationException($"'{text}' is not an authored identifier.");

    private static CorpusResident Build(CorpusPersonFile file)
    {
        var entity = EntityId.Authored(EntityKind.Person, Id(file.Id));
        var person = new Reference<PersonKind>(entity);
        var provenance = file.Provenance switch
        {
            "authored" => PersonProvenance.Authored,
            "reviewed_generated" => PersonProvenance.ReviewedGenerated,
            "runtime_generated" => PersonProvenance.RuntimeGenerated,
            var other => throw new InvalidOperationException($"Unknown provenance '{other}'."),
        };
        var presence = file.Presence switch
        {
            "permanent_resident" => HistoricalPresence.PermanentResident,
            var other => throw new InvalidOperationException($"Unknown presence '{other}'."),
        };
        var recurrence = file.Recurrence switch
        {
            "newly_introduced" => NarrativeRecurrence.NewlyIntroduced,
            var other => throw new InvalidOperationException($"Unknown recurrence '{other}'."),
        };
        var profile = new PersonProfile(entity, provenance, presence, recurrence);

        // Only the stated age description is known. Every other attribute is explicitly unknown, never defaulted (contracts 3.7).
        var attributes = new SemanticAttributes(
            file.Birth.Described is { } text ? Known.Approximately(Approximation<CivilDate>.Described(text)) : Known.Unknown<CivilDate>(),
            Known.Unknown<int>(),
            Known.Unknown<int>(),
            Known.Unknown<string>(),
            Known.Unknown<string>(),
            Known.Unknown<string>(),
            Known.Unknown<decimal>());

        var knowledge = new KnowledgeState(person);
        var beliefs = new BeliefState(person);
        var narratives = new PermittedNarrativeInformation();
        var texts = new Dictionary<PropositionId, string>();
        var topics = new List<PropositionId>();
        var assignment = KnowledgeGrant.ByAuthoredAssignment(Id("corpus:assignment/profile"));
        foreach (var fact in file.Facts)
        {
            var proposition = new PropositionId(Id(fact.Proposition));
            var assertion = new Assertion(proposition, fact.Polarity == "denies" ? Polarity.Denies : Polarity.Affirms);
            var source = fact.Source switch
            {
                "direct_observation" => InformationSourceKind.DirectObservation,
                "public_report" => InformationSourceKind.PublicReport,
                "record" => InformationSourceKind.Record,
                "communication" => InformationSourceKind.Communication,
                "prior_experience" => InformationSourceKind.PriorExperience,
                var other => throw new InvalidOperationException($"Unknown source '{other}'."),
            };
            knowledge.Grant(new InformationEntry(assertion, new InformationSource(source, Known.Unknown<TimeKnown>())), assignment);
            var mode = fact.Mode switch
            {
                "observation" => AssertionMode.Observation,
                "report" => AssertionMode.Report,
                "belief" => AssertionMode.Belief,
                var other => throw new InvalidOperationException($"Unknown mode '{other}'. A corpus profile has no lie, no omission and no exemption."),
            };
            // The corpus prose of a fact is its authored surface fragment: corpus-only data in the same form as the content extension (contracts 3.13), never an identifier or a note.
            var added = narratives.Add(new PniEntry(
                new PniEntryId(Id(fact.Entry)),
                person,
                proposition,
                mode,
                DisclosurePermission.Disclose,
                PniAuthorship.AuthoredByMystery,
                [assertion],
                surface: [new SurfaceFragment(assertion, fact.Text)]));
            if (!added)
            {
                throw new InvalidOperationException($"Duplicate entry '{fact.Entry}'.");
            }

            texts[proposition] = fact.Text;
            topics.Add(proposition);
        }

        var holdings = new IntervieweeHoldings(profile, knowledge, beliefs, [], new StatementLog(), narratives);
        return new CorpusResident(file, profile, attributes, holdings, texts, topics);
    }
}

/// <summary>
/// Builds the permitted context from the ResponsePlan. Corpus-only persons come from <see cref="CorpusProfiles"/>. A person of a synthetic world is read through the real locked content
/// (narrative entries and information entries) and planned the same way. A person that neither knows is given nothing and the note says so.
/// </summary>
public sealed class PlannedContextSource(SyntheticWorldContextSource worlds, CorpusProfiles profiles) : IPermittedContextSource
{
    private static readonly KnowledgeGrant HarnessGrant = KnowledgeGrant.ByAuthoredAssignment(AuthoredId.Parse("harness:assignment/synthetic-content").Value);

    public PermittedContext ForPerson(string world, string personId)
    {
        if (profiles.TryGet(personId, out var resident))
        {
            return Describe(resident.DisplayName, resident.Holdings, resident.Topics, $"corpus-only profile {string.Join(", ", resident.CorpusSetups)}");
        }

        if (personId.StartsWith("corpus:", StringComparison.Ordinal) || AuthoredId.Parse(personId) is not { IsSuccess: true } parsed)
        {
            return worlds.ForPerson(world, personId);
        }

        var synthetic = worlds.WorldFor(world);
        if (synthetic.Resolver.Definition(parsed.Value) is not { } definition)
        {
            return worlds.ForPerson(world, personId);
        }

        var holdings = HoldingsOf(synthetic, definition.Body.GetString("provenance"), parsed.Value);
        var topics = synthetic.Narratives.Where(n => n.Person.Identity.Text == personId).Select(n => new PropositionId(AuthoredId.Parse(n.Topic).Value)).Distinct().ToList();
        var display = definition.Body.GetString("display_name") ?? personId;
        return Describe(display, holdings, topics, "synthetic content");
    }

    public string? PresentedText(string world, string recordId, IReadOnlyList<string> capturedAreaIds) => worlds.PresentedText(world, recordId, capturedAreaIds);

    private static PermittedContext Describe(string name, IntervieweeHoldings holdings, IReadOnlyList<PropositionId> topics, string origin)
    {
        var lines = new List<string>();
        var notes = new List<string> { $"witness content from the ResponsePlan ({origin}): the meanings of all {topics.Count} topics of the person, not selected per turn (the per-turn topic matcher of task 3.6 is not wired into this one-call adapter until 3.10)" };
        foreach (var topic in topics)
        {
            var meaning = ResponsePlanner.PlanTopic(holdings, topic);
            if (meaning is not ResponseMeaning.Assert assertion)
            {
                notes.Add($"topic {topic}: planned as {meaning.GetType().Name}, so the model gets no content for it");
                continue;
            }

            // Only the authored Swedish surface fragments are ever given to the model. A proposition identifier and a proposition note are never wording (Owner decision 2026-12-31).
            lines.AddRange(assertion.Required.Select(f => f.Text));
            lines.AddRange(assertion.Optional.Select(f => f.Text));
            foreach (var unworded in assertion.Unworded)
            {
                notes.Add($"topic {topic}: the plan permits the assertion {unworded.Proposition} but no authored surface fragment words it, so the model gets no content for it (wording is task 3.10)");
            }
        }

        return new PermittedContext(name, lines, notes);
    }

    private static IntervieweeHoldings HoldingsOf(SyntheticWorld world, string? provenanceText, AuthoredId person)
    {
        var entity = EntityId.Authored(EntityKind.Person, person);
        var reference = new Reference<PersonKind>(entity);
        var provenance = provenanceText switch
        {
            "reviewed_generated" => PersonProvenance.ReviewedGenerated,
            "runtime_generated" => PersonProvenance.RuntimeGenerated,
            _ => PersonProvenance.Authored,
        };

        // Presence and recurrence are not read by the planner. The harness has no case involvement data of a synthetic person, so none is given (the involved-person rule is not exercised here).
        var profile = new PersonProfile(entity, provenance, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        var knowledge = new KnowledgeState(reference);
        var beliefs = new BeliefState(reference);
        foreach (var held in world.Holdings.Where(h => h.Person.Equals(entity)))
        {
            var information = new InformationEntry(held.Content, new InformationSource(held.Source, Known.Unknown<TimeKnown>()));
            if (held.IsKnowledge)
            {
                knowledge.Grant(information, HarnessGrant);
            }
            else
            {
                // The content form of a belief carries no certainty (contracts 3.11). Medium is a harness placeholder that nothing in the harness output reads.
                beliefs.Add(new BeliefEntry(information, Certainty.Medium));
            }
        }

        var narratives = new PermittedNarrativeInformation();
        foreach (var n in world.Narratives.Where(n => n.Person.Equals(entity)))
        {
            narratives.Add(new PniEntry(
                new PniEntryId(AuthoredId.Parse(n.EntryId).Value),
                reference,
                new PropositionId(AuthoredId.Parse(n.Topic).Value),
                n.Mode,
                n.Discloses ? DisclosurePermission.Disclose : DisclosurePermission.Withhold,
                PniAuthorship.AuthoredByMystery,
                n.Asserts,
                condition: n.HasCondition ? new DisclosureCondition.Unevaluable(n.EntryId) : null,
                contraryTo: n.ContraryTo,
                knowledgeExemption: n.Exemption is { } exemption ? AuthoredId.Parse(exemption).Value : null,
                surface: n.Surface));
        }

        return new IntervieweeHoldings(profile, knowledge, beliefs, [], new StatementLog(), narratives);
    }
}

/// <summary>
/// The pipeline option that uses the ResponsePlan for the witness content (task 3.6). It is the provisional one-call adapter with a different permitted-context source and its own label.
/// It is NOT the full pipeline: interpretation (3.5) is not wired, and there is no validator, retry, fallback or commit until 3.10.
/// </summary>
public sealed class PlannedContextPipelineFactory(IPermittedContextSource context, int? maxTokens, int? modelSeed = null) : IPipelineFactory
{
    public static readonly PipelineCapabilities PlannedCapabilities = new(
        "provisional-provider-adapter+response-plan",
        IsProvisional: true,
        ValidatesOutput: false,
        ReportsRetries: false,
        ReportsFallbacks: false,
        ReportsCommits: false,
        "One RealiseAsync call per turn. The permitted context comes from the 3.6 ResponsePlan over all topics of the interviewee (not selected per turn: the question-to-topic mapping is an open Owner decision). "
        + "Not the full pipeline: no interpretation (3.5 is not wired), validator, retry, fallback or commit until task 3.10, and no job queue until 3.13.");

    public PipelineCapabilities Capabilities => PlannedCapabilities;

    public IDialoguePipeline Create(IDialogueProvider provider) => new ProvisionalProviderPipeline(provider, context, maxTokens, modelSeed, PlannedCapabilities);
}
