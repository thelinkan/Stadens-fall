namespace StadensFall.Core.Identity;

// R10.3: provenance, historical presence, narrative recurrence and case involvement are independent dimensions.
// Value sets follow world-model section 6.1. Semantic attributes are added by task 2.4. Dated presence history
// (when presence changes) is added with the time model; here presence is the current status only.

/// <summary>How the person came to exist in content (world-model 6.1). Reviewed generation becomes authored content once approved, and keeps its provenance.</summary>
public enum PersonProvenance
{
    Authored,
    ReviewedGenerated,
    RuntimeGenerated,
}

/// <summary>Presence and availability in the town (world-model 6.1).</summary>
public enum HistoricalPresence
{
    PermanentResident,
    TemporaryVisitor,
    TemporarilyAbsent,
    MovedAway,
    Deceased,
}

/// <summary>Narrative recurrence across mysteries (world-model 6.1).</summary>
public enum NarrativeRecurrence
{
    NewlyIntroduced,
    PreviouslyEstablished,
    RecurringAuthored,
}

/// <summary>Role of a person in one Case (R10.4). A person may have several roles in a Case, as separate <see cref="CaseInvolvement"/> records.</summary>
public enum InvolvementRole
{
    Witness,
    Suspect,
    Victim,
    Perpetrator,
    Colleague,
}

/// <summary>
/// The person model. Case involvement is deliberately not a member: it is the per-Case <see cref="CaseInvolvement"/> record.
/// This is a domain type and not a player-facing summary. Provenance must never reach a projection (R10.7, projection test at task 2.20).
/// </summary>
public sealed record PersonProfile
{
    public PersonProfile(EntityId id, PersonProvenance provenance, HistoricalPresence presence, NarrativeRecurrence recurrence)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (id.Kind != EntityKind.Person)
        {
            throw new ArgumentException("A person profile needs an identity of kind person.", nameof(id));
        }

        if (!Enum.IsDefined(provenance) || !Enum.IsDefined(presence) || !Enum.IsDefined(recurrence))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance), "Undefined person dimension value.");
        }

        Id = id;
        Provenance = provenance;
        Presence = presence;
        Recurrence = recurrence;
    }

    public EntityId Id { get; }

    public PersonProvenance Provenance { get; }

    public HistoricalPresence Presence { get; }

    public NarrativeRecurrence Recurrence { get; }
}

/// <summary>A person's involvement in one Case (true involvement, not the Player's suspicion). The person's identity is unaffected.</summary>
public sealed record CaseInvolvement
{
    public CaseInvolvement(EntityId caseId, EntityId personId, InvolvementRole role)
    {
        ArgumentNullException.ThrowIfNull(caseId);
        ArgumentNullException.ThrowIfNull(personId);
        if (caseId.Kind != EntityKind.Mystery)
        {
            throw new ArgumentException("A case is identified by an entity of kind mystery.", nameof(caseId));
        }

        if (personId.Kind != EntityKind.Person)
        {
            throw new ArgumentException("Involvement refers to an entity of kind person.", nameof(personId));
        }

        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role), role, "Undefined involvement role.");
        }

        CaseId = caseId;
        PersonId = personId;
        Role = role;
    }

    public EntityId CaseId { get; }

    public EntityId PersonId { get; }

    public InvolvementRole Role { get; }
}
