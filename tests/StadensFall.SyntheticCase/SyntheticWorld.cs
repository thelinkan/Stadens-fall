using StadensFall.Application.Commands;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Locking;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;
using StadensFall.Content.Validation;
using StadensFall.Core.Archive;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using StadensFall.TestSupport.Dialogue;
using StadensFall.Time;

namespace StadensFall.SyntheticCase;

/// <summary>A world clock that moves only when the harness says so. Machine time is never read.</summary>
public sealed class ManualClock(WorldInstant start) : IWorldClock
{
    public WorldInstant Now { get; private set; } = start;

    public void Advance(long milliseconds) => Now = Now.PlusMilliseconds(milliseconds);
}

/// <summary>A synthetic content definition that does not hold together: a missing content definition, an unreadable package or a code-side part that the content does not back.</summary>
public sealed class SyntheticCaseException(string message) : InvalidOperationException(message);

/// <summary>An authored narrative entry as the harness reads it from the locked content: what one person may say about one topic.</summary>
public sealed record AuthoredNarrative(
    string EntryId,
    EntityId Person,
    string Topic,
    AssertionMode Mode,
    bool Discloses,
    IReadOnlyList<Assertion> Asserts,
    IReadOnlyList<PropositionId>? ContraryTo = null,
    string? Exemption = null,
    bool HasCondition = false,
    IReadOnlyList<SurfaceFragment>? Surface = null,
    Certainty? StatedCertainty = null);

/// <summary>
/// One <c>information_entry</c> of the locked content: what one person holds (knowledge or belief), with its source (contracts 3.11). Internal test data. A belief carries no certainty in
/// the content form, so the harness reads none (it is not invented).
/// </summary>
public sealed record AuthoredHolding(EntityId Person, Assertion Content, bool IsKnowledge, InformationSourceKind Source);

/// <summary>
/// One synthetic investigation, built through the real pipeline (task 2.31): the package directory is validated by the real <see cref="ContentValidator"/>, locked by the real
/// <see cref="ContentLockFactory"/> (with the archive set that the real <see cref="ArchiveSetResolver"/> resolves for the case), reopened by the real locked validation, and the
/// <see cref="ScenarioRules"/> are read from the locked protected content by the real <see cref="ScenarioRulesReader"/>. The session is the real <see cref="GameSession"/>, with
/// the real <see cref="CaseEvaluator"/> and a real <see cref="SolutionStore"/>. Nothing is mocked.
/// <para>
/// What the code adds beyond the content is listed in <see cref="SyntheticSpec"/>. Every such part is cross-checked here, so the code cannot invent a source, a person, an archive
/// entry or a topic: the build fails when the content does not define it.
/// </para>
/// </summary>
public sealed class SyntheticWorld
{
    private const string CareerHex = "0123456789abcdef0123456789abcdef";

    private SyntheticWorld(
        SyntheticSpec spec,
        ContentLock contentLock,
        IContentResolver resolver,
        ScenarioRules rules,
        WorldInstant caseStart,
        ManualClock clock,
        GameSession session,
        SessionToken token,
        InvestigationState investigation,
        StatementLog statements,
        PlayerKnownStatements known,
        IGeneratedIdSource ids,
        PoliceArchive archive,
        CareerTimeline timeline,
        PermissionView permissions,
        ScriptedDialogueProvider dialogue,
        SolutionStore solution,
        Reference<PersonKind> player,
        IReadOnlyDictionary<string, EntityId> people,
        IReadOnlyDictionary<string, string> personNames,
        IReadOnlyList<AuthoredNarrative> narratives,
        IReadOnlyList<AuthoredHolding> holdings,
        InterviewState interviews)
    {
        Interviews = interviews;
        Spec = spec;
        Holdings = holdings;
        Lock = contentLock;
        Resolver = resolver;
        Rules = rules;
        CaseStart = caseStart;
        Clock = clock;
        Session = session;
        Token = token;
        Investigation = investigation;
        Statements = statements;
        KnownStatements = known;
        Ids = ids;
        Archive = archive;
        Timeline = timeline;
        Permissions = permissions;
        Dialogue = dialogue;
        Solution = solution;
        Player = player;
        People = people;
        PersonNames = personNames;
        Narratives = narratives;
    }

    public SyntheticSpec Spec { get; }

    public ContentLock Lock { get; }

    public IContentResolver Resolver { get; }

    /// <summary>The protected scenario rules, read from the locked content. Internal: only the evaluator and tests use them, never a player-facing output.</summary>
    public ScenarioRules Rules { get; }

    public WorldInstant CaseStart { get; }

    public ManualClock Clock { get; }

    public GameSession Session { get; }

    public SessionToken Token { get; }

    /// <summary>The investigation layer. Tests may read it to check preserved state. The harness never mutates it: every change goes through <see cref="Session"/>.</summary>
    public InvestigationState Investigation { get; }

    public StatementLog Statements { get; }

    /// <summary>The interview state of the session (interpersonal state, claims, transcripts). Tests may read it. Only the interview commit changes it.</summary>
    public InterviewState Interviews { get; }

    public PlayerKnownStatements KnownStatements { get; }

    public IGeneratedIdSource Ids { get; }

    public PoliceArchive Archive { get; }

    public CareerTimeline Timeline { get; }

    public PermissionView Permissions { get; }

    public ScriptedDialogueProvider Dialogue { get; }

    public SolutionStore Solution { get; }

    /// <summary>The Player character: a generated identity of the career (the Player is not authored town content).</summary>
    public Reference<PersonKind> Player { get; }

    public IReadOnlyDictionary<string, EntityId> People { get; }

    /// <summary>The display name of each person, taken from the content definition.</summary>
    public IReadOnlyDictionary<string, string> PersonNames { get; }

    /// <summary>The authored narrative entries of the locked content.</summary>
    public IReadOnlyList<AuthoredNarrative> Narratives { get; }

    /// <summary>What each person holds, from the <c>information_entry</c> definitions of the locked content. Internal: used to build the holdings of an interviewee (task 3.6), never shown to a model.</summary>
    public IReadOnlyList<AuthoredHolding> Holdings { get; }

    /// <summary>The repository root (the directory with <c>StadensFall.slnx</c>).</summary>
    public static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "StadensFall.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new SyntheticCaseException("StadensFall.slnx was not found above the test output directory.");
    }

    public static string ContentDirectory(SyntheticSpec spec) => Path.Combine(RepositoryRoot(), "tests", "fixtures", "content", spec.ContentDirectory);

    /// <summary>The validator that every synthetic case uses: the development engine, the embedded schemas, the NodaTime-backed civil-time rules, the development profile.</summary>
    public static ContentValidator CreateValidator()
    {
        var schemas = SchemaCatalogue.FromEmbedded(1);
        return new ContentValidator(EngineProfile.CreateDevelopment(), new CorvusSchemaValidator(schemas), NodaTimeCivilTimeRules.Instance, ValidationProfile.Development, schemas);
    }

    private static AuthoredId Id(string text) =>
        AuthoredId.Parse(text) is { IsSuccess: true } parsed ? parsed.Value : throw new SyntheticCaseException($"'{text}' is not an authored identifier.");

    public static SyntheticWorld Build(SyntheticSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        // 1. The real pipeline: validate the whole package directory, lock exactly the closure of the case, and reopen the lock.
        var root = new DirectoryPackageSource(ContentDirectory(spec));
        var validator = CreateValidator();
        var validation = validator.ValidateContentRoot(root);
        var errors = validation.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            throw new SyntheticCaseException($"The content of '{spec.Name}' does not validate: " + string.Join(" | ", errors.Select(e => e.ToString())));
        }

        var installed = PackageDiscovery.Discover(root).Packages.Select(p => p.Source).ToList();
        var mystery = Id(spec.MysteryId);
        var startText = validation.UsablePackages.SelectMany(p => p.Definitions).FirstOrDefault(d => d.Kind == "mystery" && d.Id == mystery)?.Body.GetString("start")
            ?? throw new SyntheticCaseException($"The mystery '{spec.MysteryId}' has no start in the content.");
        var start = InstantParser.Parse(startText, NodaTimeCivilTimeRules.Instance).Instant
            ?? throw new SyntheticCaseException($"The start '{startText}' of the mystery does not parse.");

        var archiveFiles = spec.ArchiveFiles.Select(f => ToHistoricalFile(f, start)).ToList();
        var archiveSet = ArchiveSetResolver.Resolve(archiveFiles, mystery, start);
        var created = ContentLockFactory.Create(validator, installed, new ContentLockRequest(mystery, Id(spec.CasePackageId), Id(spec.CampaignPackageId)), archiveEntries: archiveSet);
        if (!created.Succeeded)
        {
            throw new SyntheticCaseException($"The content lock of '{spec.Name}' was refused: " + string.Join(" | ", created.Diagnostics.Select(d => d.ToString())));
        }

        var opened = validator.ValidateLocked(created.Lock!, installed);
        if (opened.Resolver is not { } resolver)
        {
            throw new SyntheticCaseException($"The locked content of '{spec.Name}' does not open: " + string.Join(" | ", opened.Diagnostics.Select(d => d.ToString())));
        }

        EntityKind? KindOf(string id) =>
            AuthoredId.Parse(id) is { IsSuccess: true } parsed && resolver.Definition(parsed.Value) is { } found && EntityKindNames.TryParse(found.Kind, out var kind) ? kind : null;

        var casePackage = resolver.Package(Id(spec.CasePackageId)) ?? throw new SyntheticCaseException("The case package is not in the lock.");
        var rules = ScenarioRulesReader.TryRead(casePackage, KindOf) ?? throw new SyntheticCaseException("The locked case package gives no scenario rules.");

        // 2. Cross-check every code-side part against the locked content.
        EntityKind RequireKind(string id, params EntityKind[] allowed)
        {
            var kind = KindOf(id) ?? throw new SyntheticCaseException($"The content does not define '{id}'.");
            return allowed.Contains(kind) ? kind : throw new SyntheticCaseException($"'{id}' is a {kind} definition, not one of {string.Join(", ", allowed)}.");
        }

        foreach (var location in spec.Locations)
        {
            RequireKind(location.Id, EntityKind.Location);
        }

        EntityId LocationOf(string id) =>
            spec.Locations.Any(l => l.Id == id) ? EntityId.Authored(EntityKind.Location, Id(id)) : throw new SyntheticCaseException($"The location '{id}' is not one of the spec locations.");

        var people = new Dictionary<string, EntityId>(StringComparer.Ordinal);
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var person in spec.People)
        {
            RequireKind(person.Id, EntityKind.Person);
            people.Add(person.Alias, EntityId.Authored(EntityKind.Person, Id(person.Id)));
            names.Add(person.Alias, resolver.Definition(Id(person.Id))!.Body.GetString("display_name") ?? person.Alias);
        }

        RequireKind(spec.ConsultationLocationId, EntityKind.Location);

        var sources = new List<Source>();
        foreach (var source in spec.Sources)
        {
            var kind = RequireKind(source.Id, EntityKind.Record, EntityKind.Object);
            if ((kind == EntityKind.Record) != (source.Kind == SourceKind.Document))
            {
                throw new SyntheticCaseException($"The source '{source.Id}' is a {kind} definition, which does not match its source kind {source.Kind}.");
            }

            sources.Add(new Source(
                EntityId.Authored(kind, Id(source.Id)),
                source.Kind,
                LocationOf(source.LocationId),
                SourceState.Accessible,
                Custody.InSitu,
                source.Permitted,
                Always(source.Text),
                (source.Areas ?? []).Select(a => new CaptureArea(new CaptureAreaId(Id(a.Id)), Always(a.Text))),
                contextText: source.ContextText));
        }

        // Every origin source of an evidence item exists as a source of the world, and every item area exists on its source: the rules cannot name something that is not there.
        var sourceIds = sources.Select(s => s.Id).ToHashSet();
        foreach (var item in rules.Items)
        {
            switch (item.Origin)
            {
                case SourceOrigin origin when !sourceIds.Contains(origin.Source):
                    throw new SyntheticCaseException($"The evidence item '{item.Id}' names the source '{origin.Source.Identity.Text}', which the world does not have.");
                case ArchiveEntryOrigin entry when archiveFiles.All(f => f.EntryId != entry.Entry):
                    throw new SyntheticCaseException($"The evidence item '{item.Id}' names the archive entry '{entry.Entry}', which the archive does not have.");
            }

            if (item.Area is { } area && item.Origin is SourceOrigin sourceOrigin
                && sources.First(s => s.Id == sourceOrigin.Source).FindArea(area) is null)
            {
                throw new SyntheticCaseException($"The evidence item '{item.Id}' names the area '{area}', which its source does not have.");
            }
        }

        var narratives = ReadNarratives(resolver);
        foreach (var question in spec.Questions)
        {
            if (!people.TryGetValue(question.PersonAlias, out var person))
            {
                throw new SyntheticCaseException($"The scripted question names the unknown person '{question.PersonAlias}'.");
            }

            if (!narratives.Any(n => n.Person == person && n.Topic == question.TopicId))
            {
                throw new SyntheticCaseException($"No authored narrative entry lets '{question.PersonAlias}' answer about '{question.TopicId}': a scripted answer would invent content.");
            }
        }

        // 3. The session.
        var career = CareerId.Parse(CareerHex).Value;
        var player = new Reference<PersonKind>(EntityId.Generated(EntityKind.Person, new GeneratedId(career, 1)));
        var ids = new SequentialGeneratedIdSource(career, 1);
        var clock = new ManualClock(start);
        var investigation = new InvestigationState(sources);
        var statements = new StatementLog();
        var known = new PlayerKnownStatements();
        var interviews = new InterviewState();
        foreach (var person in people.Values)
        {
            interviews.Interpersonal.Register(InterpersonalScale.Initial(new Reference<PersonKind>(person)));
        }

        var store = new ArchiveContentStore();
        foreach (var file in archiveFiles)
        {
            store.Install(file);
        }

        var archive = new PoliceArchive(store);
        var timeline = new CareerTimeline(new TimelineRevision(1));
        var permissions = PermissionView.None;
        var solution = new SolutionStore(new Solution(mystery, spec.SolutionText));
        var token = new SessionToken(new Guid("22222222-2222-2222-2222-222222222222"));
        var session = new GameSession(
            token,
            clock,
            investigation,
            statements,
            ids,
            knownStatements: known,
            archive: new ArchiveAccess(archive, created.Lock!, () => timeline, () => permissions),
            caseEvaluation: new CaseEvaluationAccess(new CaseEvaluator(), rules, solution),
            authoredNarratives: new AuthoredNarrativeAccess(narratives.Select(n => EntryOf(spec, people, n))),
            interviews: interviews);
        var dialogue = new ScriptedDialogueProvider(spec.Questions.Select(q => new KeyValuePair<string, string>(Prompt(q.PersonAlias, q.Question), q.Reply)));

        return new SyntheticWorld(spec, created.Lock!, resolver, rules, start, clock, session, token, investigation, statements, known, ids, archive, timeline, permissions, dialogue, solution, player, people, names, narratives, ReadHoldings(resolver), interviews);
    }

    /// <summary>
    /// The entry of an authored narrative as Core reads it. The approved synthetic fixtures carry no <c>surface</c> (contracts 3.13), so the Swedish wording of an answer exists only in the scripted
    /// replies of the spec. For an entry that has exactly one assertion and a scripted reply, that reply is the authored required fragment of the assertion: <b>harness-only wording</b>, a stand-in
    /// for authored surface content, so that the synthetic investigation can be interviewed through the real pipeline (task 3.10). The fixtures are not changed. An entry without a scripted reply
    /// has no wording, and the pipeline then reports a content limitation and records nothing.
    /// </summary>
    private static PniEntry EntryOf(SyntheticSpec spec, IReadOnlyDictionary<string, EntityId> people, AuthoredNarrative n)
    {
        IReadOnlyList<SurfaceFragment> surface = n.Surface is { Count: > 0 } authored ? authored : [];
        if (surface.Count == 0 && n.Discloses && n.Asserts.Count == 1
            && spec.Questions.FirstOrDefault(q => people.TryGetValue(q.PersonAlias, out var person) && person == n.Person && q.TopicId == n.Topic) is { } question)
        {
            surface = [new SurfaceFragment(n.Asserts[0], question.Reply)];
        }

        return new PniEntry(
            new PniEntryId(Id(n.EntryId)),
            new Reference<PersonKind>(n.Person),
            new PropositionId(Id(n.Topic)),
            n.Mode,
            n.Discloses ? DisclosurePermission.Disclose : DisclosurePermission.Withhold,
            PniAuthorship.AuthoredByMystery,
            n.Asserts,
            condition: n.HasCondition ? new DisclosureCondition.Unevaluable(n.EntryId) : null,
            contraryTo: n.ContraryTo,
            knowledgeExemption: n.Exemption is { } exemption ? Id(exemption) : null,
            surface: surface,
            statedCertainty: n.StatedCertainty);
    }

    private static readonly KnowledgeGrant HarnessGrant = KnowledgeGrant.ByAuthoredAssignment(Id("harness:assignment/synthetic-content"));

    /// <summary>
    /// What Game_Core holds about a person of this world as an interviewee (the holdings that the <see cref="ResponsePlanner"/> reads): the profile, what the person knows and believes, and the
    /// authored entries, read from the locked content. The provenance comes from the content definition. Nothing here is protected truth beyond what the person holds.
    /// </summary>
    public IntervieweeHoldings HoldingsOf(EntityId person)
    {
        ArgumentNullException.ThrowIfNull(person);
        var reference = new Reference<PersonKind>(person);
        var provenance = Resolver.Definition(Id(person.Identity.Text))?.Body.GetString("provenance") switch
        {
            "reviewed_generated" => PersonProvenance.ReviewedGenerated,
            "runtime_generated" => PersonProvenance.RuntimeGenerated,
            _ => PersonProvenance.Authored,
        };

        // Presence and recurrence are not read by the planner. The harness has no case involvement data of a synthetic person, so none is given.
        var profile = new PersonProfile(person, provenance, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        var knowledge = new KnowledgeState(reference);
        var beliefs = new BeliefState(reference);
        foreach (var held in Holdings.Where(h => h.Person.Equals(person)))
        {
            var information = new InformationEntry(held.Content, new InformationSource(held.Source, Known.Unknown<TimeKnown>()));
            if (held.IsKnowledge)
            {
                knowledge.Grant(information, HarnessGrant);
            }
            else
            {
                // The content form of a belief carries no certainty (contracts 3.11). Medium is a harness placeholder that nothing reads.
                beliefs.Add(new BeliefEntry(information, Certainty.Medium));
            }
        }

        var narratives = new PermittedNarrativeInformation();
        foreach (var n in Narratives.Where(n => n.Person.Equals(person)))
        {
            narratives.Add(EntryOf(Spec, People, n));
        }

        return new IntervieweeHoldings(profile, knowledge, beliefs, [], new StatementLog(), narratives);
    }

    /// <summary>The prompt that the harness sends to the provider: values only, the person alias and the question text.</summary>
    public static string Prompt(string personAlias, string question) => personAlias + "|" + question;

    private static History<string> Always(string text)
    {
        var history = new History<string>();
        history.Append(new Dated<string>(text, TimeInterval.StartingAt(WorldInstant.PlayableStart), ValueSource.Authored));
        return history;
    }

    private static AuthoredHistoricalFile ToHistoricalFile(SpecArchiveFile file, WorldInstant start)
    {
        var visibleFrom = file.VisibleFromOffsetDays is { } days ? (WorldInstant?)(days == 0 ? WorldInstant.PlayableStart : start.PlusMilliseconds(days * 86_400_000L)) : null;
        return new AuthoredHistoricalFile(
            Id(file.Id),
            file.Title,
            file.Text,
            new ArchiveAvailability(visibleFrom, null, null),
            file.RequiredAccessId is null ? null : Id(file.RequiredAccessId),
            file.ContextText);
    }

    private static List<AuthoredNarrative> ReadNarratives(IContentResolver resolver)
    {
        var result = new List<AuthoredNarrative>();
        foreach (var definition in resolver.Packages.SelectMany(p => p.Definitions).Where(d => d.Kind == "narrative_entry"))
        {
            var body = definition.Body;
            var mode = body.GetString("mode") switch
            {
                "observation" => AssertionMode.Observation,
                "belief" => AssertionMode.Belief,
                "report" => AssertionMode.Report,
                "intentionally_contrary_to_belief" => AssertionMode.IntentionallyContraryToBelief,
                "omission" => AssertionMode.Omission,
                var other => throw new SyntheticCaseException($"Unknown narrative mode '{other}'."),
            };
            var asserts = (body.GetArray("asserts")?.Items.OfType<ContentJsonObject>() ?? [])
                .Select(a => new Assertion(new PropositionId(Id(a.GetString("proposition")!)), a.GetString("polarity") == "denies" ? Polarity.Denies : Polarity.Affirms))
                .ToList();
            result.Add(new AuthoredNarrative(
                definition.Id.Value,
                EntityId.Authored(EntityKind.Person, Id(body.GetString("person")!)),
                body.GetString("topic")!,
                mode,
                body.GetString("permission") == "disclose",
                asserts,
                [.. (body.GetArray("contrary_to")?.Items.OfType<ContentJsonString>() ?? []).Select(s => new PropositionId(Id(s.Value)))],
                body.GetString("knowledge_exemption"),
                body.Get("condition") is not null,
                DialogueContentReader.ReadSurface(body),
                DialogueContentReader.ReadStatedCertainty(body)));
        }

        return result;
    }

    private static List<AuthoredHolding> ReadHoldings(IContentResolver resolver)
    {
        var result = new List<AuthoredHolding>();
        foreach (var definition in resolver.Packages.SelectMany(p => p.Definitions).Where(d => d.Kind == "information_entry"))
        {
            var body = definition.Body;
            var source = body.GetString("source") switch
            {
                "direct_observation" => InformationSourceKind.DirectObservation,
                "communication" => InformationSourceKind.Communication,
                "public_report" => InformationSourceKind.PublicReport,
                "record" => InformationSourceKind.Record,
                "inference" => InformationSourceKind.Inference,
                "prior_experience" => InformationSourceKind.PriorExperience,
                "authored_assignment" => InformationSourceKind.AuthoredAssignment,
                var other => throw new SyntheticCaseException($"Unknown information source '{other}'."),
            };
            result.Add(new AuthoredHolding(
                EntityId.Authored(EntityKind.Person, Id(body.GetString("person")!)),
                new Assertion(new PropositionId(Id(body.GetString("proposition")!)), body.GetString("polarity") == "denies" ? Polarity.Denies : Polarity.Affirms),
                body.GetString("state") == "knowledge",
                source));
        }

        return result;
    }
}
