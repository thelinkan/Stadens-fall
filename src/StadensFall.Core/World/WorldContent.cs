using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.World;

/// <summary>Diagnostic codes of the world layer (contracts 14.8 and 9.2). Existing codes of other layers are reused where they fit.</summary>
public static class WorldDiagnosticCodes
{
    /// <summary>Error. A person whose authored presence is Deceased has no life record that establishes a death or a deceased status (an exact death date is not required).</summary>
    public const string PresenceInconsistentWithLife = "SFC-WORLD-001";

    /// <summary>Error. A life record whose statements contradict each other.</summary>
    public const string InconsistentLifeRecord = "SFC-WORLD-002";

    /// <summary>Error. Two relationships with the same kind, party and place whose effective validity (after terminations) overlaps.</summary>
    public const string OverlappingRelationship = "SFC-WORLD-003";

    // SFC-WORLD-004 is not assigned.

    /// <summary>Error. An interior binding whose validity is not within the validity of its building.</summary>
    public const string InteriorOutsideBuildingValidity = "SFC-WORLD-005";

    /// <summary>Error. An entity definition without a validity (reached at the content-loading boundary only).</summary>
    public const string MissingValidity = "SFC-WORLD-006";

    /// <summary>Warning. A residency record extends past the definite death of its resident. The record is kept as authored.</summary>
    public const string ResidencyAfterDeath = "SFC-WORLD-007";

    /// <summary>Error. A termination whose effective end is not after the start of its relationship.</summary>
    public const string InvalidRelationshipEnd = "SFC-WORLD-008";

    /// <summary>Error. A termination that does not end its relationship before a stated end.</summary>
    public const string TerminationDoesNotShorten = "SFC-WORLD-009";

    /// <summary>Error. More than one termination of one relationship.</summary>
    public const string MultipleTerminations = "SFC-WORLD-010";

    /// <summary>Error. Two relationships with the same stable identifier.</summary>
    public const string DuplicateRelationshipId = "SFC-WORLD-011";

    /// <summary>Error. A locked package depends on a package that is not in the Content_Lock.</summary>
    public const string LockNotClosed = "SFC-WORLD-012";

    /// <summary>Error. The Content_Lock lists one package more than once.</summary>
    public const string LockListsPackageTwice = "SFC-WORLD-013";

    /// <summary>Error. More than one life record for one person.</summary>
    public const string DuplicateLifeRecord = "SFC-WORLD-014";

    // Reused codes (contracts 9.2).
    public const string MissingReference = "SFC-REF-001";
    public const string WrongKindReference = "SFC-REF-002";
    public const string AmbiguousReference = "SFC-REF-003";
    public const string DuplicateIdentity = "SFC-REF-004";
    public const string DigestConflict = "SFC-DEP-007";
    public const string LockedRevisionUnavailable = "SFC-DEP-008";
}

/// <summary>The severity of a world diagnostic. An error prevents the world view, a warning does not.</summary>
public enum WorldSeverity
{
    Error,
    Warning,
}
/// <summary>Why a reference in a dated record could not be resolved (all <c>SFC-REF-001</c>, contracts 3.3 and 14.7).</summary>
public enum ReferenceScope
{
    /// <summary>Not applicable (the diagnostic is not a missing reference).</summary>
    None,

    /// <summary>No installed package defines the identifier.</summary>
    Undefined,

    /// <summary>Defined in a locked package that is not in the dependency closure of the referencing package.</summary>
    OutsideClosure,

    /// <summary>Defined only in an installed package that is not in the Content_Lock.</summary>
    OutsideLock,
}

/// <summary>One finding of the world layer. Never player-facing.</summary>
[NotForPlayerProjection]
public sealed record WorldDiagnostic(string Code, string Subject, string Message, ReferenceScope Scope = ReferenceScope.None, WorldSeverity Severity = WorldSeverity.Error);

/// <summary>
/// The identity and validity of one entity as defined by one package. This is the content-loading boundary: <see cref="Validity"/> can be absent here
/// so that the absence is reported as <c>SFC-WORLD-006</c>, while the validity inside the world view is always present (contracts 14.2). The
/// optional <see cref="Presence"/> is the authored descriptive snapshot of a person. It is read only to check consistency with the life record
/// (<c>SFC-WORLD-001</c>) and never decides a life status.
/// </summary>
[NotForPlayerProjection]
public sealed record EntityDefinition(EntityId Id, EntityValidity? Validity, HistoricalPresence? Presence = null);

/// <summary>The life record of one person, contributed by one package.</summary>
[NotForPlayerProjection]
public sealed record PersonLifeRecord(EntityId Person, PersonLife Life);

/// <summary>
/// A later-added interior (premises only until task 9.2) bound to an existing building identity (contracts 14.7). The binding has its own
/// validity, which must lie within the validity of the building. It never replaces or edits the building.
/// </summary>
[NotForPlayerProjection]
public sealed record InteriorBinding(EntityId Building, EntityId Premises, EntityValidity Validity, ValueSource Source);

/// <summary>
/// One declared dependency of an installed package, with the optional flag and the revision range of the manifest (contracts 2.2 and 4.3). The world view
/// needs the whole declaration, because only an <b>applied</b> dependency establishes merge precedence (contracts 4.3, task 2.18).
/// </summary>
[NotForPlayerProjection]
public sealed record PackageDependencyRef(AuthoredId Package, int MinRevision, int? MaxRevision, bool Optional)
{
    /// <summary>A required dependency on any revision (minimum revision 1, no maximum).</summary>
    public static PackageDependencyRef Required(AuthoredId package) => new(package, 1, null, false);
}

/// <summary>An installed package as the world view sees it. <see cref="ReleasedAt"/> is the content release date and is never consulted.</summary>
[NotForPlayerProjection]
public sealed record InstalledPackage(
    AuthoredId Id,
    int Revision,
    string Digest,
    IReadOnlyList<PackageDependencyRef> Dependencies,
    WorldInstant ReleasedAt)
{
    /// <summary>
    /// The oldest revision of this package that this revision declares itself compatible with (contracts 4.3). A dependency range is satisfied by a
    /// revision only when this value is not above the range's minimum revision. Default: the revision itself (nothing older is accepted).
    /// </summary>
    public int BackwardCompatibleSince { get; init; } = Revision;

    public IReadOnlyList<EntityDefinition> Entities { get; init; } = [];

    public IReadOnlyList<PersonLifeRecord> Lives { get; init; } = [];

    public IReadOnlyList<DatedRelationship> Relationships { get; init; } = [];

    public IReadOnlyList<RelationshipTermination> Terminations { get; init; } = [];

    public IReadOnlyList<InteriorBinding> Interiors { get; init; } = [];
}

/// <summary>One exact package revision of a Content_Lock (contracts 4.6). Task 2.18 maps its lock record to this.</summary>
[NotForPlayerProjection]
public sealed record LockedPackage(AuthoredId Id, int Revision, string Digest);

/// <summary>
/// One dependency edge that was applied when a Content_Lock was created (Owner decision 2 of task 2.18, contracts 4.6): the package that depends, the package it depends
/// on, the revision of that target in the lock and whether the declared dependency is optional. The record is what makes an optional dependency reproducible under the
/// lock: only a recorded edge is applied, and installing a package later never adds one.
/// </summary>
[NotForPlayerProjection]
public sealed record AppliedDependency(AuthoredId Package, AuthoredId Target, int TargetRevision, bool Optional);

/// <summary>
/// A typed merge rule for two definitions of one identity, supplied by the caller (the loader's merge of contracts 3.2 is the origin). The
/// earlier definition comes from a package that the later one depends on.
/// </summary>
public interface IEntityMergeRule
{
    bool TryMerge(EntityDefinition earlier, EntityDefinition later, out EntityDefinition merged);
}
