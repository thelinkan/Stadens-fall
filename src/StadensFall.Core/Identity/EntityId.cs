namespace StadensFall.Core.Identity;

/// <summary>
/// The identity of an entity: exactly one of an authored or a generated identifier.
/// An authored and a generated identity never compare equal.
/// </summary>
public sealed record EntityIdentity
{
    private EntityIdentity(AuthoredId? authored, GeneratedId? generated)
    {
        Authored = authored;
        Generated = generated;
    }

    public AuthoredId? Authored { get; }

    public GeneratedId? Generated { get; }

    public bool IsGenerated => Generated is not null;

    /// <summary>The identifier string (authored form or <c>gen:...</c>).</summary>
    public string Text => Authored?.Value ?? Generated!.ToString();

    public static EntityIdentity From(AuthoredId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return new(id, null);
    }

    public static EntityIdentity From(GeneratedId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return new(null, id);
    }

    public override string ToString() => Text;
}

/// <summary>
/// Stable identity of one persistent entity instance: kind plus identity (design section 1).
/// It cannot be built from an arbitrary string, only from a validated <see cref="AuthoredId"/> or <see cref="GeneratedId"/> (R10.6).
/// Two buildings from one template have distinct <see cref="EntityId"/> values (R10.2).
/// </summary>
public sealed record EntityId
{
    public EntityId(EntityKind kind, EntityIdentity identity)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown entity kind.");
        }

        ArgumentNullException.ThrowIfNull(identity);
        Kind = kind;
        Identity = identity;
    }

    public EntityKind Kind { get; }

    public EntityIdentity Identity { get; }

    public static EntityId Authored(EntityKind kind, AuthoredId id) => new(kind, EntityIdentity.From(id));

    public static EntityId Generated(EntityKind kind, GeneratedId id) => new(kind, EntityIdentity.From(id));

    public override string ToString() => $"{EntityKindNames.ToContentName(Kind)} {Identity.Text}";
}

/// <summary>
/// A template (definition shared by many instances), for example a building type. It is authored and is not an
/// <see cref="EntityId"/>, so a template can never be used where an instance identity is required (R10.2).
/// </summary>
public sealed record TemplateId(EntityKind AppliesTo, AuthoredId Id);

/// <summary>An individual instance, with the optional template it was made from.</summary>
public sealed record EntityInstance
{
    public EntityInstance(EntityId id, TemplateId? template = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (template is not null && template.AppliesTo != id.Kind)
        {
            throw new ArgumentException("Template kind does not match the instance kind.", nameof(template));
        }

        Id = id;
        Template = template;
    }

    public EntityId Id { get; }

    public TemplateId? Template { get; }
}

/// <summary>
/// A presentation representation (asset identifier). It is a different type from <see cref="EntityId"/>,
/// so an asset or model identifier can never identify an individual vehicle or coat (R10.2, design section 1).
/// </summary>
public sealed record RepresentationRef(AuthoredId AssetId);
