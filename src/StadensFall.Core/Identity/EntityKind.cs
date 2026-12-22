namespace StadensFall.Core.Identity;

/// <summary>
/// Closed set of entity kinds at M01 (content contracts section 3.5). Later schema tasks extend it.
/// The kind is bound by the defining document and is never part of an identifier string.
/// </summary>
public enum EntityKind
{
    Person,
    Location,
    Building,

    /// <summary>Content name <c>premises</c>. Named <c>Premises</c> (not <c>Premise</c>) to avoid confusion with a logical premise or proposition.</summary>
    Premises,
    Object,
    Vehicle,
    Garment,
    Record,
    Household,
    Business,
    Mystery,
    Package,
    Asset,
}

/// <summary>The single explicit mapping between <see cref="EntityKind"/> members and snake_case content names.</summary>
public static class EntityKindNames
{
    /// <summary>All kinds in declaration order.</summary>
    public static IReadOnlyList<EntityKind> All { get; } =
    [
        EntityKind.Person, EntityKind.Location, EntityKind.Building, EntityKind.Premises, EntityKind.Object,
        EntityKind.Vehicle, EntityKind.Garment, EntityKind.Record, EntityKind.Household, EntityKind.Business,
        EntityKind.Mystery, EntityKind.Package, EntityKind.Asset,
    ];

    /// <summary>Returns the content name of a kind. Throws for a value outside the enumeration.</summary>
    public static string ToContentName(EntityKind kind) => kind switch
    {
        EntityKind.Person => "person",
        EntityKind.Location => "location",
        EntityKind.Building => "building",
        EntityKind.Premises => "premises",
        EntityKind.Object => "object",
        EntityKind.Vehicle => "vehicle",
        EntityKind.Garment => "garment",
        EntityKind.Record => "record",
        EntityKind.Household => "household",
        EntityKind.Business => "business",
        EntityKind.Mystery => "mystery",
        EntityKind.Package => "package",
        EntityKind.Asset => "asset",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown entity kind."),
    };

    /// <summary>Parses a content name (ordinal, case-sensitive). Returns false for an unknown kind.</summary>
    public static bool TryParse(string? contentName, out EntityKind kind)
    {
        switch (contentName)
        {
            case "person": kind = EntityKind.Person; return true;
            case "location": kind = EntityKind.Location; return true;
            case "building": kind = EntityKind.Building; return true;
            case "premises": kind = EntityKind.Premises; return true;
            case "object": kind = EntityKind.Object; return true;
            case "vehicle": kind = EntityKind.Vehicle; return true;
            case "garment": kind = EntityKind.Garment; return true;
            case "record": kind = EntityKind.Record; return true;
            case "household": kind = EntityKind.Household; return true;
            case "business": kind = EntityKind.Business; return true;
            case "mystery": kind = EntityKind.Mystery; return true;
            case "package": kind = EntityKind.Package; return true;
            case "asset": kind = EntityKind.Asset; return true;
            default: kind = default; return false;
        }
    }
}
