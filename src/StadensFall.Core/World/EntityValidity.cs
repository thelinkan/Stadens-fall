using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.World;

// World availability contract (docs/content-contracts.md section 14, task 2.13, Property 6). Pure domain types, no I/O, no clock,
// no NodaTime. Availability is a function of the world date and the Content_Lock only.

/// <summary>How an entity's validity is stated by its authored definition. There is no implicit default (contracts 14.2).</summary>
public enum ValidityForm
{
    /// <summary>Explicitly authored as valid at every world date (for example a permanent landmark). Never assumed.</summary>
    Always,

    /// <summary>Valid in a half-open interval <c>[From, ToExclusive)</c> (contracts 7.6).</summary>
    Interval,

    /// <summary>The validity is explicitly not known. The entity is never available, only undetermined.</summary>
    Unknown,
}

/// <summary>The validity of one entity as authored: <see cref="ValidityForm.Always"/>, an interval, or explicitly unknown.</summary>
[NotForPlayerProjection]
public sealed record EntityValidity
{
    private EntityValidity(ValidityForm form, TimeInterval? interval)
    {
        Form = form;
        Interval = interval;
    }

    public ValidityForm Form { get; }

    /// <summary>The interval when <see cref="Form"/> is <see cref="ValidityForm.Interval"/>, otherwise <c>null</c>.</summary>
    public TimeInterval? Interval { get; }

    /// <summary>Valid at every world date. Must be written explicitly by the author (Owner decision 2026-12-29, Q5).</summary>
    public static EntityValidity Always { get; } = new(ValidityForm.Always, null);

    /// <summary>The validity is explicitly unknown.</summary>
    public static EntityValidity Unknown { get; } = new(ValidityForm.Unknown, null);

    /// <summary>Valid in <paramref name="interval"/>.</summary>
    public static EntityValidity During(TimeInterval interval)
    {
        ArgumentNullException.ThrowIfNull(interval);
        return new(ValidityForm.Interval, interval);
    }

    /// <summary>The state of this validity at world date <paramref name="when"/>.</summary>
    public ValidityStatus At(WorldInstant when) => Form switch
    {
        ValidityForm.Always => ValidityStatus.Valid,
        ValidityForm.Unknown => ValidityStatus.Unknown,
        _ => Interval!.Contains(when)
            ? ValidityStatus.Valid
            : Interval.From is { } from && when < from ? ValidityStatus.NotYetValid : ValidityStatus.NoLongerValid,
    };
}

/// <summary>The outcome of evaluating an <see cref="EntityValidity"/> at a date.</summary>
public enum ValidityStatus
{
    Valid,
    NotYetValid,
    NoLongerValid,
    Unknown,
}

/// <summary>The three answers of the world view for one entity at one world date (contracts 14.5).</summary>
public enum AvailabilityState
{
    /// <summary>Definitely valid at the date and in the lock. Only these entities are in the available set.</summary>
    Available,

    /// <summary>Definitely not valid at the date: not yet valid, no longer valid, deceased, not yet born, or outside the lock.</summary>
    Unavailable,

    /// <summary>The definition does not decide it: unknown validity or undetermined life status.</summary>
    Undetermined,
}

/// <summary>Why an entity is not available at a date. <see cref="None"/> only for <see cref="AvailabilityState.Available"/>.</summary>
public enum AvailabilityReason
{
    None,

    // Unavailable
    NotYetValid,
    NoLongerValid,
    OutsideLock,
    Deceased,
    NotYetBorn,

    // Undetermined
    ValidityUnknown,
    NoLifeRecord,
    BirthRangeStraddlesDate,
    DeathRangeStraddlesDate,
    DeathDateUnknown,
    LifeStatusUnknown,
    BirthDateUnknown,
}

/// <summary>The availability of one entity at one world date, with its reason. Internal evaluation: a player projection must not show it.</summary>
[NotForPlayerProjection]
public sealed record EntityAvailability(EntityId Entity, AvailabilityState State, AvailabilityReason Reason);
