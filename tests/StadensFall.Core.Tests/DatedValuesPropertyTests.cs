using CsCheck;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Property 37: Dated values are retrieved as of the requested date and never overwritten.
/// Validates R11.2, R11.7, R11.8, R11.9, R11.10, R11.11, R19.7 and the Owner clarification of 2026-12-22 (contracts 7.6):
/// <c>AsOf</c> and <c>Current</c> for the present never return a scheduled (future) value.
/// Covered with the types that exist today (<see cref="History{T}"/>). Not covered, deferred in tasks.md:
/// conditional future changes (task 6.4), save and load of as-of answers (tasks 4.5 and 2.11), the content-level rule that a
/// definition overwriting instead of appending is rejected (task 2.16 with the loader and validator of 2.8 and 2.9), and the
/// player-projection level (task 2.20). The example tests are in <see cref="HistoryTests"/> and are not repeated here.
/// </summary>
public class DatedValuesPropertyTests
{
    private const long Horizon = 400;

    private static WorldInstant I(long ms) => new(ms);

    // One generated history. Entry i has the distinct value i, so a leaked or substituted value is always detectable.
    // StatedEnds[i] is null (open end, closed implicitly by the next entry) or an end in (start, next start].
    private sealed record Spec(long[] Starts, long?[] StatedEnds, long Now);

    private static readonly Gen<Spec> SpecGen =
        Gen.Select(Gen.Long[1, 30].Array[1, 8], Gen.Long[1, 30].Array[8], Gen.Bool.Array[8], Gen.Long[0, 260], (steps, ends, closed, now) =>
        {
            var starts = new long[steps.Length];
            long at = 0;
            for (var i = 0; i < steps.Length; i++)
            {
                at += steps[i];
                starts[i] = at;
            }

            var statedEnds = new long?[steps.Length];
            for (var i = 0; i < steps.Length; i++)
            {
                if (closed[i])
                {
                    var limit = i + 1 < steps.Length ? starts[i + 1] : starts[i] + 30;
                    statedEnds[i] = Math.Min(starts[i] + ends[i], limit);
                }
            }

            return new Spec(starts, statedEnds, now);
        });

    private static Dated<int> Entry(Spec s, int i) => new(
        i,
        s.StatedEnds[i] is { } end ? TimeInterval.Between(I(s.Starts[i]), I(end)) : TimeInterval.StartingAt(I(s.Starts[i])),
        ValueSource.Authored);

    private static History<int> Build(Spec s)
    {
        var history = new History<int>();
        for (var i = 0; i < s.Starts.Length; i++)
        {
            history.Append(Entry(s, i));
        }

        return history;
    }

    // The reference answer: the entry with the latest start at or before t, provided its stated end does not lie at or before t.
    private static Known<int> Expected(Spec s, long t)
    {
        var index = Array.FindLastIndex(s.Starts, start => start <= t);
        return index < 0 || (s.StatedEnds[index] is { } end && end <= t) ? Known.Unknown<int>() : Known.Of(index);
    }

    private static List<Known<int>> Answers(History<int> history, long from, long to) =>
        Enumerable.Range(0, (int)(to - from + 1)).Select(k => history.AsOf(I(from + k))).ToList();

    [Fact]
    public void Property_37_AsOf_returns_the_value_whose_interval_contains_the_date_and_unknown_otherwise()
    {
        // Feature: stadens-fall, Property 37: Dated values are retrieved as of the requested date and never overwritten
        SpecGen.Sample(spec =>
        {
            var history = Build(spec);
            for (var t = -2L; t <= Horizon; t++)
            {
                var expected = Expected(spec, t);
                if (!history.AsOf(I(t)).Equals(expected) || !history.Current(I(t)).Equals(expected))
                {
                    return false;
                }
            }

            // Ranges (R11.10): a result that is not approximate equals the answer for every instant of the range, so the
            // nearest or current value is never substituted; an approximate result claims no value.
            for (var from = 0L; from <= spec.Starts[^1] + 5; from += 7)
            {
                var to = from + 11;
                var range = history.AsOf(TimeKnown.Create(I(from), I(to)));
                if (range is not Known<int>.Approximate
                    && Enumerable.Range(0, (int)(to - from + 1)).Any(k => !range.Equals(history.AsOf(I(from + k)))))
                {
                    return false;
                }
            }

            return true;
        }, iter: 300);
    }

    [Fact]
    public void Property_37_present_time_AsOf_and_Current_never_return_a_scheduled_value()
    {
        // Feature: stadens-fall, Property 37: Dated values are retrieved as of the requested date and never overwritten
        SpecGen.Sample(spec =>
        {
            var history = Build(spec);
            var now = I(spec.Now);
            var scheduled = history.Scheduled(now);
            var recorded = history.Recorded(now);

            // The two views partition the entries by start, and scheduled entries lie strictly in the future.
            if (scheduled.Any(e => e.Validity.From is not { } from || from <= now)
                || recorded.Any(e => e.Validity.From is { } from && from > now)
                || scheduled.Count + recorded.Count != history.Entries.Count)
            {
                return false;
            }

            var scheduledValues = scheduled.Select(e => e.Value).ToHashSet();
            for (var t = -2L; t <= spec.Now; t++)
            {
                if (history.AsOf(I(t)) is Known<int>.Exact past && scheduledValues.Contains(past.Item))
                {
                    return false;
                }
            }

            if (history.Current(now) is Known<int>.Exact current && scheduledValues.Contains(current.Item))
            {
                return false;
            }

            // The latest stored entry is not the current state when it is scheduled (R11.11).
            return scheduled.Count == 0 || !history.Current(now).Equals(Known.Of(history.Entries[^1].Value));
        }, iter: 300);
    }

    [Fact]
    public void Property_37_a_scheduled_value_becomes_current_only_when_the_date_reaches_its_start_and_is_not_copied_or_moved()
    {
        // Feature: stadens-fall, Property 37: Dated values are retrieved as of the requested date and never overwritten
        SpecGen.Sample(spec =>
        {
            var history = Build(spec);
            var entries = history.Entries.ToList();
            foreach (var entry in entries)
            {
                var start = entry.Validity.From!.Value;
                var beforeStart = I(start.Milliseconds - 1);
                // Becomes recorded exactly at its start, as the same entry (no copy, no move), and is then the current value.
                if (history.Recorded(beforeStart).Contains(entry) || !history.Recorded(start).Contains(entry)
                    || !history.Current(start).Equals(Known.Of(entry.Value))
                    || history.Scheduled(beforeStart).Count(e => e == entry) != 1)
                {
                    return false;
                }
            }

            // Advancing time changes only the views, never the entries (no mutation by reading).
            _ = history.Recorded(I(Horizon));
            return history.Entries.SequenceEqual(entries);
        }, iter: 200);
    }

    [Fact]
    public void Property_37_recording_or_appending_never_overwrites_an_earlier_entry_or_an_earlier_answer()
    {
        // Feature: stadens-fall, Property 37: Dated values are retrieved as of the requested date and never overwritten
        Gen.Select(SpecGen, Gen.Long[0, 300], Gen.Bool, Gen.Bool, (spec, start, useRecord, closed) => (spec, start, useRecord, closed))
            .Sample(t =>
            {
                var (spec, start, useRecord, closed) = t;
                var history = Build(spec);
                var now = I(spec.Now);
                var entriesBefore = history.Entries.ToList();
                var answersBefore = Answers(history, -2, Horizon);
                var observed = history.AsOf(I(spec.Now)); // an acquired record captured at the time (R11.9)
                var changeEnd = start + 5;
                var change = new Dated<int>(
                    100,
                    closed ? TimeInterval.Between(I(start), I(changeEnd)) : TimeInterval.StartingAt(I(start)),
                    ValueSource.ReviewedGenerated);

                var result = useRecord ? history.TryRecord(change, now) : history.TryAppend(change);
                var answersAfter = Answers(history, -2, Horizon);
                if (result != HistoryAppendResult.Appended)
                {
                    // A rejected change leaves everything unchanged.
                    return history.Entries.SequenceEqual(entriesBefore) && answersAfter.SequenceEqual(answersBefore);
                }

                if (history.Entries.Count != entriesBefore.Count + 1)
                {
                    return false;
                }

                // Every earlier entry keeps its value, start and source; only an implied end may have been closed at the new start,
                // and only for an entry that started before the change.
                foreach (var old in entriesBefore)
                {
                    var kept = history.Entries.Single(e => e.Value == old.Value);
                    var sameStart = kept.Validity.From == old.Validity.From && kept.Source == old.Source;
                    var sameEnd = kept.Validity.ToExclusive == old.Validity.ToExclusive
                        || (kept.Validity.ToExclusive == I(start) && old.Validity.From!.Value.Milliseconds < start
                            && (old.Validity.ToExclusive is null || old.Validity.ToExclusive.Value.Milliseconds > start));
                    if (!sameStart || !sameEnd)
                    {
                        return false;
                    }
                }

                // Answers before the change's start are unchanged. Answers after the scheduled entry that follows it are too.
                for (var k = 0; k < answersBefore.Count; k++)
                {
                    var instant = -2L + k;
                    var following = entriesBefore.Select(e => e.Validity.From!.Value.Milliseconds).Where(f => f > start).DefaultIfEmpty(long.MaxValue).Min();
                    if ((instant < start || instant >= following) && !answersAfter[k].Equals(answersBefore[k]))
                    {
                        return false;
                    }
                }

                // The answer captured earlier for the present date (R11.9) is still the answer when the change starts after it.
                return start <= spec.Now || history.AsOf(I(spec.Now)).Equals(observed);
            }, iter: 400);
    }

    [Fact]
    public void Property_37_recording_never_rewrites_the_past()
    {
        // Feature: stadens-fall, Property 37: Dated values are retrieved as of the requested date and never overwritten
        Gen.Select(SpecGen, Gen.Long[-5, 300], (spec, start) => (spec, start)).Sample(t =>
        {
            var (spec, start) = t;
            var history = Build(spec);
            var before = Answers(history, -2, Horizon);
            var entries = history.Entries.ToList();
            var result = history.TryRecord(new Dated<int>(100, TimeInterval.StartingAt(I(start)), ValueSource.RuntimeGenerated), I(spec.Now));
            if (start < spec.Now)
            {
                return result == HistoryAppendResult.Retroactive && history.Entries.SequenceEqual(entries) && Answers(history, -2, Horizon).SequenceEqual(before);
            }

            // Whatever the outcome, no answer for an instant before now changes.
            return Answers(history, -2, spec.Now - 1).SequenceEqual(before.Take((int)(spec.Now + 2)).ToList());
        }, iter: 300);
    }

    [Fact]
    public void Property_37_recording_never_rewrites_the_past_also_in_an_empty_history()
    {
        // Feature: stadens-fall, Property 37: Dated values are retrieved as of the requested date and never overwritten
        // M01 post-gate review (2026-12-30), finding 1: an empty history used to accept any start, also one before now.
        Gen.Select(Gen.Long[-50, 300], Gen.Long[0, 300], Gen.Bool, (start, now, openStart) => (start, now, openStart)).Sample(t =>
        {
            var (start, now, openStart) = t;
            var history = new History<int>();
            var interval = openStart ? TimeInterval.EndingBefore(I(start + 1)) : TimeInterval.StartingAt(I(start));
            var result = history.TryRecord(new Dated<int>(1, interval, ValueSource.RuntimeGenerated), I(now));
            if (openStart || start < now)
            {
                return result == HistoryAppendResult.Retroactive && history.Entries.Count == 0;
            }

            return result == HistoryAppendResult.Appended && history.Entries.Count == 1 && history.AsOf(I(start)) == Known.Of(1);
        }, iter: 300);
    }

    // History whose stored values are themselves Known<int>: entry i holds Exact(i), an explicit Unknown or an explicit Absent
    // (kinds[i] = 0, 1, 2). This keeps "the stored value is Unknown" apart from "no entry covers the date".
    private static Known<int> StoredValue(int kind, int i) => kind switch
    {
        0 => Known.Of(i),
        1 => Known.Unknown<int>(),
        _ => Known.Absent<int>(),
    };

    private static Dated<Known<int>> KnownEntry(Spec s, int[] kinds, int i) => new(
        StoredValue(kinds[i], i),
        s.StatedEnds[i] is { } end ? TimeInterval.Between(I(s.Starts[i]), I(end)) : TimeInterval.StartingAt(I(s.Starts[i])),
        ValueSource.Authored);

    private static History<Known<int>> BuildKnown(Spec s, int[] kinds, int count)
    {
        var history = new History<Known<int>>();
        for (var i = 0; i < count; i++)
        {
            history.Append(KnownEntry(s, kinds, i));
        }

        return history;
    }

    private static readonly Gen<(Spec Spec, int[] Kinds)> KnownSpecGen =
        Gen.Select(SpecGen, Gen.Int[0, 2].Array[8], (spec, kinds) => (spec, kinds));

    // The instants an entry is in force: from its start to its stated end or the next start, whichever is first.
    private static IEnumerable<long> InForce(Spec s, int i)
    {
        var limit = i + 1 < s.Starts.Length ? s.Starts[i + 1] : Horizon + 1; // the last open entry stays in force
        var end = s.StatedEnds[i] is { } e ? Math.Min(e, limit) : limit;
        return Enumerable.Range(0, (int)(end - s.Starts[i])).Select(k => s.Starts[i] + k);
    }

    [Fact]
    public void Property_37_a_query_before_the_first_recorded_value_is_unknown_never_the_nearest_value()
    {
        // Feature: stadens-fall, Property 37: Dated values are retrieved as of the requested date and never overwritten
        Gen.Select(KnownSpecGen, Gen.Long[1, 60], Gen.Long[0, 15], (t, back, width) => (t.Spec, t.Kinds, back, width)).Sample(t =>
        {
            var (spec, kinds, back, width) = t;
            var first = spec.Starts[0];
            var before = I(first - back);
            var rangeEnd = first - back + Math.Min(width, back - 1); // the whole range lies strictly before the first start
            var plain = Build(spec);
            var known = BuildKnown(spec, kinds, spec.Starts.Length);

            // Checked explicitly (not through the reference model): the answer is the Unknown case, not the first value.
            return plain.AsOf(before) is Known<int>.Unknown
                && plain.Current(before) is Known<int>.Unknown
                && plain.AsOf(TimeKnown.Create(before, I(rangeEnd))) is Known<int>.Unknown
                && plain.AsOf(TimeKnown.Exact(before)) is Known<int>.Unknown
                && known.AsOf(before) is Known<Known<int>>.Unknown
                && known.AsOf(TimeKnown.Create(before, I(rangeEnd))) is Known<Known<int>>.Unknown
                && plain.AsOf(I(first)) is Known<int>.Exact { Item: 0 }; // the first start itself is covered
        }, iter: 300);
    }

    [Fact]
    public void Property_37_an_explicitly_unknown_or_absent_stored_value_is_returned_as_such_and_differs_from_no_entry()
    {
        // Feature: stadens-fall, Property 37: Dated values are retrieved as of the requested date and never overwritten
        KnownSpecGen.Sample(t =>
        {
            var (spec, kinds) = t;
            var n = spec.Starts.Length;
            var history = BuildKnown(spec, kinds, n);
            var noEntry = Known.Unknown<Known<int>>();
            for (var i = 0; i < n; i++)
            {
                var stored = StoredValue(kinds[i], i);
                foreach (var instant in InForce(spec, i))
                {
                    // Exactly the stored value of this entry: never an earlier or later value, and an explicit Unknown or Absent
                    // is wrapped as Exact(stored), which is not the no-entry Unknown.
                    var answer = history.AsOf(I(instant));
                    if (answer is not Known<Known<int>>.Exact exact || !exact.Item.Equals(stored)
                        || answer.Equals(noEntry) || !history.Current(I(instant)).Equals(answer))
                    {
                        return false;
                    }
                }
            }

            // A date no entry covers is the no-entry Unknown even when its neighbours hold explicit Unknown or Absent.
            for (var t0 = -2L; t0 <= Horizon; t0++)
            {
                var covered = Enumerable.Range(0, n).Any(i => InForce(spec, i).Contains(t0));
                if (!covered && !history.AsOf(I(t0)).Equals(noEntry))
                {
                    return false;
                }
            }

            return true;
        }, iter: 300);
    }

    [Fact]
    public void Property_37_explicit_unknown_values_survive_append_and_record_and_are_not_replaced_by_other_values()
    {
        // Feature: stadens-fall, Property 37: Dated values are retrieved as of the requested date and never overwritten
        Gen.Select(KnownSpecGen, Gen.Long[0, 300], Gen.Bool, Gen.Int[0, 2], (t, start, useRecord, kind) => (t.Spec, t.Kinds, start, useRecord, kind))
            .Sample(t =>
            {
                var (spec, kinds, start, useRecord, kind) = t;
                var history = BuildKnown(spec, kinds, spec.Starts.Length);
                var before = Enumerable.Range(0, (int)(Horizon + 3)).Select(k => history.AsOf(I(-2L + k))).ToList();
                var change = new Dated<Known<int>>(StoredValue(kind, 99), TimeInterval.StartingAt(I(start)), ValueSource.RuntimeGenerated);
                var result = useRecord ? history.TryRecord(change, I(spec.Now)) : history.TryAppend(change);
                if (result != HistoryAppendResult.Appended)
                {
                    return Enumerable.Range(0, (int)(Horizon + 3)).All(k => history.AsOf(I(-2L + k)).Equals(before[k]));
                }

                // The new value, itself possibly an explicit Unknown or Absent, is returned at its start.
                if (!history.AsOf(I(start)).Equals(Known.Of(StoredValue(kind, 99))))
                {
                    return false;
                }

                // Every earlier explicit value is still returned unchanged for instants before the change starts.
                for (var k = 0; k < before.Count; k++)
                {
                    var instant = -2L + k;
                    if (instant < start && !history.AsOf(I(instant)).Equals(before[k]))
                    {
                        return false;
                    }
                }

                return true;
            }, iter: 300);
    }

    [Fact]
    public void Property_37_a_range_spanning_different_values_is_approximate_also_with_an_explicit_unknown()
    {
        // Feature: stadens-fall, Property 37: Dated values are retrieved as of the requested date and never overwritten
        KnownSpecGen.Sample(t =>
        {
            var (spec, kinds) = t;
            var n = spec.Starts.Length;
            // Contiguous entries (no stated ends), so the range is fully covered and only the changing value makes it approximate.
            var contiguous = new Spec(spec.Starts, new long?[n], spec.Now);
            var known = BuildKnown(contiguous, kinds, n);
            var plain = Build(contiguous);
            for (var i = 0; i + 1 < n; i++)
            {
                // The range from the start of entry i to the start of entry i + 1 includes both entries.
                var range = TimeKnown.Create(I(spec.Starts[i]), I(spec.Starts[i + 1]));
                var plainAnswer = plain.AsOf(range); // distinct values: always different
                if (plainAnswer is not Known<int>.Approximate { Approximation.Form: ApproximationForm.Described })
                {
                    return false;
                }

                var answer = known.AsOf(range);
                var differs = !StoredValue(kinds[i], i).Equals(StoredValue(kinds[i + 1], i + 1));
                if (differs)
                {
                    // No value claimed, not Unknown, not Exact (so neither value of the two entries is returned).
                    if (answer is not Known<Known<int>>.Approximate { Approximation.Form: ApproximationForm.Described }
                        || answer is Known<Known<int>>.Unknown or Known<Known<int>>.Exact)
                    {
                        return false;
                    }
                }
                else if (!answer.Equals(Known.Of(StoredValue(kinds[i], i))))
                {
                    // Two entries holding the same explicit value (for example two Unknown) give that value, not Approximate.
                    return false;
                }
            }

            return true;
        }, iter: 300);
    }
}
