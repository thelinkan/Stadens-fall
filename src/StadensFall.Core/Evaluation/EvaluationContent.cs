using System.Collections.Immutable;
using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;

namespace StadensFall.Core.Evaluation;

// The scenario-rule data of the Case_Evaluator (task 2.28, OD-09, content contracts 3.12). Everything here is protected scenario data: the correct suspect, the evidence
// mappings, the sufficient and supplementation combinations and the counter-evidence rules are authored content and never engine logic. All types are
// [NotForPlayerProjection]. There is no numeric member anywhere: strength is a two-word ordered scale that is only ever compared, never summed or counted.

/// <summary>
/// The two internal qualitative strength levels (OD-09 decision 3). They are compared only by order. Absence of support is neither an item nor a level, and
/// several <see cref="Indication"/> items never become <see cref="Strong"/> through their number. Never shown to the Player.
/// </summary>
public enum EvidenceStrength
{
    Indication = 0,
    Strong = 1,
}

/// <summary>
/// Where an evidence item comes from (OD-09 decision 6). A closed, extensible set of typed origins: <see cref="SourceOrigin"/> and <see cref="ArchiveEntryOrigin"/> exist at
/// M01. Later acquisition forms add their own typed origin in the task that implements them (interview statements, tasks 7.2 and 3.10, and examination results, M06),
/// preserving captured content and provenance. An origin kind that is not defined here cannot be authored.
/// </summary>
[NotForPlayerProjection]
public abstract record ItemOrigin
{
    private protected ItemOrigin()
    {
    }
}

/// <summary>The origin is an evidence source in the world (a document or physical item).</summary>
[NotForPlayerProjection]
public sealed record SourceOrigin : ItemOrigin
{
    public SourceOrigin(EntityId source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Source = source;
    }

    public EntityId Source { get; }
}

/// <summary>The origin is a police archive entry (the archive identity that an acquired archive record keeps, R28.16).</summary>
[NotForPlayerProjection]
public sealed record ArchiveEntryOrigin : ItemOrigin
{
    public ArchiveEntryOrigin(ArchiveEntryId entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Entry = entry;
    }

    public ArchiveEntryId Entry { get; }
}

/// <summary>
/// The origin is a statement that was committed in an interview the Player took part in, or acquired through a transcript (task 3.10, OD-09 decision 6). It preserves the captured content and its
/// provenance: the statement as it was made and recorded. An assertion is not a support relation (OD-09 decision 7): a statement supports or contradicts a proposition only through an AUTHORED
/// evidence item whose origin names it, so a statement, and in particular a lie, supports nothing that no authored item says it supports. The statement identity is generated in play, so the
/// content form of such an item is task 7.2 (needs Owner approval). Until then only code (tests) builds one.
/// </summary>
[NotForPlayerProjection]
public sealed record StatementOrigin : ItemOrigin
{
    public StatementOrigin(StatementId statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        Statement = statement;
    }

    public StatementId Statement { get; }
}

/// <summary>Identifier of an authored evidence item.</summary>
[NotForPlayerProjection]
public sealed record EvidenceItemId
{
    public EvidenceItemId(AuthoredId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        Id = id;
    }

    public AuthoredId Id { get; }

    public override string ToString() => Id.Value;
}

/// <summary>One authored relation of an evidence item to a proposition: polarity, and the strength of what the item establishes.</summary>
[NotForPlayerProjection]
public sealed record EvidenceRelation
{
    public EvidenceRelation(PropositionId proposition, RelationKind polarity, EvidenceStrength strength)
    {
        ArgumentNullException.ThrowIfNull(proposition);
        if (!Enum.IsDefined(polarity) || !Enum.IsDefined(strength))
        {
            throw new ArgumentOutOfRangeException(nameof(polarity), "Unknown polarity or strength.");
        }

        Proposition = proposition;
        Polarity = polarity;
        Strength = strength;
    }

    public PropositionId Proposition { get; }

    public RelationKind Polarity { get; }

    public EvidenceStrength Strength { get; }
}

/// <summary>
/// One piece of information that an origin establishes (contracts 3.12). It says what one item establishes, never what a record is worth. The evaluator reads it only
/// inside the Case_Evaluator. An item never both supports and contradicts one proposition (as <see cref="InformationRelations"/>).
/// </summary>
[NotForPlayerProjection]
public sealed record EvidenceItem
{
    public EvidenceItem(
        EvidenceItemId id,
        ItemOrigin origin,
        CaptureAreaId? area,
        IEnumerable<EvidenceItemId> derivedFrom,
        IEnumerable<EvidenceRelation> relations)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(origin);
        ArgumentNullException.ThrowIfNull(derivedFrom);
        ArgumentNullException.ThrowIfNull(relations);
        Id = id;
        Origin = origin;
        Area = area;
        DerivedFrom = [.. derivedFrom.Distinct()];
        Relations = [.. relations];
        if (Relations.Any(r => r is null) || DerivedFrom.Any(d => d is null))
        {
            throw new ArgumentException("A relation or a derivation is missing.", nameof(relations));
        }

        if (Relations.Select(r => (r.Proposition, r.Polarity)).Distinct().Count() != Relations.Length)
        {
            throw new ArgumentException($"Evidence item {id} states one polarity twice for a proposition.", nameof(relations));
        }

        foreach (var relation in Relations.Where(r => r.Polarity == RelationKind.Supports))
        {
            if (Relations.Any(r => r.Polarity == RelationKind.Contradicts && r.Proposition.Equals(relation.Proposition)))
            {
                throw new ArgumentException($"Evidence item {id} both supports and contradicts {relation.Proposition}.", nameof(relations));
            }
        }

        if (DerivedFrom.Contains(id))
        {
            throw new ArgumentException($"Evidence item {id} is derived from itself.", nameof(derivedFrom));
        }
    }

    public EvidenceItemId Id { get; }

    public ItemOrigin Origin { get; }

    /// <summary>The capture area that this item belongs to (a partial capture contains only items of its area), or null for an item of a whole-source capture.</summary>
    public CaptureAreaId? Area { get; }

    /// <summary>Items that this item repeats or summarises. Its root origin is then the root origin of those items (OD-09 decision 5).</summary>
    public ImmutableArray<EvidenceItemId> DerivedFrom { get; }

    public ImmutableArray<EvidenceRelation> Relations { get; }
}

/// <summary>Declares that information of <see cref="Origin"/> is not independent of <see cref="DependsOn"/> (for example an archive summary of an earlier interview). Acyclic.</summary>
[NotForPlayerProjection]
public sealed record OriginDependency
{
    public OriginDependency(ItemOrigin origin, ItemOrigin dependsOn)
    {
        ArgumentNullException.ThrowIfNull(origin);
        ArgumentNullException.ThrowIfNull(dependsOn);
        if (origin.Equals(dependsOn))
        {
            throw new ArgumentException("An origin cannot depend on itself.", nameof(dependsOn));
        }

        Origin = origin;
        DependsOn = dependsOn;
    }

    public ItemOrigin Origin { get; }

    public ItemOrigin DependsOn { get; }
}

/// <summary>
/// One requirement of a combination: a proposition that a contained, distinct, supporting item must support at least at <see cref="MinStrength"/>. <see cref="IndependentOf"/>
/// names other requirements of the same combination whose chosen item must have an independent root origin (authored corroboration, OD-09 decision 4). There is no count.
/// </summary>
[NotForPlayerProjection]
public sealed record Requirement
{
    public Requirement(string id, PropositionId proposition, EvidenceStrength minStrength, IEnumerable<string>? independentOf = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(proposition);
        if (!Enum.IsDefined(minStrength))
        {
            throw new ArgumentOutOfRangeException(nameof(minStrength), minStrength, "Unknown strength.");
        }

        Id = id;
        Proposition = proposition;
        MinStrength = minStrength;
        IndependentOf = [.. (independentOf ?? []).Distinct(StringComparer.Ordinal)];
    }

    public string Id { get; }

    public PropositionId Proposition { get; }

    public EvidenceStrength MinStrength { get; }

    public ImmutableArray<string> IndependentOf { get; }
}

/// <summary>
/// An author-defined combination of requirements. Used both for sufficient combinations and for supplementation combinations (contracts 3.12). <see cref="Suspects"/> scopes a
/// supplementation combination to some persons. Absent means it applies to any submitted suspect, so supplementation is no correctness oracle (OD-09 decision 1).
/// </summary>
[NotForPlayerProjection]
public sealed record EvidenceCombination
{
    public EvidenceCombination(string id, IEnumerable<Requirement> requires, IEnumerable<EntityId>? suspects = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(requires);
        Id = id;
        Requires = [.. requires];
        if (Requires.Length == 0 || Requires.Any(r => r is null))
        {
            throw new ArgumentException($"Combination {id} needs at least one requirement.", nameof(requires));
        }

        if (Requires.Length > ScenarioRules.MaxRequirementsPerCombination)
        {
            throw new ArgumentException($"Combination {id} exceeds the technical input-size limit of {ScenarioRules.MaxRequirementsPerCombination} requirements per combination (it bounds the assignment search and is not an evidence rule).", nameof(requires));
        }

        if (Requires.Select(r => r.Id).Distinct(StringComparer.Ordinal).Count() != Requires.Length)
        {
            throw new ArgumentException($"Combination {id} reuses a requirement identifier.", nameof(requires));
        }

        foreach (var requirement in Requires)
        {
            if (requirement.IndependentOf.Any(o => o == requirement.Id || Requires.All(r => r.Id != o)))
            {
                throw new ArgumentException($"Requirement {requirement.Id} of {id} names itself or an unknown requirement in independent_of.", nameof(requires));
            }
        }

        Suspects = suspects?.ToImmutableHashSet();
        if (Suspects is not null && (Suspects.Count == 0 || Suspects.Any(s => s is null || s.Kind != EntityKind.Person)))
        {
            throw new ArgumentException($"The suspects of {id} must be a non-empty set of persons.", nameof(suspects));
        }
    }

    public string Id { get; }

    public ImmutableArray<Requirement> Requires { get; }

    /// <summary>The persons that a supplementation combination applies to, or null for any submitted suspect. Unused by a sufficient combination.</summary>
    public IReadOnlySet<EntityId>? Suspects { get; }
}

/// <summary>A pattern over the relations of the submitted items: some item has this polarity to this proposition at least at the minimum strength (when one is named).</summary>
[NotForPlayerProjection]
public sealed record PropositionPattern
{
    public PropositionPattern(PropositionId proposition, RelationKind polarity, EvidenceStrength? minStrength = null)
    {
        ArgumentNullException.ThrowIfNull(proposition);
        if (!Enum.IsDefined(polarity) || (minStrength is { } s && !Enum.IsDefined(s)))
        {
            throw new ArgumentOutOfRangeException(nameof(polarity), "Unknown polarity or strength.");
        }

        Proposition = proposition;
        Polarity = polarity;
        MinStrength = minStrength;
    }

    public PropositionId Proposition { get; }

    public RelationKind Polarity { get; }

    public EvidenceStrength? MinStrength { get; }
}

/// <summary>A pattern over the origins of the submitted items: some item of exactly this origin has this polarity, to this proposition when one is named.</summary>
[NotForPlayerProjection]
public sealed record OriginPattern
{
    public OriginPattern(ItemOrigin origin, RelationKind polarity, PropositionId? proposition = null)
    {
        ArgumentNullException.ThrowIfNull(origin);
        if (!Enum.IsDefined(polarity))
        {
            throw new ArgumentOutOfRangeException(nameof(polarity), polarity, "Unknown polarity.");
        }

        Origin = origin;
        Polarity = polarity;
        Proposition = proposition;
    }

    public ItemOrigin Origin { get; }

    public RelationKind Polarity { get; }

    public PropositionId? Proposition { get; }
}

/// <summary>
/// The trigger of a counter-evidence rule (OD-09 decision 13): a proposition pattern, an item-origin pattern, or both (every pattern named must hold). Only genuinely
/// submitted information can trigger it. The polarity of a trigger is explicit and is <c>Contradicts</c> or <c>Qualifies</c>, never <c>Supports</c>.
/// </summary>
[NotForPlayerProjection]
public sealed record CounterTrigger
{
    public CounterTrigger(PropositionPattern? proposition, OriginPattern? origin)
    {
        if (proposition is null && origin is null)
        {
            throw new ArgumentException("A trigger needs a proposition pattern, an item-origin pattern or both.");
        }

        if (proposition?.Polarity == RelationKind.Supports || origin?.Polarity == RelationKind.Supports)
        {
            throw new ArgumentException("The polarity of a counter-evidence trigger is contradicts or qualifies.");
        }

        Proposition = proposition;
        Origin = origin;
    }

    public PropositionPattern? Proposition { get; }

    public OriginPattern? Origin { get; }
}

/// <summary>What a counter-evidence rule restricts.</summary>
[NotForPlayerProjection]
public abstract record CounterTarget
{
    private protected CounterTarget()
    {
    }
}

/// <summary>The whole submission (the target of <see cref="CounterEffect.Defeat"/>).</summary>
[NotForPlayerProjection]
public sealed record SubmissionTarget : CounterTarget;

/// <summary>Named sufficient or supplementation combinations.</summary>
[NotForPlayerProjection]
public sealed record CombinationsTarget : CounterTarget
{
    public CombinationsTarget(IEnumerable<string> combinations)
    {
        ArgumentNullException.ThrowIfNull(combinations);
        Combinations = combinations.ToImmutableHashSet(StringComparer.Ordinal);
        if (Combinations.Count == 0)
        {
            throw new ArgumentException("A combinations target names at least one combination.", nameof(combinations));
        }
    }

    public IReadOnlySet<string> Combinations { get; }
}

/// <summary>One requirement of one combination.</summary>
[NotForPlayerProjection]
public sealed record RequirementTarget : CounterTarget
{
    public RequirementTarget(string combination, string requirement)
    {
        ArgumentException.ThrowIfNullOrEmpty(combination);
        ArgumentException.ThrowIfNullOrEmpty(requirement);
        Combination = combination;
        Requirement = requirement;
    }

    public string Combination { get; }

    public string Requirement { get; }
}

/// <summary>
/// The authored qualitative effect of a counter-evidence rule (OD-09 decision 8). <see cref="Weaken"/> with a combinations target prevents those combinations from being
/// sufficient (or satisfied), and with a requirement target lowers the applicable support of that requirement to <see cref="EvidenceStrength.Indication"/>.
/// <see cref="Defeat"/> (target: the submission) prevents a successful submission. No effect ever raises an outcome.
/// </summary>
public enum CounterEffect
{
    Weaken,
    Defeat,
}

/// <summary>One authored counter-evidence rule: trigger, the suspects it applies to, target and effect.</summary>
[NotForPlayerProjection]
public sealed record CounterEvidenceRule
{
    public CounterEvidenceRule(string id, CounterTrigger trigger, IEnumerable<EntityId>? appliesTo, CounterTarget target, CounterEffect effect)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(target);
        if (!Enum.IsDefined(effect))
        {
            throw new ArgumentOutOfRangeException(nameof(effect), effect, "Unknown effect.");
        }

        // Defeat prevents a successful submission and so targets the submission. Weaken restricts combinations or one requirement.
        if ((effect == CounterEffect.Defeat) != (target is SubmissionTarget))
        {
            throw new ArgumentException($"Rule {id}: defeat targets the submission and weaken targets combinations or a requirement.", nameof(effect));
        }

        Id = id;
        Trigger = trigger;
        AppliesTo = appliesTo?.ToImmutableHashSet();
        if (AppliesTo is not null && (AppliesTo.Count == 0 || AppliesTo.Any(s => s is null || s.Kind != EntityKind.Person)))
        {
            throw new ArgumentException($"The suspects of rule {id} must be a non-empty set of persons.", nameof(appliesTo));
        }

        Target = target;
        Effect = effect;
    }

    public string Id { get; }

    public CounterTrigger Trigger { get; }

    /// <summary>The suspects that the rule concerns, or null for any submitted suspect.</summary>
    public IReadOnlySet<EntityId>? AppliesTo { get; }

    public CounterTarget Target { get; }

    public CounterEffect Effect { get; }
}

/// <summary>
/// An authored text: inline, or a package resource that the content layer resolves. The core never reads files. Exactly one of the two is set.
/// </summary>
public sealed record NoteTextRef
{
    public NoteTextRef(string? inlineText, string? resourcePath)
    {
        if ((inlineText is null) == (resourcePath is null))
        {
            throw new ArgumentException("Exactly one of an inline text and a resource path is required.");
        }

        InlineText = inlineText;
        ResourcePath = resourcePath;
    }

    public string? InlineText { get; }

    public string? ResourcePath { get; }
}

/// <summary>
/// An authored feedback note (OD-09 decision 11): shown only when its pattern is met by the submitted items. It states what the submitted material establishes, its limitation
/// or its contradiction. It contains no perpetrator, correctness, hidden combination, missing-clue location, strength level or score.
/// </summary>
[NotForPlayerProjection]
public sealed record FeedbackNoteRule
{
    public FeedbackNoteRule(string id, PropositionPattern when, NoteTextRef text)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(when);
        ArgumentNullException.ThrowIfNull(text);
        Id = id;
        When = when;
        Text = text;
    }

    public string Id { get; }

    public PropositionPattern When { get; }

    public NoteTextRef Text { get; }
}

/// <summary>
/// The scenario rules of one single-perpetrator Mystery (design section 8, contracts 3.12). Built from protected content. Immutable. It also answers the two questions about
/// items that are independent of the evaluation order: which authored items a record contains (OD-09 decision 7) and what the root origin of an item is (decision 5).
/// <para>
/// Containment is derived, not stored (task 2.28 decision). An <see cref="AcquiredRecord"/> is an immutable snapshot with its original source or archive identity and its capture
/// area. An item is contained when its origin is the record's origin and its area is within the record's capture area: a partial capture contains only items of its area, a
/// whole capture contains every item of its origin, and an item without an area belongs to a whole capture only. This depends on the snapshot and on these (locked) rules and
/// nothing else, so a later revision of the content or a record outside the submission never changes it. A later acquisition form that needs more (the producing examination
/// of an examination result, the statement of a statement origin) adds that to the record in the task that implements it (contracts 3.12).
/// </para>
/// </summary>
[NotForPlayerProjection]
public sealed class ScenarioRules
{
    /// <summary>
    /// A <b>technical input-size limit</b> on requirements per combination (contracts 3.12, task 2.28, Owner decision 7 of 2026-12-30). It is not an evidence-sufficiency rule
    /// and no gameplay meaning attaches to it. It bounds the assignment search of <see cref="CaseEvaluator"/>, a backtracking search whose worst case is the product of the
    /// candidate-item counts of the requirements and is pruned only by <c>independent_of</c> pairs. With at most 8 requirements and the handful of authored items that support a
    /// proposition, the worst case stays far below a millisecond-scale budget, while the limit is large enough that no meaningful authored route needs more. A larger value needs
    /// a better search first. The schema repeats the bound (<c>maxItems</c>, with <c>independent_of</c> at one less), and a test keeps the two equal.
    /// </summary>
    public const int MaxRequirementsPerCombination = 8;

    private readonly Dictionary<EvidenceItemId, EvidenceItem> _items;
    private readonly Dictionary<ItemOrigin, ItemOrigin> _dependencies;
    private readonly Dictionary<EvidenceItemId, ImmutableHashSet<ItemOrigin>> _roots = [];

    public ScenarioRules(
        EntityId suspect,
        IEnumerable<EvidenceItem> items,
        IEnumerable<OriginDependency> dependencies,
        IEnumerable<EvidenceCombination> combinations,
        IEnumerable<EvidenceCombination> supplementation,
        IEnumerable<CounterEvidenceRule> counterEvidence,
        IEnumerable<FeedbackNoteRule> feedbackNotes)
    {
        ArgumentNullException.ThrowIfNull(suspect);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(dependencies);
        ArgumentNullException.ThrowIfNull(combinations);
        ArgumentNullException.ThrowIfNull(supplementation);
        ArgumentNullException.ThrowIfNull(counterEvidence);
        ArgumentNullException.ThrowIfNull(feedbackNotes);
        if (suspect.Kind != EntityKind.Person)
        {
            throw new ArgumentException("The correct suspect is a person.", nameof(suspect));
        }

        Suspect = suspect;
        Items = [.. items.OrderBy(i => i.Id.Id.Value, StringComparer.Ordinal)];
        Dependencies = [.. dependencies];
        Combinations = [.. combinations.OrderBy(c => c.Id, StringComparer.Ordinal)];
        Supplementation = [.. supplementation.OrderBy(c => c.Id, StringComparer.Ordinal)];
        CounterEvidence = [.. counterEvidence.OrderBy(c => c.Id, StringComparer.Ordinal)];
        FeedbackNotes = [.. feedbackNotes.OrderBy(n => n.Id, StringComparer.Ordinal)];

        _items = [];
        foreach (var item in Items)
        {
            if (!_items.TryAdd(item.Id, item))
            {
                throw new ArgumentException($"Evidence item {item.Id} is defined twice.", nameof(items));
            }
        }

        _dependencies = [];
        foreach (var dependency in Dependencies)
        {
            if (!_dependencies.TryAdd(dependency.Origin, dependency.DependsOn))
            {
                throw new ArgumentException("An origin depends on two origins. Declare one dependency per origin.", nameof(dependencies));
            }
        }

        var all = Combinations.Concat(Supplementation).ToList();
        if (all.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count() != all.Count
            || Combinations.Length == 0
            || CounterEvidence.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count() != CounterEvidence.Length
            || FeedbackNotes.Select(n => n.Id).Distinct(StringComparer.Ordinal).Count() != FeedbackNotes.Length)
        {
            throw new ArgumentException("Combination, rule or note identifiers are reused, or there is no sufficient combination.");
        }

        foreach (var rule in CounterEvidence)
        {
            var known = rule.Target switch
            {
                SubmissionTarget => true,
                CombinationsTarget c => c.Combinations.All(id => all.Any(a => a.Id == id)),
                RequirementTarget r => all.Any(a => a.Id == r.Combination && a.Requires.Any(q => q.Id == r.Requirement)),
                _ => false,
            };
            if (!known)
            {
                throw new ArgumentException($"Counter-evidence rule {rule.Id} targets an unknown combination or requirement.", nameof(counterEvidence));
            }
        }

        foreach (var item in Items)
        {
            if (item.DerivedFrom.Any(d => !_items.ContainsKey(d)))
            {
                throw new ArgumentException($"Evidence item {item.Id} is derived from an unknown item.", nameof(items));
            }
        }

        // Acyclic: the origin chain and the derivation graph. The roots are computed once, here, and are then immutable.
        foreach (var start in _dependencies.Keys)
        {
            var seen = new HashSet<ItemOrigin> { start };
            for (var next = _dependencies[start]; _dependencies.ContainsKey(next); next = _dependencies[next])
            {
                if (!seen.Add(next))
                {
                    throw new ArgumentException("Origin dependencies form a cycle.", nameof(dependencies));
                }
            }
        }

        foreach (var item in Items)
        {
            ComputeRoots(item, []);
        }
    }

    public EntityId Suspect { get; }

    public ImmutableArray<EvidenceItem> Items { get; }

    public ImmutableArray<OriginDependency> Dependencies { get; }

    /// <summary>The sufficient combinations, by identifier.</summary>
    public ImmutableArray<EvidenceCombination> Combinations { get; }

    /// <summary>The supplementation combinations, by identifier.</summary>
    public ImmutableArray<EvidenceCombination> Supplementation { get; }

    public ImmutableArray<CounterEvidenceRule> CounterEvidence { get; }

    public ImmutableArray<FeedbackNoteRule> FeedbackNotes { get; }

    public EvidenceItem? FindItem(EvidenceItemId id) => _items.GetValueOrDefault(id);

    /// <summary>The same rules without any counter-evidence rule. For tests that compare an outcome with and without counter-evidence (Property 38).</summary>
    public ScenarioRules WithoutCounterEvidence() => new(Suspect, Items, Dependencies, Combinations, Supplementation, [], FeedbackNotes);

    /// <summary>The origin that an acquired record has, as far as an evidence item can match it: its archive identity, else its original source, else none.</summary>
    public static ItemOrigin? OriginOf(AcquiredRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return record.ArchiveEntry is not null ? new ArchiveEntryOrigin(record.ArchiveEntry)
            : record.OriginalSource is not null ? new SourceOrigin(record.OriginalSource)
            : null;
    }

    /// <summary>True when the record contains the item: what the acquisition captured (OD-09 decision 7). See the type remarks.</summary>
    public bool Contains(AcquiredRecord record, EvidenceItem item)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(item);
        if (OriginOf(record) is not { } origin || !origin.Equals(item.Origin))
        {
            return false;
        }

        return record.Payload.Area is null || (item.Area is not null && item.Area.Equals(record.Payload.Area));
    }

    /// <summary>
    /// The authored items of what was actually said and recorded (task 3.10, OD-09 decisions 6 and 7): exactly the items whose origin names one of the given statements. A statement that no
    /// authored item names establishes nothing, so a lie never supports what it asserts unless an authored item says so. The statements are taken as they were committed, never summarised.
    /// </summary>
    public IReadOnlyList<EvidenceItem> ItemsOfStatements(IEnumerable<Statement> said)
    {
        ArgumentNullException.ThrowIfNull(said);
        var ids = said.Select(s => s.Id).ToHashSet();
        return Items.Where(i => i.Origin is StatementOrigin origin && ids.Contains(origin.Statement)).ToList();
    }

    /// <summary>
    /// The distinct items that the records contain, by identifier. An item that several records contain (a photograph and a copy of one source, a repeated archive
    /// acquisition) is one item, so a duplicate copy of identical information is one input (OD-09 decision 14).
    /// </summary>
    public IReadOnlyList<EvidenceItem> ItemsContainedIn(IEnumerable<AcquiredRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var list = records.ToList();
        return Items.Where(item => list.Any(r => Contains(r, item))).ToList();
    }

    /// <summary>
    /// The root origins of an item (OD-09 decision 5, extended by Owner decision 3 of 2026-12-30): the union of the end of the declared dependency chain of the item's own origin
    /// (the origin itself when it declares none) and the root origins of every item it is derived from, transitively through both <c>derived_from</c> and <c>origin_dependency</c>.
    /// </summary>
    public IReadOnlySet<ItemOrigin> RootOrigins(EvidenceItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _roots.TryGetValue(item.Id, out var roots) ? roots : ImmutableHashSet.Create(RootOfOrigin(item.Origin));
    }

    /// <summary>
    /// True when the two items can corroborate each other: their root origins are disjoint. An item is never independent of itself. Distinct items of one root origin stay
    /// distinct items, and each can satisfy its own requirement, but they never corroborate each other (OD-09 decision 5).
    /// </summary>
    public bool AreIndependent(EvidenceItem a, EvidenceItem b) => !RootOrigins(a).Overlaps(RootOrigins(b));

    private ItemOrigin RootOfOrigin(ItemOrigin origin)
    {
        while (_dependencies.TryGetValue(origin, out var next))
        {
            origin = next;
        }

        return origin;
    }

    private ImmutableHashSet<ItemOrigin> ComputeRoots(EvidenceItem item, HashSet<EvidenceItemId> path)
    {
        if (_roots.TryGetValue(item.Id, out var known))
        {
            return known;
        }

        if (!path.Add(item.Id))
        {
            throw new ArgumentException($"Evidence item {item.Id} is derived from itself through other items.");
        }

        // The safe reading of "underlying sources" (Owner decision 3 of 2026-12-30): the union of the end of the item's own origin-dependency chain and the roots of everything
        // it is derived from, each followed transitively through both mechanisms. Overlap is then detected through either path, so a derived document, an archive summary or a
        // copied statement never becomes independent corroboration merely because it has another identifier.
        var roots = item.DerivedFrom.Aggregate(
            ImmutableHashSet.Create(RootOfOrigin(item.Origin)),
            (set, id) => set.Union(ComputeRoots(_items[id], path)));
        path.Remove(item.Id);
        _roots[item.Id] = roots;
        return roots;
    }
}
