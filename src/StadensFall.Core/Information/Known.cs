namespace StadensFall.Core.Information;

/// <summary>The four distinct states of a possibly missing value (R9.3, R23.2).</summary>
public enum KnownState
{
    /// <summary>A value is known.</summary>
    Known,

    /// <summary>Only an approximation is known.</summary>
    Approximate,

    /// <summary>A value may exist but is not known. It is not false and not absent.</summary>
    Unknown,

    /// <summary>Explicitly no value exists (intentional absence). It is not unknown and not false.</summary>
    Absent,
}

/// <summary>How an <see cref="Approximation{T}"/> is expressed.</summary>
public enum ApproximationForm
{
    /// <summary>A best estimate.</summary>
    Around,

    /// <summary>A range with a lower and an upper bound.</summary>
    Between,

    /// <summary>A verbal qualifier only (for example "evening"), for which no value is claimed.</summary>
    Described,
}

/// <summary>
/// The payload of an approximate value: an estimate, a range or a verbal qualifier. Time ranges use
/// <c>Known&lt;TimeKnown&gt;</c>-style values from task 2.4 and need no special form here.
/// </summary>
public sealed record Approximation<T>
{
    private Approximation(ApproximationForm form, T? estimate, T? lower, T? upper, string? qualifier)
    {
        Form = form;
        Estimate = estimate;
        Lower = lower;
        Upper = upper;
        Qualifier = qualifier;
    }

    public ApproximationForm Form { get; }

    /// <summary>The estimate for <see cref="ApproximationForm.Around"/>, otherwise default.</summary>
    public T? Estimate { get; }

    /// <summary>The lower bound for <see cref="ApproximationForm.Between"/>, otherwise default.</summary>
    public T? Lower { get; }

    /// <summary>The upper bound for <see cref="ApproximationForm.Between"/>, otherwise default.</summary>
    public T? Upper { get; }

    /// <summary>A developer-facing qualifier for <see cref="ApproximationForm.Described"/>, otherwise null.</summary>
    public string? Qualifier { get; }

    public static Approximation<T> Around(T estimate)
    {
        RequireValue(estimate, nameof(estimate));
        return new(ApproximationForm.Around, estimate, default, default, null);
    }

    public static Approximation<T> Between(T lower, T upper)
    {
        RequireValue(lower, nameof(lower));
        RequireValue(upper, nameof(upper));
        return new(ApproximationForm.Between, default, lower, upper, null);
    }

    public static Approximation<T> Described(string qualifier)
    {
        if (string.IsNullOrWhiteSpace(qualifier))
        {
            throw new ArgumentException("A qualifier must not be empty.", nameof(qualifier));
        }

        return new(ApproximationForm.Described, default, default, default, qualifier);
    }

    private static void RequireValue(T value, string name)
    {
        if (value is null)
        {
            throw new ArgumentNullException(name);
        }
    }
}

/// <summary>
/// A value that is known, approximate, unknown or absent (R9.3). The four cases are distinct types,
/// so none of them equals another, <c>false</c> or a default value. There is no implicit conversion to or from
/// <typeparamref name="T"/>, and no <c>null</c> state. Match with <c>is Known&lt;T&gt;.Exact</c> and so on,
/// or with <see cref="Match{TResult}"/>. Construct through the static <see cref="Known"/> class.
/// </summary>
public abstract record Known<T>
{
    private protected Known()
    {
    }

    public abstract KnownState State { get; }

    /// <summary>Returns the exact value, or false for approximate, unknown and absent.</summary>
    public bool TryGetValue([System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out T value)
    {
        if (this is Exact exact)
        {
            value = exact.Item;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>Total match over the four cases.</summary>
    public TResult Match<TResult>(
        Func<T, TResult> exact,
        Func<Approximation<T>, TResult> approximate,
        Func<TResult> unknown,
        Func<TResult> absent)
    {
        ArgumentNullException.ThrowIfNull(exact);
        ArgumentNullException.ThrowIfNull(approximate);
        ArgumentNullException.ThrowIfNull(unknown);
        ArgumentNullException.ThrowIfNull(absent);
        return this switch
        {
            Exact e => exact(e.Item),
            Approximate a => approximate(a.Approximation),
            Unknown => unknown(),
            Absent => absent(),
            _ => throw new InvalidOperationException("Unreachable: Known<T> has exactly four cases."),
        };
    }

    /// <summary>A known value.</summary>
    public sealed record Exact : Known<T>
    {
        public Exact(T item)
        {
            if (item is null)
            {
                throw new ArgumentNullException(nameof(item), "A known value cannot be null.");
            }

            Item = item;
        }

        public T Item { get; }

        public override KnownState State => KnownState.Known;
    }

    /// <summary>Only an approximation is known.</summary>
    public sealed record Approximate : Known<T>
    {
        public Approximate(Approximation<T> approximation)
        {
            ArgumentNullException.ThrowIfNull(approximation);
            Approximation = approximation;
        }

        public Approximation<T> Approximation { get; }

        public override KnownState State => KnownState.Approximate;
    }

    /// <summary>The value is not known. Not the same as <see cref="Absent"/> and never false.</summary>
    public sealed record Unknown : Known<T>
    {
        public override KnownState State => KnownState.Unknown;
    }

    /// <summary>No value exists. Not the same as <see cref="Unknown"/> and never false.</summary>
    public sealed record Absent : Known<T>
    {
        public override KnownState State => KnownState.Absent;
    }
}

/// <summary>Factory for <see cref="Known{T}"/> values.</summary>
public static class Known
{
    public static Known<T> Of<T>(T value) => new Known<T>.Exact(value);

    public static Known<T> Approximately<T>(Approximation<T> approximation) => new Known<T>.Approximate(approximation);

    public static Known<T> Unknown<T>() => new Known<T>.Unknown();

    public static Known<T> Absent<T>() => new Known<T>.Absent();
}
