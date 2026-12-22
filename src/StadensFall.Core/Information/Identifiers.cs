using StadensFall.Core.Identity;

namespace StadensFall.Core.Information;

/// <summary>Stable identifier of a <see cref="Proposition"/>. Propositions are authored, so only an authored identifier is valid.</summary>
public sealed record PropositionId
{
    public PropositionId(AuthoredId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        Id = id;
    }

    public AuthoredId Id { get; }

    public override string ToString() => Id.Value;
}

/// <summary>Identifier of a <see cref="WorldEvent"/>. Authored or generated identities are both valid.</summary>
public sealed record EventId
{
    public EventId(EntityIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        Identity = identity;
    }

    public EntityIdentity Identity { get; }

    public override string ToString() => Identity.Text;
}

/// <summary>Identifier of a <see cref="Statement"/> (statements made in play have generated identities).</summary>
public sealed record StatementId
{
    public StatementId(EntityIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        Identity = identity;
    }

    public EntityIdentity Identity { get; }

    public override string ToString() => Identity.Text;
}

/// <summary>Identifier of an <see cref="Observation"/>.</summary>
public sealed record ObservationId
{
    public ObservationId(EntityIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        Identity = identity;
    }

    public EntityIdentity Identity { get; }

    public override string ToString() => Identity.Text;
}

/// <summary>Identifier of an authored <see cref="PniEntry"/>.</summary>
public sealed record PniEntryId
{
    public PniEntryId(AuthoredId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        Id = id;
    }

    public AuthoredId Id { get; }

    public override string ToString() => Id.Value;
}
