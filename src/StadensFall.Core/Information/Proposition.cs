using System.Collections.Immutable;
using StadensFall.Core.Identity;

namespace StadensFall.Core.Information;

/// <summary>
/// A claim that can be supported, contradicted or considered, independent of any Swedish sentence (domain model 6.1).
/// Minimal on purpose: a stable id and optional typed subjects. There is no natural-language parsing. Equality is by id.
/// The truth of a proposition is held by <see cref="WorldFacts"/>, never here.
/// </summary>
public sealed class Proposition : IEquatable<Proposition>
{
    public Proposition(PropositionId id, IEnumerable<EntityId>? subjects = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        Id = id;
        Subjects = subjects is null ? [] : [.. subjects];
        if (Subjects.Any(s => s is null))
        {
            throw new ArgumentException("A subject must not be null.", nameof(subjects));
        }
    }

    public PropositionId Id { get; }

    /// <summary>The entities this proposition is about (for example the person and the location). May be empty.</summary>
    public ImmutableArray<EntityId> Subjects { get; }

    public bool Equals(Proposition? other) => other is not null && Id.Equals(other.Id);

    public override bool Equals(object? obj) => Equals(obj as Proposition);

    public override int GetHashCode() => Id.GetHashCode();

    public override string ToString() => Id.ToString();
}

/// <summary>Whether an assertion affirms or denies a proposition.</summary>
public enum Polarity
{
    Affirms,
    Denies,
}

/// <summary>One asserted proposition with its polarity, as stated, observed, believed or permitted.</summary>
public readonly record struct Assertion(PropositionId Proposition, Polarity Polarity)
{
    public Polarity Opposite => Polarity == Polarity.Affirms ? Polarity.Denies : Polarity.Affirms;
}

/// <summary>Stated or held certainty. Words only, no number scale.</summary>
public enum Certainty
{
    Low,
    Medium,
    High,
    Certain,
}

/// <summary>The kinds of information item that can relate to a proposition (design section 2).</summary>
public enum InformationItemKind
{
    Statement,
    Observation,
    Record,
    AnalysisResult,
}

/// <summary>Reference to one information item.</summary>
public sealed record InformationItemId
{
    public InformationItemId(InformationItemKind kind, EntityIdentity identity)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown information item kind.");
        }

        ArgumentNullException.ThrowIfNull(identity);
        Kind = kind;
        Identity = identity;
    }

    public InformationItemKind Kind { get; }

    public EntityIdentity Identity { get; }

    public static InformationItemId For(StatementId id) => new(InformationItemKind.Statement, id.Identity);

    public static InformationItemId For(ObservationId id) => new(InformationItemKind.Observation, id.Identity);
}

public enum RelationKind
{
    Supports,
    Contradicts,
    Qualifies,
}

/// <summary>
/// An explicit, authored relation from an information item to a proposition (R9.5, domain model 6.3).
/// Relations are never inferred by the engine or by a model.
/// </summary>
public sealed record InformationRelation
{
    public InformationRelation(InformationItemId item, PropositionId proposition, RelationKind kind)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(proposition);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown relation kind.");
        }

        Item = item;
        Proposition = proposition;
        Kind = kind;
    }

    public InformationItemId Item { get; }

    public PropositionId Proposition { get; }

    public RelationKind Kind { get; }
}

public enum RelationAddOutcome
{
    Added,

    /// <summary>The identical relation is already stored.</summary>
    Duplicate,

    /// <summary>The item already supports (or contradicts) this proposition, so the opposite relation is rejected.</summary>
    ConflictsWithExistingRelation,
}

/// <summary>
/// The authored relation set. Many-to-many: one item may support several propositions and contradict others, and one
/// proposition may be related to many items (R9.5). There is no query that derives a verdict, a score or a "decisive" flag.
/// The absence of a relation is not a relation (domain model 6.3).
/// </summary>
public sealed class InformationRelations
{
    private readonly List<InformationRelation> _relations = [];

    public IReadOnlyList<InformationRelation> All => _relations.AsReadOnly();

    public RelationAddOutcome Add(InformationRelation relation)
    {
        ArgumentNullException.ThrowIfNull(relation);
        if (_relations.Contains(relation))
        {
            return RelationAddOutcome.Duplicate;
        }

        var opposite = relation.Kind switch
        {
            RelationKind.Supports => RelationKind.Contradicts,
            RelationKind.Contradicts => RelationKind.Supports,
            _ => (RelationKind?)null,
        };
        if (opposite is not null && _relations.Contains(new InformationRelation(relation.Item, relation.Proposition, opposite.Value)))
        {
            return RelationAddOutcome.ConflictsWithExistingRelation;
        }

        _relations.Add(relation);
        return RelationAddOutcome.Added;
    }

    public IReadOnlyList<InformationRelation> ForItem(InformationItemId item) =>
        _relations.Where(r => r.Item.Equals(item)).ToArray();

    public IReadOnlyList<InformationRelation> ForProposition(PropositionId proposition) =>
        _relations.Where(r => r.Proposition.Equals(proposition)).ToArray();
}
