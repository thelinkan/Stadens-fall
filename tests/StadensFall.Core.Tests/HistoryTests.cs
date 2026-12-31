using CsCheck;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using Xunit;
namespace StadensFall.Core.Tests;
public class HistoryTests
{
    private static WorldInstant I(long ms) => new(ms);
    private static Dated<string> Open(string value, long from) => new(value, TimeInterval.StartingAt(I(from)), ValueSource.Authored);
    private static Dated<string> Closed(string value, long from, long to) => new(value, TimeInterval.Between(I(from), I(to)), ValueSource.Authored);
    private static Known<string> Is(string value) => Known.Of(value);
    private static Known<string> Unknown => Known.Unknown<string>();
    [Fact]
    public void Appending_a_change_closes_the_previous_open_interval_and_keeps_the_earlier_value()
    {
        var history = new History<string>();
        history.Append(Open("brown", 10));
        history.Append(Open("grey", 100));
        Assert.Equal(2, history.Entries.Count);
        Assert.Equal("brown", history.Entries[0].Value);
        Assert.Equal(TimeInterval.Between(I(10), I(100)), history.Entries[0].Validity);
        Assert.Equal(TimeInterval.StartingAt(I(100)), history.Entries[1].Validity);
    }
    [Fact]
    public void AsOf_at_an_interval_start_returns_the_later_value_and_at_the_last_millisecond_the_earlier_one()
    {
        var history = new History<string>();
        history.Append(Open("brown", 10));
        history.Append(Open("grey", 100));
        Assert.Equal(Is("brown"), history.AsOf(I(99)));
        Assert.Equal(Is("grey"), history.AsOf(I(100)));
        Assert.Equal(Is("brown"), history.AsOf(I(10)));
    }
    [Fact]
    public void Recording_into_an_empty_history_rejects_a_start_before_now_but_authored_append_stays_free()
    {
        var recorded = new History<string>();
        Assert.Equal(HistoryAppendResult.Retroactive, recorded.TryRecord(Open("x", 50), I(100)));
        Assert.Equal(HistoryAppendResult.Retroactive, recorded.TryRecord(new Dated<string>("x", TimeInterval.EndingBefore(I(500)), ValueSource.RuntimeGenerated), I(100)));
        Assert.Empty(recorded.Entries);
        Assert.Throws<InvalidOperationException>(() => recorded.Record(Open("x", 50), I(100)));
        Assert.Equal(HistoryAppendResult.Appended, recorded.TryRecord(Open("x", 100), I(100)));
        var authored = new History<string>();
        Assert.Equal(HistoryAppendResult.Appended, authored.TryAppend(Open("x", 50)));
    }

    [Fact]
    public void Recording_an_open_start_is_retroactive_both_in_an_empty_and_in_a_populated_history()
    {
        var openStart = new Dated<string>("x", TimeInterval.EndingBefore(I(500)), ValueSource.RuntimeGenerated);
        var empty = new History<string>();
        Assert.Equal(HistoryAppendResult.Retroactive, empty.TryRecord(openStart, I(100)));
        Assert.Empty(empty.Entries);
        var populated = new History<string>();
        populated.Append(Open("clerk", 0));
        Assert.Equal(HistoryAppendResult.Retroactive, populated.TryRecord(openStart, I(100)));
        Assert.Single(populated.Entries);
        // A non-open start before the last entry keeps its other meaning.
        Assert.Equal(HistoryAppendResult.OutOfOrder, populated.TryRecord(Open("x", 0), I(0)));
    }

    [Fact]
    public void AsOf_before_the_first_entry_is_unknown_and_never_the_nearest_value()
    {
        var history = new History<string>();
        history.Append(Open("brown", 10));
        Assert.Equal(Unknown, history.AsOf(I(9)));
        Assert.Equal(Unknown, new History<string>().AsOf(I(0)));
    }
    [Fact]
    public void A_gap_between_entries_stays_unknown()
    {
        var history = new History<string>();
        history.Append(Closed("brown", 10, 20));
        history.Append(Open("grey", 30));
        Assert.Equal(Is("brown"), history.AsOf(I(19)));
        Assert.Equal(Unknown, history.AsOf(I(20)));
        Assert.Equal(Unknown, history.AsOf(I(29)));
        Assert.Equal(Is("grey"), history.AsOf(I(30)));
    }
    [Fact]
    public void The_current_state_is_AsOf_now_and_never_a_future_dated_latest_entry()
    {
        var history = new History<string>();
        history.Append(Open("old facade", 0));
        history.Append(Open("renovated facade", 1000)); // stored last, valid only from 1000
        Assert.Equal(Is("old facade"), history.Current(I(500)));
        Assert.Equal(history.AsOf(I(500)), history.Current(I(500)));
        Assert.Equal(Is("renovated facade"), history.Current(I(1000)));
        Assert.Equal("renovated facade", history.Entries[^1].Value); // the latest stored entry is not the current state
    }
    [Fact]
    public void An_open_start_is_allowed_only_for_the_first_entry()
    {
        var history = new History<string>();
        history.Append(new Dated<string>("before", TimeInterval.EndingBefore(I(10)), ValueSource.Authored));
        Assert.Equal(Is("before"), history.AsOf(I(-1_000_000)));
        history.Append(Open("after", 10));
        Assert.Equal(Is("after"), history.AsOf(I(10)));
        Assert.Equal(HistoryAppendResult.OutOfOrder, history.TryAppend(new Dated<string>("again", TimeInterval.EndingBefore(I(50)), ValueSource.Authored)));
    }
    [Fact]
    public void Out_of_order_and_overlapping_changes_are_rejected_and_leave_the_history_unchanged()
    {
        var history = new History<string>();
        history.Append(Closed("a", 10, 30));
        Assert.Equal(HistoryAppendResult.OutOfOrder, history.TryAppend(Open("b", 5)));
        Assert.Equal(HistoryAppendResult.OutOfOrder, history.TryAppend(Open("b", 10)));
        Assert.Equal(HistoryAppendResult.Overlap, history.TryAppend(Open("b", 20)));
        Assert.Single(history.Entries);
        Assert.Equal(Closed("a", 10, 30), history.Entries[0]);
        Assert.Throws<InvalidOperationException>(() => history.Append(Open("b", 20)));
        Assert.Equal(HistoryAppendResult.Appended, history.TryAppend(Open("b", 30)));
    }
    [Fact]
    public void A_dated_value_is_never_null_and_needs_a_validity_and_a_defined_source()
    {
        Assert.Throws<ArgumentNullException>(() => new Dated<string>(null!, TimeInterval.StartingAt(I(0)), ValueSource.Authored));
        Assert.Throws<ArgumentNullException>(() => new Dated<string>("x", null!, ValueSource.Authored));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Dated<string>("x", TimeInterval.StartingAt(I(0)), (ValueSource)99));
    }
    [Fact]
    public void AsOf_for_an_exact_range_equals_AsOf_for_the_instant()
    {
        var history = new History<string>();
        history.Append(Open("a", 10));
        Assert.Equal(history.AsOf(I(15)), history.AsOf(TimeKnown.Exact(I(15))));
        Assert.Equal(history.AsOf(I(5)), history.AsOf(TimeKnown.Exact(I(5))));
    }
    [Fact]
    public void AsOf_for_a_range_is_exact_only_when_one_value_covers_all_of_it()
    {
        var history = new History<string>();
        history.Append(Closed("a", 10, 20));
        history.Append(Closed("a", 20, 30)); // same value, adjacent
        history.Append(Closed("b", 30, 40));
        history.Append(Open("c", 50));
        Assert.Equal(Is("a"), history.AsOf(TimeKnown.Create(I(10), I(29)))); // both entries hold "a"
        Assert.Equal(Is("b"), history.AsOf(TimeKnown.Create(I(30), I(39))));
        Assert.Equal(Is("c"), history.AsOf(TimeKnown.Create(I(50), I(1_000_000))));
        // the range changes value within it: approximate, no value is claimed
        var changes = Assert.IsType<Known<string>.Approximate>(history.AsOf(TimeKnown.Create(I(29), I(30))));
        Assert.Equal(ApproximationForm.Described, changes.Approximation.Form);
        // the range reaches into a gap, before the first entry, or beyond a closed end: approximate
        Assert.IsType<Known<string>.Approximate>(history.AsOf(TimeKnown.Create(I(39), I(40))));
        Assert.IsType<Known<string>.Approximate>(history.AsOf(TimeKnown.Create(I(5), I(10))));
        Assert.IsType<Known<string>.Approximate>(history.AsOf(TimeKnown.Create(I(45), I(50))));
        // the range lies wholly in a gap or before everything: unknown
        Assert.Equal(Unknown, history.AsOf(TimeKnown.Create(I(40), I(49))));
        Assert.Equal(Unknown, history.AsOf(TimeKnown.Create(I(0), I(9))));
    }
    [Fact]
    public void AsOf_for_a_range_after_a_closed_last_entry_is_unknown_and_an_invalid_range_throws()
    {
        var history = new History<string>();
        history.Append(Closed("a", 10, 20));
        Assert.Equal(Unknown, history.AsOf(TimeKnown.Create(I(20), I(30))));
        Assert.Throws<ArgumentException>(() => history.AsOf(new TimeKnown(I(30), I(20))));
    }
    [Fact]
    public void An_acquired_value_keeps_its_old_value_when_the_attribute_later_changes()
    {
        // R11.9: a record stores the value it captured; the history answer for the earlier date is unchanged by a later append.
        var history = new History<string>();
        history.Append(Open("blue", 0));
        var observed = history.AsOf(I(50));
        history.Append(Open("green", 100));
        Assert.Equal(Is("blue"), observed);
        Assert.Equal(observed, history.AsOf(I(50)));
    }
    private static Gen<(long[] Starts, int[] Values)> Sequences =>
        Gen.Select(Gen.Long[1, 50].Array[1, 8], Gen.Int[0, 3].Array[8], (steps, values) =>
        {
            var starts = new long[steps.Length];
            long at = 0;
            for (var i = 0; i < steps.Length; i++)
            {
                at += steps[i];
                starts[i] = at;
            }
            return (starts, values);
        });
    private static History<int> Build(long[] starts, int[] values, int count)
    {
        var history = new History<int>();
        for (var i = 0; i < count; i++)
        {
            history.Append(new Dated<int>(values[i], TimeInterval.StartingAt(I(starts[i])), ValueSource.Authored));
        }
        return history;
    }
    [Fact]
    public void Property_AsOf_inside_an_entrys_interval_returns_that_entrys_value_and_before_the_first_is_unknown()
    {
        Sequences.Sample(sequence =>
        {
            var (starts, values) = sequence;
            var history = Build(starts, values, starts.Length);
            for (var t = 0L; t <= starts[^1] + 5; t++)
            {
                var index = Array.FindLastIndex(starts, s => s <= t);
                var expected = index < 0 ? Known.Unknown<int>() : Known.Of(values[index]);
                if (!history.AsOf(I(t)).Equals(expected) || !history.Current(I(t)).Equals(expected))
                {
                    return false;
                }
            }
            return true;
        }, iter: 200);
    }
    [Fact]
    public void Property_appending_a_later_change_never_changes_an_answer_for_an_earlier_instant()
    {
        Sequences.Where(s => s.Starts.Length >= 2).Sample(sequence =>
        {
            var (starts, values) = sequence;
            var without = Build(starts, values, starts.Length - 1);
            var before = Enumerable.Range(0, (int)starts[^1]).Select(t => without.AsOf(I(t))).ToList();
            without.Append(new Dated<int>(values[starts.Length - 1], TimeInterval.StartingAt(I(starts[^1])), ValueSource.Authored));
            var after = Enumerable.Range(0, (int)starts[^1]).Select(t => without.AsOf(I(t))).ToList();
            return before.SequenceEqual(after);
        }, iter: 200);
    }
    [Fact]
    public void A_scheduled_future_change_does_not_block_an_earlier_change_that_is_not_before_now()
    {
        var history = new History<string>();
        history.Append(Open("clerk", 0));
        history.Append(Open("manager", 1000)); // scheduled job change, now = 100
        Assert.Equal(HistoryAppendResult.Appended, history.TryRecord(Open("consultant", 300), I(300)));
        Assert.Equal(["clerk", "consultant", "manager"], history.Entries.Select(e => e.Value));
        Assert.Equal(TimeInterval.Between(I(300), I(1000)), history.Entries[1].Validity);
        Assert.Equal(Is("clerk"), history.AsOf(I(299)));
        Assert.Equal(Is("consultant"), history.AsOf(I(999)));
        Assert.Equal(Is("manager"), history.AsOf(I(1000)));
        Assert.Equal(["manager"], history.Scheduled(I(300)).Select(e => e.Value));
        Assert.Equal(["clerk", "consultant"], history.Recorded(I(300)).Select(e => e.Value));
    }
    [Fact]
    public void Recording_rejects_the_past_a_start_not_after_the_last_recorded_entry_and_a_start_at_or_after_the_scheduled_entry()
    {
        var history = new History<string>();
        history.Append(Open("clerk", 0));
        history.Append(Open("manager", 1000));
        Assert.Equal(HistoryAppendResult.Retroactive, history.TryRecord(Open("x", 50), I(100)));
        Assert.Equal(HistoryAppendResult.OutOfOrder, history.TryRecord(Open("x", 0), I(0)));
        Assert.Equal(HistoryAppendResult.OutOfOrder, history.TryRecord(Open("x", 1000), I(100)));
        Assert.Equal(HistoryAppendResult.OutOfOrder, history.TryRecord(Open("x", 2000), I(100)));
        Assert.Equal(HistoryAppendResult.Overlap, history.TryRecord(Closed("x", 200, 1500), I(100)));
        Assert.Equal(2, history.Entries.Count);
    }
    [Fact]
    public void Recording_keeps_a_stated_closed_end_of_the_last_recorded_entry_as_an_overlap()
    {
        var history = new History<string>();
        history.Append(Closed("clerk", 0, 500));
        history.Append(Open("manager", 1000));
        Assert.Equal(HistoryAppendResult.Overlap, history.TryRecord(Open("x", 200), I(200)));
        Assert.Equal(HistoryAppendResult.Appended, history.TryRecord(Open("x", 500), I(500)));
    }
    [Fact]
    public void Property_recording_before_a_scheduled_change_keeps_the_recorded_past_and_the_scheduled_future_unchanged()
    {
        Gen.Select(Gen.Long[0, 50], Gen.Long[1, 50], Gen.Long[1, 50], Gen.Long[1, 50]).Sample(t =>
        {
            var (start, toNow, toChange, toScheduled) = t;
            var now = start + toNow;
            var change = now + toChange - 1;          // now <= change
            var scheduled = change + toScheduled;     // change < scheduled
            var history = new History<string>();
            history.Append(Open("a", start));
            history.Append(Open("s", scheduled));
            var result = history.TryRecord(Open("c", change), I(now));
            var ok = change > start && result == HistoryAppendResult.Appended;
            if (!ok)
            {
                return result == HistoryAppendResult.OutOfOrder && change <= start;
            }
            for (var instant = start - 1; instant <= scheduled + 1; instant++)
            {
                var expected = instant < start ? Unknown : instant < change ? Is("a") : instant < scheduled ? Is("c") : Is("s");
                if (!history.AsOf(I(instant)).Equals(expected))
                {
                    return false;
                }
            }
            return history.Scheduled(I(now)).Select(e => e.Value).SequenceEqual(change > now ? ["c", "s"] : ["s"]);
        }, iter: 300);
    }}
