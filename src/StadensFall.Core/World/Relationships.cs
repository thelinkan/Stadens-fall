using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.World;

/// <summary>The independent dated relationships between a holder and an object (contracts 14.4). One never implies another.</summary>
public enum RelationshipKind
{
    Ownership,
    Tenancy,
    Residency,
}

/// <summary>
/// One dated relationship with a stable identifier (an authored identifier, contracts 3.1, not an entity kind). The record is immutable
/// and is never edited to end it: a later end is a separate <see cref="RelationshipTermination"/>.
/// </summary>
[NotForPlayerProjection]
public sealed record DatedRelationship(AuthoredId Id, RelationshipKind Kind, EntityId Holder, EntityId Target, TimeInterval Validity, ValueSource Source);

/// <summary>An effective end for an existing relationship. It never changes the earlier history: queries before the end are unchanged.</summary>
[NotForPlayerProjection]
public sealed record RelationshipTermination(AuthoredId Relationship, WorldInstant EffectiveEnd);

/// <summary>A relationship with the validity it has after its termination, if any. The original record is kept as it was.</summary>
[NotForPlayerProjection]
public sealed record EffectiveRelationship(DatedRelationship Original, TimeInterval Effective, RelationshipTermination? Termination)
{
    public bool IsValidAt(WorldInstant when) => Effective.Contains(when);
}
