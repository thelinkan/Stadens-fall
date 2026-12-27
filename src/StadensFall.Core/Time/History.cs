using StadensFall.Core.Information;
namespace StadensFall.Core.Time;
/// <summary>
/// Where a dated value comes from. Provisional minimal form: the generation provenance of R22.1 and R54.8 (generator version,
/// catalogue revisions) arrives with the generator tasks and replaces or extends this type.
/// </summary>
public enum ValueSource
{
    Authored,
    ReviewedGenerated,
    RuntimeGenerated,
}
/// <summary>A value with the half-open interval in which it is valid (R11.7). The value is never null.</summary>
public sealed record Dated<T> where T : notnull
{
    public Dated(T value, TimeInterval validity, ValueSource source)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(validity);
        if (!Enum.IsDefined(source))
        {
            throw new ArgumentOutOfRangeException(nameof(source), source, "Undefined value source.");
        }
        Value = value;
        Validity = validity;
        Source = source;
    }
    public T Value { get; }
    public TimeInterval Validity { get; }
    public ValueSource Source { get; }
}
/// <summary>Outcome of <see cref="History{T}.TryAppend"/>.</summary>
public enum HistoryAppendResult
{
    Appended,
    /// <summary>The change does not start strictly after the start of the latest entry, or it has an open start but the history is not empty.</summary>
    OutOfOrder,
    /// <summary>The latest entry has a closed end that lies after the start of the change.</summary>
    Overlap,
}
/// <summary>
/// An append-only history of dated values for one attribute of one subject (R11.7, design section 2a).
/// <list type="bullet">
/// <item>Entries are appended in chronological order of their start. <see cref="TryAppend"/> closes the latest entry's open end at
/// the start of the change, never edits an earlier value, rejects overlap and out-of-order starts, and leaves gaps as gaps.</item>
/// <item><see cref="AsOf(WorldInstant)"/> returns the value whose validity interval contains the instant, and
/// <see cref="Known.Unknown{T}"/> otherwise. It never returns the nearest or the current value (R11.10). At the exact start
/// of an interval it returns that interval's value (contracts 7.6).</item>
/// <item>The current state is <see cref="Current"/>, which is <c>AsOf(now)</c>. It is never the most recently stored entry,
/// because that may be future-dated (R11.11). There is deliberately no "latest" accessor.</item>
/// </list>
/// <see cref="AsOf(WorldInstant)"/> supplies objective world state and record content only. It is never a shortcut around the
/// knowledge model: what a witness or resident says about a past value comes from their knowledge, belief and permitted
/// narrative information, not from this history (R11.8, R11.12).
/// </summary>
public sealed class History<T> where T : notnull
{
    private readonly List<Dated<T>> _entries = [];
    private readonly IReadOnlyList<Dated<T>> _view;
    public History()
    {
        _view = _entries.AsReadOnly();
    }
    /// <summary>The entries in chronological order. The latest entry is not the current state (see <see cref="Current"/>).</summary>
    public IReadOnlyList<Dated<T>> Entries => _view;
    /// <summary>Appends a change or returns why it is not allowed. The history is unchanged unless the result is <see cref="HistoryAppendResult.Appended"/>.</summary>
    public HistoryAppendResult TryAppend(Dated<T> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (_entries.Count == 0)
        {
            _entries.Add(change);
            return HistoryAppendResult.Appended;
        }
        if (change.Validity.From is not { } from)
        {
            return HistoryAppendResult.OutOfOrder;
        }
        var last = _entries[^1];
        if (last.Validity.From is { } lastFrom && from <= lastFrom)
        {
            return HistoryAppendResult.OutOfOrder;
        }
        if (last.Validity.ToExclusive is { } lastEnd)
        {
            if (from < lastEnd)
            {
                return HistoryAppendResult.Overlap;
            }
        }
        else
        {
            // Close the open end at the start of the change. The value of the earlier entry is not touched.
            _entries[^1] = new Dated<T>(last.Value, last.Validity.ClosedAt(from), last.Source);
        }
        _entries.Add(change);
        return HistoryAppendResult.Appended;
    }
    /// <summary>Appends a change, throwing <see cref="InvalidOperationException"/> when <see cref="TryAppend"/> would reject it.</summary>
    public void Append(Dated<T> change)
    {
        var result = TryAppend(change);
        if (result != HistoryAppendResult.Appended)
        {
            throw new InvalidOperationException($"The change cannot be appended to the history: {result}.");
        }
    }
    /// <summary>The value valid at <paramref name="when"/>, or <see cref="Known.Unknown{T}"/> when no entry covers it.</summary>
    public Known<T> AsOf(WorldInstant when)
    {
        foreach (var entry in _entries)
        {
            if (entry.Validity.Contains(when))
            {
                return Known.Of(entry.Value);
            }
        }
        return Known.Unknown<T>();
    }
    /// <summary>
    /// The value for a possible-time range. Exact when the whole range is covered by entries that all hold the same value
    /// (always the case for an exact instant that is covered). <see cref="Known.Unknown{T}"/> when no entry intersects the range.
    /// Otherwise (the range spans a gap or different values) an approximate result without a value
    /// (<see cref="Approximation{T}.Described"/>): the nearest or current value is never substituted (R11.10).
    /// </summary>
    public Known<T> AsOf(TimeKnown when)
    {
        if (!when.IsValid())
        {
            throw new ArgumentException("The time range is not valid: earliest is after latest.", nameof(when));
        }
        if (when.IsExact())
        {
            return AsOf(when.Earliest);
        }
        var covered = true;
        var intersecting = 0;
        T? first = default;
        var sameValue = true;
        WorldInstant? reachedUpTo = null; // end of the covered part so far; null before the first entry and also for "open start"
        var started = false;
        foreach (var entry in _entries)
        {
            var intersects = (entry.Validity.From is not { } f || f <= when.Latest)
                && (entry.Validity.ToExclusive is not { } t || t > when.Earliest);
            if (!intersects)
            {
                continue;
            }
            if (intersecting == 0)
            {
                first = entry.Value;
                // The first intersecting entry must cover the start of the range.
                covered = entry.Validity.From is not { } start || start <= when.Earliest;
            }
            else
            {
                sameValue &= EqualityComparer<T>.Default.Equals(first, entry.Value);
                // A gap exists when this entry starts after the previous one ended.
                covered &= entry.Validity.From is { } s && reachedUpTo is { } r && s <= r;
            }
            intersecting++;
            started = true;
            reachedUpTo = entry.Validity.ToExclusive;
            if (reachedUpTo is null)
            {
                break; // open end: everything later is covered by this entry
            }
        }
        if (!started)
        {
            return Known.Unknown<T>();
        }
        // The last intersecting entry must reach past the end of the range (a closed end reaches it when ToExclusive > Latest).
        if (reachedUpTo is { } end && end <= when.Latest)
        {
            covered = false;
        }
        if (covered && sameValue)
        {
            return Known.Of(first!);
        }
        return Known.Approximately(Approximation<T>.Described(
            covered
                ? "The value changes within the requested time range."
                : "The value is not known throughout the requested time range."));
    }
    /// <summary>The current state: the value valid at the world date <paramref name="now"/>, which is <c>AsOf(now)</c> (R11.11).</summary>
    public Known<T> Current(WorldInstant now) => AsOf(now);
}
