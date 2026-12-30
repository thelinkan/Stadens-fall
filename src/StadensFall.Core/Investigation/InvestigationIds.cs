using StadensFall.Core.Identity;

namespace StadensFall.Core.Investigation;

/// <summary>Identifier of an <see cref="AcquiredRecord"/>. Records made in play have generated identities.</summary>
public sealed record RecordId
{
    public RecordId(EntityIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        Identity = identity;
    }

    public EntityIdentity Identity { get; }

    public override string ToString() => Identity.Text;
}

/// <summary>
/// Stable identifier of a named, authored <see cref="CaptureArea"/> of a source (R24.3). It is unique within its source. Areas are logical (a
/// paragraph, a page, a labelled part), never coordinates or camera settings.
/// </summary>
public sealed record CaptureAreaId
{
    public CaptureAreaId(AuthoredId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        Id = id;
    }

    public AuthoredId Id { get; }

    public override string ToString() => Id.ToString();
}

/// <summary>Identifier of a <see cref="PlayerNote"/>.</summary>
public sealed record NoteId
{
    public NoteId(EntityIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        Identity = identity;
    }

    public EntityIdentity Identity { get; }

    public override string ToString() => Identity.Text;
}
