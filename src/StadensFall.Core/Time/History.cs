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
    /// <summary>The change does not start strictly after the start of the latest entry, or (<see cref="History{T}.TryAppend"/> only) it has an open start but the history is not empty.</summary>
    OutOfOrder,
    /// <summary>The previous entry has a closed end that lies after the start of the change, or the change ends after the next scheduled entry starts.</summary>
    Overlap,

    /// <summary>Only for <see cref="History{T}.TryRecord"/>: the change starts before world time now. Ordinary gameplay never rewrites the past.</summary>
    Retroactive,
}
/// <summary>
/// An append-only history of dated values for one attribute of one subject (R11.7, design section 2a).
/// <list type="bullet">
/// <item>Entries are appended in chronological order of their start. <see cref="TryAppend"/> closes the latest entry's open end at
/// the start of the change, never edits an earlier value, rejects overlap and out-of-order starts, and leaves gaps as gaps.</item>
/// <item><see cref="AsOf(WorldInstant)"/> returns the value whose validity interval contains the instant, and
/// <see cref="Known.Unknown{T}"/> otherwise. It never returns the nearest or the current value (R11.10). At the exact start
/// of an interval it returns that interval's value (contracts 7.6).</item>
/// <item>Recorded history and scheduled changes: ordinary gameplay uses <see cref="TryRecord"/>, which never changes the past (start before now is
/// rejected) and is not blocked by a future-dated entry such as a scheduled job change. Retroactive correction or migration is not supported
/// here and needs an explicit definition (content-contracts 7.6, OD-15).</item>
/// <item>The current state is <see cref="Current"/>, which is <c>AsOf(now)</c>. It is never the most recently stored entry,
/// because that may be future-dated (R11.11). There is deliberately no "latest" accessor.</item>
/// </list>
/// <see cref="AsOf(WorldInstant)"/> supplies objective world state and record content only. It is never a shortcut around the
/// knowledge model: what a witness or resident says about a past value comes from their knowledge, belief and permitted
/// narrative information, not from this history (R11.8, R11.12).
/// </summary>
public sealed class History<T> where T : notnull
{
    // The entries as given by the caller (the end of an entry is only what the caller stated). Chronological by start.
    private readonly List<Dated<T>> _raw = [];
    // The same entries with each open end closed at the start of the next entry. Rebuilt on every change. All reads use it.
    private List<Dated<T>> _entries = [];
    /// <summary>The entries in chronological order, each open end closed at the start of the next entry. The latest entry is not the current state (see <see cref="Current"/>).</summary>
    public IReadOnlyList<Dated<T>> Entries => _entries;
    /// <summary>
    /// The scheduled changes at world time <paramref name="now"/>: the entries that start after it. They are objective future state,
    /// not yet part of the recorded history. They become recorded when world time reaches them, without any copy or move.
    /// </summary>
    public IReadOnlyList<Dated<T>> Scheduled(WorldInstant now) =>
        _entries.Where(e => e.Validity.From is { } from && from > now).ToList();
    /// <summary>The recorded entries at world time <paramref name="now"/>: those that start at or before it.</summary>
    public IReadOnlyList<Dated<T>> Recorded(WorldInstant now) =>
        _entries.Where(e => e.Validity.From is not { } from || from <= now).ToList();
    private void Rebuild()
    {
        var effective = new List<Dated<T>>(_raw.Count);
        for (var i = 0; i < _raw.Count; i++)
        {
            var entry = _raw[i];
            if (entry.Validity.ToExclusive is null && i + 1 < _raw.Count && _raw[i + 1].Validity.From is { } nextFrom)
            {
                entry = new Dated<T>(entry.Value, entry.Validity.ClosedAt(nextFrom), entry.Source);
            }
            effective.Add(entry);
        }
        _entries = effective;
    }    /// <summary>
    /// Appends a change after the latest entry (authored data is sorted and validated before it is loaded, and uses this method), or returns why
    /// it is not allowed. The history is unchanged unless the result is <see cref="HistoryAppendResult.Appended"/>.
    /// </summary>
    public HistoryAppendResult TryAppend(Dated<T> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (_raw.Count == 0)
        {
            _raw.Add(change);
            Rebuild();
            return HistoryAppendResult.Appended;
        }

        if (change.Validity.From is not { } from)
        {
            return HistoryAppendResult.OutOfOrder;
        }

        var last = _raw[^1];
        if (last.Validity.From is { } lastFrom && from <= lastFrom)
        {
            return HistoryAppendResult.OutOfOrder;
        }

        if (last.Validity.ToExclusive is { } lastEnd && from < lastEnd)
        {
            return HistoryAppendResult.Overlap;
        }

        _raw.Add(change);
        Rebuild();
        return HistoryAppendResult.Appended;
    }

    /// <summary>
    /// Records a change during play at world time <paramref name="now"/>. Unlike <see cref="TryAppend"/> it is not blocked by scheduled future
    /// entries: a change starting at or after <paramref name="now"/> and before the first scheduled entry is inserted ahead of it (the
    /// scheduled entry stays unchanged and still closes the new entry's open end). Rejected with <see cref="HistoryAppendResult.Retroactive"/>
    /// when it starts before <paramref name="now"/> (the recorded past is never modified), <see cref="HistoryAppendResult.OutOfOrder"/> when it does
    /// not start after the last recorded entry or not before the first scheduled one, and <see cref="HistoryAppendResult.Overlap"/> as for
    /// <see cref="TryAppend"/>. The past rule also holds for an empty history. An open start reaches back before <paramref name="now"/>
    /// and is always <see cref="HistoryAppendResult.Retroactive"/>, whether the history is empty or populated (Owner decision 2026-12-30).
    /// Authored history uses <see cref="TryAppend"/>.
    /// </summary>
    public HistoryAppendResult TryRecord(Dated<T> change, WorldInstant now)
    {
        ArgumentNullException.ThrowIfNull(change);

        // Gameplay never rewrites the past (contracts 7.6), also into an empty history. An open start reaches back before now.
        if (change.Validity.From is not { } from)
        {
            return HistoryAppendResult.Retroactive;
        }

        if (from < now)
        {
            return HistoryAppendResult.Retroactive;
        }

        if (_raw.Count == 0)
        {
            _raw.Add(change);
            Rebuild();
            return HistoryAppendResult.Appended;
        }

        var index = _raw.FindIndex(e => e.Validity.From is { } f && f > now);
        if (index < 0)
        {
            index = _raw.Count;
        }

        if (index > 0)
        {
            var previous = _raw[index - 1];
            if (previous.Validity.From is { } previousFrom && from <= previousFrom)
            {
                return HistoryAppendResult.OutOfOrder;
            }

            if (previous.Validity.ToExclusive is { } previousEnd && from < previousEnd)
            {
                return HistoryAppendResult.Overlap;
            }
        }

        if (index < _raw.Count)
        {
            var nextFrom = _raw[index].Validity.From!.Value;
            if (from >= nextFrom)
            {
                return HistoryAppendResult.OutOfOrder;
            }

            if (change.Validity.ToExclusive is { } end && end > nextFrom)
            {
                return HistoryAppendResult.Overlap;
            }
        }

        _raw.Insert(index, change);
        Rebuild();
        return HistoryAppendResult.Appended;
    }

    /// <summary>Records a change, throwing <see cref="InvalidOperationException"/> when <see cref="TryRecord"/> would reject it.</summary>
    public void Record(Dated<T> change, WorldInstant now)
    {
        var result = TryRecord(change, now);
        if (result != HistoryAppendResult.Appended)
        {
            throw new InvalidOperationException($"The change cannot be recorded in the history: {result}.");
        }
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
