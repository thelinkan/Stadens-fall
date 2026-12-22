namespace StadensFall.Core.Identity;

/// <summary>Compile-time marker that binds a <see cref="Reference{T}"/> to one <see cref="EntityKind"/>.</summary>
public interface IEntityKind
{
    static abstract EntityKind Kind { get; }
}

public readonly struct PersonKind : IEntityKind { public static EntityKind Kind => EntityKind.Person; }

public readonly struct LocationKind : IEntityKind { public static EntityKind Kind => EntityKind.Location; }

public readonly struct BuildingKind : IEntityKind { public static EntityKind Kind => EntityKind.Building; }

public readonly struct PremisesKind : IEntityKind { public static EntityKind Kind => EntityKind.Premises; }

public readonly struct ObjectKind : IEntityKind { public static EntityKind Kind => EntityKind.Object; }

public readonly struct VehicleKind : IEntityKind { public static EntityKind Kind => EntityKind.Vehicle; }

public readonly struct GarmentKind : IEntityKind { public static EntityKind Kind => EntityKind.Garment; }

public readonly struct RecordKind : IEntityKind { public static EntityKind Kind => EntityKind.Record; }

public readonly struct HouseholdKind : IEntityKind { public static EntityKind Kind => EntityKind.Household; }

public readonly struct BusinessKind : IEntityKind { public static EntityKind Kind => EntityKind.Business; }

public readonly struct MysteryKind : IEntityKind { public static EntityKind Kind => EntityKind.Mystery; }

public readonly struct PackageKind : IEntityKind { public static EntityKind Kind => EntityKind.Package; }

public readonly struct AssetKind : IEntityKind { public static EntityKind Kind => EntityKind.Asset; }

/// <summary>
/// Resolution scope: the resolved content set (or a world view) against which references resolve.
/// Implementations are supplied by the caller. There is no global state and no static registry.
/// </summary>
public interface IEntityResolver
{
    /// <summary>
    /// Returns the kind of every definition in this scope that carries the identity, one entry per definition.
    /// An empty list means the identity is not defined. More than one entry means it is ambiguous.
    /// </summary>
    IReadOnlyList<EntityKind> FindDefinitions(EntityIdentity identity);
}

/// <summary>Whether an omitted reference is an error (required) or only informational (optional), R18.3.</summary>
public enum ReferenceRequirement
{
    Required,
    Optional,
}

public enum ResolutionOutcome
{
    Found,
    Missing,
    WrongKind,
    Ambiguous,

    /// <summary>The reference is absent from the data (no value was given).</summary>
    Omitted,
}

/// <summary>Result of resolving a reference. Failures are values, not exceptions (R18.1 to R18.3).</summary>
public sealed record ResolutionResult
{
    private ResolutionResult(ResolutionOutcome outcome, EntityKind? expected, EntityId? target, IReadOnlyList<EntityKind> actualKinds)
    {
        Outcome = outcome;
        ExpectedKind = expected;
        Target = target;
        ActualKinds = actualKinds;
    }

    public ResolutionOutcome Outcome { get; }

    public EntityKind? ExpectedKind { get; }

    /// <summary>The referenced identity (null only for <see cref="ResolutionOutcome.Omitted"/>).</summary>
    public EntityId? Target { get; }

    /// <summary>Kinds of the definitions found: empty when missing or omitted, one when found or wrong kind, several when ambiguous.</summary>
    public IReadOnlyList<EntityKind> ActualKinds { get; }

    public bool IsFound => Outcome == ResolutionOutcome.Found;

    /// <summary>True when the outcome is an error for the given requirement. An omitted optional reference is not an error.</summary>
    public bool IsError(ReferenceRequirement requirement) => Outcome switch
    {
        ResolutionOutcome.Found => false,
        ResolutionOutcome.Omitted => requirement == ReferenceRequirement.Required,
        _ => true,
    };

    internal static ResolutionResult Create(ResolutionOutcome outcome, EntityKind? expected, EntityId? target, IReadOnlyList<EntityKind> actual) =>
        new(outcome, expected, target, actual);
}

/// <summary>
/// A typed reference to an entity of kind <typeparamref name="T"/> (design section 1, contracts section 3.2).
/// The target kind must equal <c>T.Kind</c>. Resolution takes an explicit <see cref="IEntityResolver"/>.
/// </summary>
public sealed record Reference<T>
    where T : IEntityKind
{
    public Reference(EntityId target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.Kind != T.Kind)
        {
            throw new ArgumentException($"Reference to {EntityKindNames.ToContentName(T.Kind)} cannot target a {EntityKindNames.ToContentName(target.Kind)}.", nameof(target));
        }

        Target = target;
    }

    public EntityId Target { get; }

    public EntityKind Kind => T.Kind;

    /// <summary>Parses the plain-string authored form of a reference (contracts section 3.2). Uses the authored grammar.</summary>
    public static IdentifierParse<Reference<T>> ParseAuthored(string? text)
    {
        var id = AuthoredId.Parse(text);
        return id.IsSuccess
            ? IdentifierParse<Reference<T>>.Ok(new Reference<T>(EntityId.Authored(T.Kind, id.Value)))
            : IdentifierParse<Reference<T>>.Fail(id.Failure);
    }

    public ResolutionResult Resolve(IEntityResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        var kinds = resolver.FindDefinitions(Target.Identity);
        var outcome = kinds.Count switch
        {
            0 => ResolutionOutcome.Missing,
            1 => kinds[0] == T.Kind ? ResolutionOutcome.Found : ResolutionOutcome.WrongKind,
            _ => ResolutionOutcome.Ambiguous,
        };
        return ResolutionResult.Create(outcome, T.Kind, Target, kinds.ToArray());
    }
}

public static class ReferenceResolution
{
    /// <summary>Resolves a possibly absent reference. A null reference gives <see cref="ResolutionOutcome.Omitted"/>.</summary>
    public static ResolutionResult Resolve<T>(Reference<T>? reference, IEntityResolver resolver)
        where T : IEntityKind =>
        reference is null
            ? ResolutionResult.Create(ResolutionOutcome.Omitted, T.Kind, null, [])
            : reference.Resolve(resolver);
}
