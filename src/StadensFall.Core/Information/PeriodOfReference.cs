using StadensFall.Core.Time;

namespace StadensFall.Core.Information;

// Temporal semantic boundary (task 3.9 follow-up B, Owner decision 2027-01-01, R11.13 to R11.15, Property 48).
//
// THE THREE TIMES. A statement about the past keeps three times apart, and Core already has a home for each of them:
//   1. when the described fact or activity APPLIED   Statement.TimeClaimed (what a statement claims), and, new here, InformationEntry.AppliesDuring, PniEntry.AppliesDuring and the asked
//                                                    period of a TopicSelection (all Known<TimeInterval>);
//   2. when the person ACQUIRED the information      InformationSource.ObtainedAt (carried into AssertionBasis.AcquiredAt);
//   3. when the person MADE the statement            Statement.TimeMade.
// None of them is derived from another, and none of them is read from the objective as-of store (History<T>, SemanticAttributeHistories): nothing in this file or in the planner refers to it.
//
// WHAT A PERIOD IS. A Known<TimeInterval>: a half-open validity interval whose ends may be open (contracts 7.6), or an approximation, or unknown. The four states of Known<T> stay distinct. An
// approximate or unknown period is never converted into an interval, and an interval is never replaced by the nearest one. Nothing is parsed here: turning the Player's words for a time
// (QuestionUnit.Time, which keeps the Player's own words) into an interval is not part of this boundary and is owned by the tasks named in contracts 3.13 item 7.
//
// THE FAIL-CLOSED MINIMUM. Only one relation is decided: an EXACT held period that contains the whole asked period covers it. Everything that would need a gameplay decision is not decided and
// answers nothing (Relate returns Undetermined or PartialOverlap, and the planner gives NoContent(PeriodNotResolved), which asserts nothing; whether the person then asks which period is meant
// is task 3.10): how an approximate period overlaps a question, and what a person remembers when the asked period only partly overlaps the period of what the person holds. Both are raised
// as Owner questions.

/// <summary>How the period of something a person holds (or may say) relates to the period that a question asks about.</summary>
public enum PeriodRelation
{
    /// <summary>The question names no period, or an unknown one. Nothing is filtered: the person answers from what is held and the answer keeps the period of what is held.</summary>
    NotQualified,

    /// <summary>An exact held period contains the whole asked period.</summary>
    Covers,

    /// <summary>An exact held period and the asked period share no instant. The holding is not about the asked period.</summary>
    Disjoint,

    /// <summary>An exact held period and the asked period share some instants but the held period does not contain the whole asked period. Not decided: fails closed.</summary>
    PartialOverlap,

    /// <summary>Either period is approximate, unknown or absent, or the held content has no period. Not decided: fails closed. No nearest value is substituted.</summary>
    Undetermined,
}

/// <summary>The one decided relation between an asked period and a held period (see the notes at the top of this file).</summary>
public static class PeriodOfReference
{
    /// <summary>True when the question names a period that has to be matched (an interval or an approximation). A null or unknown period is no qualification.</summary>
    public static bool IsQualified(Known<TimeInterval>? asked) => asked is not null && asked.State != KnownState.Unknown;

    public static PeriodRelation Relate(Known<TimeInterval>? asked, Known<TimeInterval>? held)
    {
        if (!IsQualified(asked))
        {
            return PeriodRelation.NotQualified;
        }

        if (asked is not Known<TimeInterval>.Exact { Item: var question } || held is not Known<TimeInterval>.Exact { Item: var has })
        {
            return PeriodRelation.Undetermined;
        }

        if (!question.Overlaps(has))
        {
            return PeriodRelation.Disjoint;
        }

        return Contains(has, question) ? PeriodRelation.Covers : PeriodRelation.PartialOverlap;
    }

    private static bool Contains(TimeInterval outer, TimeInterval inner)
    {
        var startOk = outer.From is not { } outerFrom || (inner.From is { } innerFrom && outerFrom <= innerFrom);
        var endOk = outer.ToExclusive is not { } outerTo || (inner.ToExclusive is { } innerTo && innerTo <= outerTo);
        return startOk && endOk;
    }
}
