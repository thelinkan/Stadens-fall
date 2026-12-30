using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Core.Archive;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;

namespace StadensFall.Content.Validation;

/// <summary>
/// Builds the <see cref="ScenarioRules"/> of the Case_Evaluator from the protected definitions of one mystery package (task 2.28, contracts 3.12): the <c>case_evaluation</c>, the
/// <c>evidence_item</c> definitions and the <c>origin_dependency</c> definitions of that package. The rules are data. Nothing about the perpetrator, the evidence mappings, the combinations
/// or the counter-evidence is decided here. A package that does not validate gives no rules, and the validator reports why (the reader reports no diagnostics itself).
/// </summary>
public static class ScenarioRulesReader
{
    /// <summary>
    /// Reads the rules. <paramref name="kindOfEntity"/> gives the entity kind that the definition of an authored identifier has (the kind of an evidence source is not part of its
    /// identifier, contracts 3.1), or null when it is not defined. Returns null when the package has no <c>case_evaluation</c> or a definition does not read.
    /// </summary>
    public static ScenarioRules? TryRead(LoadedPackage package, Func<string, EntityKind?> kindOfEntity)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(kindOfEntity);
        var evaluations = package.Definitions.Where(d => d.Kind == "case_evaluation").ToList();
        if (evaluations.Count != 1)
        {
            return null;
        }

        try
        {
            var body = evaluations[0].Body;
            var items = package.Definitions.Where(d => d.Kind == "evidence_item").Select(d => ReadItem(d.Id, d.Body, kindOfEntity)).ToList();
            var dependencies = package.Definitions.Where(d => d.Kind == "origin_dependency")
                .Select(d => new OriginDependency(ReadOrigin(d.Body.GetObject("origin"), kindOfEntity), ReadOrigin(d.Body.GetObject("depends_on"), kindOfEntity)))
                .ToList();
            return new ScenarioRules(
                Person(body.GetString("suspect")),
                items,
                dependencies,
                Items(body.GetArray("combinations")).Select(ReadCombination).ToList(),
                Items(body.GetArray("supplementation")).Select(ReadCombination).ToList(),
                Items(body.GetArray("counter_evidence")).Select(r => ReadRule(r, kindOfEntity)).ToList(),
                Items(body.GetArray("feedback_notes")).Select(ReadNote).ToList());
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            return null;
        }
    }

    private static IEnumerable<ContentJsonObject> Items(ContentJsonArray? array) => array?.Items.OfType<ContentJsonObject>() ?? [];

    private static AuthoredId Id(string? text) =>
        AuthoredId.Parse(text) is { IsSuccess: true } parsed ? parsed.Value : throw new ArgumentException($"'{text}' is not an authored identifier.");

    private static EntityId Person(string? text) => EntityId.Authored(EntityKind.Person, Id(text));

    private static PropositionId Proposition(string? text) => new(Id(text));

    private static RelationKind Polarity(string? text) => text switch
    {
        "supports" => RelationKind.Supports,
        "contradicts" => RelationKind.Contradicts,
        "qualifies" => RelationKind.Qualifies,
        _ => throw new ArgumentException($"Unknown polarity '{text}'."),
    };

    private static EvidenceStrength Strength(string? text) => text switch
    {
        "indication" => EvidenceStrength.Indication,
        "strong" => EvidenceStrength.Strong,
        _ => throw new ArgumentException($"Unknown strength '{text}'."),
    };

    private static EvidenceStrength? OptionalStrength(string? text) => text is null ? null : Strength(text);

    private static ItemOrigin ReadOrigin(ContentJsonObject? origin, Func<string, EntityKind?> kindOfEntity)
    {
        if (origin is null)
        {
            throw new ArgumentException("An origin is missing.");
        }

        if (origin.GetString("source") is { } source)
        {
            return new SourceOrigin(EntityId.Authored(kindOfEntity(source) ?? throw new ArgumentException($"'{source}' is not defined."), Id(source)));
        }

        return origin.GetString("archive_entry") is { } entry
            ? new ArchiveEntryOrigin(ArchiveEntryId.Authored(Id(entry)))
            : throw new ArgumentException("An origin names neither a source nor an archive entry.");
    }

    private static EvidenceItem ReadItem(AuthoredId id, ContentJsonObject body, Func<string, EntityKind?> kindOfEntity) =>
        new(
            new EvidenceItemId(id),
            ReadOrigin(body.GetObject("origin"), kindOfEntity),
            body.GetString("area") is { } area ? new CaptureAreaId(Id(area)) : null,
            (body.GetArray("derived_from")?.Items.OfType<ContentJsonString>() ?? []).Select(s => new EvidenceItemId(Id(s.Value))).ToList(),
            Items(body.GetArray("relations")).Select(r =>
                new EvidenceRelation(Proposition(r.GetString("proposition")), Polarity(r.GetString("polarity")), Strength(r.GetString("strength")))).ToList());

    private static EvidenceCombination ReadCombination(ContentJsonObject body)
    {
        var requirements = Items(body.GetArray("requires")).Select(r => new Requirement(
            r.GetString("id")!,
            Proposition(r.GetString("proposition")),
            Strength(r.GetString("min_strength")),
            (r.GetArray("independent_of")?.Items.OfType<ContentJsonString>() ?? []).Select(s => s.Value))).ToList();
        var suspects = body.GetArray("suspects")?.Items.OfType<ContentJsonString>().Select(s => Person(s.Value)).ToList();
        return new EvidenceCombination(body.GetString("id")!, requirements, suspects);
    }

    private static PropositionPattern ReadPropositionPattern(ContentJsonObject pattern) =>
        new(Proposition(pattern.GetString("proposition")), Polarity(pattern.GetString("polarity")), OptionalStrength(pattern.GetString("min_strength")));

    private static CounterEvidenceRule ReadRule(ContentJsonObject body, Func<string, EntityKind?> kindOfEntity)
    {
        var trigger = body.GetObject("trigger") ?? throw new ArgumentException("A rule has no trigger.");
        var origin = trigger.GetObject("origin_pattern");
        var target = body.GetObject("target") ?? throw new ArgumentException("A rule has no target.");
        CounterTarget readTarget = target switch
        {
            _ when target.Get("submission") is not null => new SubmissionTarget(),
            _ when target.GetArray("combinations") is { } combinations => new CombinationsTarget(combinations.Items.OfType<ContentJsonString>().Select(s => s.Value)),
            _ when target.GetObject("requirement") is { } requirement => new RequirementTarget(requirement.GetString("combination")!, requirement.GetString("requirement")!),
            _ => throw new ArgumentException("A rule target names no submission, combinations or requirement."),
        };
        return new CounterEvidenceRule(
            body.GetString("id")!,
            new CounterTrigger(
                trigger.GetObject("proposition_pattern") is { } p ? ReadPropositionPattern(p) : null,
                origin is null
                    ? null
                    : new OriginPattern(
                        ReadOrigin(origin.GetObject("origin"), kindOfEntity),
                        Polarity(origin.GetString("polarity")),
                        origin.GetString("proposition") is { } proposition ? Proposition(proposition) : null)),
            body.GetArray("applies_to")?.Items.OfType<ContentJsonString>().Select(s => Person(s.Value)).ToList(),
            readTarget,
            body.GetString("effect") switch
            {
                "weaken" => CounterEffect.Weaken,
                "defeat" => CounterEffect.Defeat,
                var other => throw new ArgumentException($"Unknown effect '{other}'."),
            });
    }

    private static FeedbackNoteRule ReadNote(ContentJsonObject body)
    {
        var text = body.Get("text");
        var reference = text switch
        {
            ContentJsonString inline => new NoteTextRef(inline.Value, null),
            ContentJsonObject resource when resource.GetString("resource") is { } path => new NoteTextRef(null, path),
            _ => throw new ArgumentException("A note has no text."),
        };
        return new FeedbackNoteRule(body.GetString("id")!, ReadPropositionPattern(body.GetObject("when") ?? throw new ArgumentException("A note has no pattern.")), reference);
    }
}
