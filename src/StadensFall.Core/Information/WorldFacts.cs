using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;

namespace StadensFall.Core.Information;

/// <summary>Where an objective event comes from (domain model 5, design section 2).</summary>
public enum EventProvenance
{
    Authored,
    Scheduled,
    GeneratedWithinConstraints,
    PlayerCaused,
}

/// <summary>A change of the objective truth of one proposition caused by a <see cref="WorldEvent"/>.</summary>
public sealed record FactChange
{
    public FactChange(PropositionId proposition, Known<bool> truth)
    {
        ArgumentNullException.ThrowIfNull(proposition);
        ArgumentNullException.ThrowIfNull(truth);
        Proposition = proposition;
        Truth = truth;
    }

    public PropositionId Proposition { get; }

    /// <summary>The objective truth afterwards. <c>Exact(false)</c> (false), <c>Unknown</c> and <c>Absent</c> are different.</summary>
    public Known<bool> Truth { get; }
}

/// <summary>
/// An objective event: something that actually happens or happened. It is a different type from a claim about an event
/// (a <see cref="Statement"/> with a claimed time), and a statement is never a <see cref="WorldEvent"/> (domain model 5).
/// </summary>
public sealed record WorldEvent
{
    public WorldEvent(EventId id, EventProvenance provenance, TimeKnown occurredAt, IEnumerable<FactChange> changes)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(changes);
        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance), provenance, "Unknown provenance.");
        }

        var list = changes.ToImmutableArray();
        if (list.Any(c => c is null))
        {
            throw new ArgumentException("A change must not be null.", nameof(changes));
        }

        if (list.Select(c => c.Proposition).Distinct().Count() != list.Length)
        {
            throw new ArgumentException("One event cannot change the same proposition twice.", nameof(changes));
        }

        Id = id;
        Provenance = provenance;
        OccurredAt = occurredAt;
        Changes = list;
    }

    public EventId Id { get; }

    public EventProvenance Provenance { get; }

    /// <summary>When the event actually happened (objective time, not a claimed time).</summary>
    public TimeKnown OccurredAt { get; }

    public ImmutableArray<FactChange> Changes { get; }
}

/// <summary>The stored state of one objective fact.</summary>
public sealed record FactRecord(Known<bool> Truth, EventId EstablishedBy, EventProvenance Provenance);

public enum WorldEventOutcome
{
    Applied,

    /// <summary>An event with this id was already applied. Nothing changed.</summary>
    DuplicateEvent,

    /// <summary>A generated event would overwrite a fact established by an authored event. Nothing changed (domain model 5).</summary>
    WouldOverwriteAuthoredFact,
}

public sealed record WorldEventResult(WorldEventOutcome Outcome, PropositionId? Offender = null)
{
    public bool IsApplied => Outcome == WorldEventOutcome.Applied;
}

/// <summary>
/// The objective truth layer (R9.1). It is changed only by <see cref="Apply"/> with a <see cref="WorldEvent"/>.
/// No member accepts a <see cref="Statement"/>, an observation, a knowledge entry or a belief, so what anyone says,
/// perceives or believes can never alter it (R9.2, R9.9). A proposition that was never set is <c>Unknown</c>, never false:
/// the absence of a stored fact is not evidence that the proposition is false (domain model 6.3).
/// </summary>
public sealed class WorldFacts
{
    private readonly Dictionary<PropositionId, FactRecord> _facts = [];
    private readonly List<WorldEvent> _applied = [];

    public IReadOnlyList<WorldEvent> AppliedEvents => _applied.AsReadOnly();

    /// <summary>The objective truth of a proposition, or <c>Unknown</c> when nothing was ever established.</summary>
    public Known<bool> Truth(PropositionId proposition)
    {
        ArgumentNullException.ThrowIfNull(proposition);
        return _facts.TryGetValue(proposition, out var record) ? record.Truth : Known.Unknown<bool>();
    }

    public FactRecord? Record(PropositionId proposition)
    {
        ArgumentNullException.ThrowIfNull(proposition);
        return _facts.GetValueOrDefault(proposition);
    }

    /// <summary>
    /// Applies an event atomically: either all its changes are applied or none. A duplicate event id and a generated event
    /// that would overwrite an authored fact are rejected as values.
    /// </summary>
    public WorldEventResult Apply(WorldEvent worldEvent)
    {
        ArgumentNullException.ThrowIfNull(worldEvent);
        if (_applied.Any(e => e.Id.Equals(worldEvent.Id)))
        {
            return new(WorldEventOutcome.DuplicateEvent);
        }

        if (worldEvent.Provenance == EventProvenance.GeneratedWithinConstraints)
        {
            foreach (var change in worldEvent.Changes)
            {
                if (_facts.TryGetValue(change.Proposition, out var existing) && existing.Provenance == EventProvenance.Authored)
                {
                    return new(WorldEventOutcome.WouldOverwriteAuthoredFact, change.Proposition);
                }
            }
        }

        foreach (var change in worldEvent.Changes)
        {
            _facts[change.Proposition] = new FactRecord(change.Truth, worldEvent.Id, worldEvent.Provenance);
        }

        _applied.Add(worldEvent);
        return new(WorldEventOutcome.Applied);
    }
}
