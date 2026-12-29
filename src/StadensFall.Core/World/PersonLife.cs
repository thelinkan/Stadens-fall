using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.World;

/// <summary>The birth of a person: not known, or a closed possible-time range (exact when both bounds are equal).</summary>
[NotForPlayerProjection]
public sealed record BirthRecord
{
    private BirthRecord(TimeKnown? range) => Range = range;

    /// <summary>The possible birth instants, or <c>null</c> when the birth date is unknown. Unknown is not "not born".</summary>
    public TimeKnown? Range { get; }

    public bool IsUnknown => Range is null;

    public static BirthRecord Unknown { get; } = new((TimeKnown?)null);

    public static BirthRecord Between(TimeKnown range) =>
        range.IsValid() ? new(range) : throw new ArgumentException("The birth range is not valid.", nameof(range));

    public static BirthRecord At(WorldInstant instant) => new(TimeKnown.Exact(instant));
}

/// <summary>What the authored record says about the death of a person (contracts 14.3).</summary>
public enum DeathForm
{
    /// <summary>No death occurs within the applicable modelled timeline (the locked content). It does not say that the person is immortal.</summary>
    NoDeathInTimeline,

    /// <summary>The death occurs at an instant inside a closed range (exact when the bounds are equal).</summary>
    At,

    /// <summary>The person is known to have died, the date is not known.</summary>
    DateUnknown,

    /// <summary>It is not known whether a death occurs. Distinct from an unknown date.</summary>
    StatusUnknown,
}

/// <summary>The death of a person as authored. See <see cref="DeathForm"/> for the four distinct meanings.</summary>
[NotForPlayerProjection]
public sealed record DeathRecord
{
    private DeathRecord(DeathForm form, TimeKnown? range)
    {
        Form = form;
        Range = range;
    }

    public DeathForm Form { get; }

    /// <summary>The possible death instants when <see cref="Form"/> is <see cref="DeathForm.At"/>.</summary>
    public TimeKnown? Range { get; }

    public static DeathRecord NoDeathInTimeline { get; } = new(DeathForm.NoDeathInTimeline, null);

    public static DeathRecord DateUnknown { get; } = new(DeathForm.DateUnknown, null);

    public static DeathRecord StatusUnknown { get; } = new(DeathForm.StatusUnknown, null);

    public static DeathRecord Between(TimeKnown range) =>
        range.IsValid() ? new(DeathForm.At, range) : throw new ArgumentException("The death range is not valid.", nameof(range));

    public static DeathRecord At(WorldInstant instant) => new(DeathForm.At, TimeKnown.Exact(instant));
}

/// <summary>Evidence about life status that does not depend on the death date being known (contracts 14.3).</summary>
[NotForPlayerProjection]
public abstract record LifeAssertion
{
    private protected LifeAssertion()
    {
    }

    /// <summary>The person is known to be alive at every instant of the closed range (an instant when both bounds are equal). Implies born and not yet dead.</summary>
    public static LifeAssertion KnownAlive(TimeKnown during) =>
        during.IsValid() ? new KnownAliveAssertion(during) : throw new ArgumentException("The range is not valid.", nameof(during));

    /// <summary>The person is known to be dead at <paramref name="instant"/> and later. The death is at or before it.</summary>
    public static LifeAssertion KnownDeceasedBy(WorldInstant instant) => new KnownDeceasedAssertion(instant);
}

public sealed record KnownAliveAssertion(TimeKnown During) : LifeAssertion;

public sealed record KnownDeceasedAssertion(WorldInstant By) : LifeAssertion;

/// <summary>The status of a person at a world date.</summary>
public enum LifeStatus
{
    Alive,

    /// <summary>Dead at the date. At the exact instant of death the person is already dead (half-open, contracts 7.6).</summary>
    Dead,
    NotYetBorn,
    Undetermined,
}

/// <summary>A life status with the reason when it is not <see cref="LifeStatus.Alive"/> (reason for Undetermined, Dead and NotYetBorn).</summary>
[NotForPlayerProjection]
public sealed record LifeEvaluation(LifeStatus Status, AvailabilityReason Reason);

/// <summary>The life record of one person: birth, death and dated assertions. Absent assertions are the normal case.</summary>
[NotForPlayerProjection]
public sealed record PersonLife
{
    public PersonLife(BirthRecord birth, DeathRecord death, IReadOnlyList<LifeAssertion>? assertions = null)
    {
        ArgumentNullException.ThrowIfNull(birth);
        ArgumentNullException.ThrowIfNull(death);
        Birth = birth;
        Death = death;
        Assertions = assertions ?? [];
    }

    public BirthRecord Birth { get; }

    public DeathRecord Death { get; }

    public IReadOnlyList<LifeAssertion> Assertions { get; }

    // Everything the evidence implies, as inclusive bounds on the birth and death instants (null = unbounded).
    private sealed record Derived(long? BirthEarliest, long? BirthLatest, long? AliveThrough, bool Occurs, bool MayOccur, long? DeathEarliest, long? DeathLatest);

    private Derived Derive()
    {
        long? aliveFrom = null;
        long? aliveThrough = null;
        long? deceasedBy = null;
        foreach (var assertion in Assertions)
        {
            switch (assertion)
            {
                case KnownAliveAssertion alive:
                    aliveFrom = aliveFrom is { } f ? Math.Min(f, alive.During.Earliest.Milliseconds) : alive.During.Earliest.Milliseconds;
                    aliveThrough = aliveThrough is { } t ? Math.Max(t, alive.During.Latest.Milliseconds) : alive.During.Latest.Milliseconds;
                    break;
                case KnownDeceasedAssertion dead:
                    deceasedBy = deceasedBy is { } b ? Math.Min(b, dead.By.Milliseconds) : dead.By.Milliseconds;
                    break;
            }
        }

        long? birthEarliest = Birth.Range?.Earliest.Milliseconds;
        long? birthLatest = Birth.Range?.Latest.Milliseconds;
        if (aliveFrom is { } a)
        {
            birthLatest = birthLatest is { } bl ? Math.Min(bl, a) : a;
        }

        bool occurs, mayOccur;
        long? deathEarliest = null, deathLatest = deceasedBy;
        switch (Death.Form)
        {
            case DeathForm.NoDeathInTimeline:
                occurs = false;
                mayOccur = false;
                break;
            case DeathForm.At:
                occurs = true;
                mayOccur = true;
                deathEarliest = Death.Range!.Value.Earliest.Milliseconds;
                deathLatest = deathLatest is { } dl ? Math.Min(dl, Death.Range.Value.Latest.Milliseconds) : Death.Range.Value.Latest.Milliseconds;
                break;
            case DeathForm.DateUnknown:
                occurs = true;
                mayOccur = true;
                break;
            default:
                occurs = deceasedBy is not null;
                mayOccur = true;
                break;
        }

        return new Derived(birthEarliest, birthLatest, aliveThrough, occurs, mayOccur, deathEarliest, deathLatest);
    }

    /// <summary>
    /// True when the record establishes that the person has died: a death with a known range, a death with an unknown date, or a dated
    /// known-deceased assertion. An exact death date is not required (contracts 14.3, <c>SFC-WORLD-001</c>).
    /// </summary>
    public bool EstablishesDeath =>
        Death.Form is DeathForm.At or DeathForm.DateUnknown || Assertions.OfType<KnownDeceasedAssertion>().Any();

    /// <summary>The instant at or after which the person is certainly dead (the latest possible death), or <c>null</c> when no such instant is known.</summary>
    public long? CertainlyDeadFrom => Derive() is { Occurs: true, DeathLatest: { } latest } ? latest : null;

    /// <summary>
    /// The contradictions of this record, empty when it is consistent (reported as <c>SFC-WORLD-002</c>). A record is inconsistent when no
    /// pair of birth and death instants satisfies all of its statements together with birth not after death.
    /// </summary>
    public IReadOnlyList<string> Inconsistencies()
    {
        var problems = new List<string>();
        var d = Derive();
        if (d.BirthEarliest is { } be && d.BirthLatest is { } bl && be > bl)
        {
            problems.Add("The person is known alive before the earliest possible birth.");
        }

        if (Death.Form == DeathForm.NoDeathInTimeline && Assertions.OfType<KnownDeceasedAssertion>().Any())
        {
            problems.Add("The person is known to be deceased although no death occurs in the timeline.");
        }

        if (d.Occurs)
        {
            if (d.DeathEarliest is { } de && d.DeathLatest is { } dl && de > dl)
            {
                problems.Add("The known-deceased instant is before the earliest possible death.");
            }

            if (d.AliveThrough is { } at && d.DeathLatest is { } dl2 && at >= dl2)
            {
                problems.Add("The person is known alive at or after the latest possible death.");
            }

            if (d.BirthEarliest is { } be2 && d.DeathLatest is { } dl3 && be2 > dl3)
            {
                problems.Add("The person is born after the latest possible death.");
            }
        }

        return problems;
    }

    /// <summary>
    /// The status at world date <paramref name="when"/> (contracts 14.3, evaluation table). Valid for a consistent record only.
    /// Absent evidence never decides: a range that straddles the date, an unknown date or an unknown status is <see cref="LifeStatus.Undetermined"/>.
    /// </summary>
    public LifeEvaluation StatusAt(WorldInstant when)
    {
        var t = when.Milliseconds;
        var d = Derive();
        var noDeath = Death.Form == DeathForm.NoDeathInTimeline;

        // 1. Dead: a death certainly at or before the date (the instant of death itself counts as dead).
        if (d.Occurs && d.DeathLatest is { } dl && dl <= t)
        {
            return new(LifeStatus.Dead, AvailabilityReason.Deceased);
        }

        // 2. Not yet born: the earliest possible birth is after the date.
        if (d.BirthEarliest is { } be && t < be)
        {
            return new(LifeStatus.NotYetBorn, AvailabilityReason.NotYetBorn);
        }

        var bornCertain = d.BirthLatest is { } bl && bl <= t;
        var deathCertainlyLater = noDeath
            || (d.AliveThrough is { } at && at >= t)
            || (d.DeathEarliest is { } de && de > t);

        if (deathCertainlyLater)
        {
            if (bornCertain || (Birth.IsUnknown && noDeath))
            {
                return new(LifeStatus.Alive, AvailabilityReason.None);
            }

            return new(LifeStatus.Undetermined, Birth.IsUnknown ? AvailabilityReason.BirthDateUnknown : AvailabilityReason.BirthRangeStraddlesDate);
        }

        if (!Birth.IsUnknown && !bornCertain)
        {
            return new(LifeStatus.Undetermined, AvailabilityReason.BirthRangeStraddlesDate);
        }

        var reason = Death.Form switch
        {
            DeathForm.At => AvailabilityReason.DeathRangeStraddlesDate,
            DeathForm.DateUnknown => AvailabilityReason.DeathDateUnknown,
            _ => d.Occurs ? AvailabilityReason.DeathDateUnknown : AvailabilityReason.LifeStatusUnknown,
        };
        return new(LifeStatus.Undetermined, reason);
    }
}
