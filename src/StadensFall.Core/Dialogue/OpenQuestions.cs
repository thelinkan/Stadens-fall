using System.Collections.Immutable;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.Dialogue;

// Open investigative questions (task 3.9 follow-up B, Owner decision 2027-01-01, R37.9, R38.12, Property 19).
//
// THE PROBLEM. "Hade din fru några fiender?", "Var det någon hon hade problem med?", "Vilka brukade hon umgås med?" and "Är det något annat du tycker att vi borde känna till?" name no suspect
// and no predefined clue. The topic matcher treats a question that fits several topics as AMBIGUOUS and reveals nothing (Owner decision 2026-12-31), which is right for a question that means
// ONE thing. An open question deliberately covers several independent meanings, so it is a distinct, approved case.
//
// THE MECHANISM (engine-side, deterministic, no model). An OPEN QUESTION is a topic of the vocabulary like any other (it is matched by its own terms, so the matcher's rule is unchanged) that is
// registered with an OpenQuestionScope: the meanings it spans, each a topic of its own. Planning it plans the open topic and every member topic SEPARATELY with the normal planner, each under
// its own entries, its own conditions, its own withholds and its own consistency check. So:
//   * the answer contains exactly the members that assert something (ordinary information as well as case-related information), each with its own basis, and nothing else;
//   * a member that is withheld, unknown, inconsistent or conflicting contributes NOTHING and is not mentioned, so a withheld secret leaves no trace. A withhold keeps its scope: it never
//     touches another member or another question;
//   * nothing is filtered, ordered or scored by hidden case relevance (the planner has no such input) and the parts are in ONE fixed order, by proposition identifier, so the order is neither a
//     ranking nor a list of suspects;
//   * when no part asserts anything, the meaning is that of the open topic ITSELF (as for any topic), never derived from the members, so the result is the same whether or not a member is
//     withheld: a secret can be neither confirmed nor denied by the shape of the reply;
//   * nothing is synthesised: a part is an Assert meaning of the normal planner, so it contains only assertions of the person's own entries. A personal opinion or suspicion is the person's
//     own belief entry and is expressed with the held certainty in its basis; a disagreement is just an assertion of the disagreement and is never turned into a motive.
//
// WHAT IT DOES NOT DO. It adds no content form. Who decides which meanings an open question spans is a content concept that does not exist yet (an authored or vocabulary grouping); the scope
// is a Core value that a caller builds, and only tests build it in M02. The content form is recorded as an Owner question and scheduled in contracts 3.13 (tasks 3.17, 7.5 and 7.2).

/// <summary>The meanings that one open question spans. Internal: the scope can name protected topics, so it is never given to the interpretation model or the Player.</summary>
[NotForPlayerProjection]
public sealed record OpenQuestionScope
{
    public OpenQuestionScope(PropositionId topic, IEnumerable<PropositionId> members)
    {
        ArgumentNullException.ThrowIfNull(topic);
        ArgumentNullException.ThrowIfNull(members);
        Topic = topic;
        Members = [.. members.Where(m => !m.Equals(topic)).Distinct().OrderBy(m => m.ToString(), StringComparer.Ordinal)];
    }

    /// <summary>The topic of the open question itself, matched by its own terms like any topic.</summary>
    public PropositionId Topic { get; }

    /// <summary>The topics that the question spans, in the one fixed (ordinal) order. Never ordered by relevance.</summary>
    public ImmutableArray<PropositionId> Members { get; }
}

/// <summary>The scopes of the open questions of the loaded content. Internal, like the vocabulary.</summary>
[NotForPlayerProjection]
public sealed class OpenQuestionScopes
{
    private readonly Dictionary<PropositionId, OpenQuestionScope> _scopes = [];

    /// <summary>Adds a scope. Returns false and adds nothing when the topic already has one.</summary>
    public bool Add(OpenQuestionScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return _scopes.TryAdd(scope.Topic, scope);
    }

    public OpenQuestionScope? Find(PropositionId topic)
    {
        ArgumentNullException.ThrowIfNull(topic);
        return _scopes.GetValueOrDefault(topic);
    }
}

/// <summary>One permitted meaning of an open question: the topic it belongs to and what the normal planner permits for it.</summary>
[NotForPlayerProjection]
public sealed record OpenQuestionPart(PropositionId Topic, ResponseMeaning.Assert Meaning, ImmutableArray<PlanDiagnostic> Diagnostics);

/// <summary>
/// The permitted meaning of an open question: the parts that assert something, or, when there is none, exactly one fallback meaning (the planner's meaning of the open topic itself). It carries
/// no score, no rank and no relevance value. Making it changes no state.
/// </summary>
[NotForPlayerProjection]
public sealed record OpenQuestionPlan
{
    public OpenQuestionPlan(PropositionId topic, IEnumerable<OpenQuestionPart> parts, ResponseMeaning? fallback, IEnumerable<PlanDiagnostic>? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(topic);
        ArgumentNullException.ThrowIfNull(parts);
        Topic = topic;
        Parts = [.. parts];
        Fallback = fallback;
        Diagnostics = diagnostics is null ? [] : [.. diagnostics];
        if (Parts.IsEmpty == (Fallback is null))
        {
            throw new ArgumentException("An open-question plan has parts or one fallback meaning, never both and never neither.");
        }
    }

    public PropositionId Topic { get; }

    public ImmutableArray<OpenQuestionPart> Parts { get; }

    /// <summary>The meaning when no part asserts anything. Null when there are parts.</summary>
    public ResponseMeaning? Fallback { get; }

    /// <summary>Developer diagnostics of every planned topic. Internal: it can name entries and withheld topics that the Player must never see.</summary>
    public ImmutableArray<PlanDiagnostic> Diagnostics { get; }
}

/// <summary>Plans an open question from the interviewee's own holdings and entries (see the notes at the top of this file).</summary>
public static class OpenQuestionPlanner
{
    public static OpenQuestionPlan Plan(IntervieweeHoldings holdings, OpenQuestionScope scope, IDisclosureConditionEvaluator? conditions = null, Known<TimeInterval>? period = null)
    {
        ArgumentNullException.ThrowIfNull(holdings);
        ArgumentNullException.ThrowIfNull(scope);
        var parts = new List<OpenQuestionPart>();
        var diagnostics = new List<PlanDiagnostic>();
        ResponseMeaning? own = null;
        foreach (var topic in scope.Members.Append(scope.Topic).OrderBy(t => t.ToString(), StringComparer.Ordinal))
        {
            var planned = ResponsePlanner.PlanTopicDetailed(holdings, topic, conditions, period);
            diagnostics.AddRange(planned.Diagnostics);
            if (topic.Equals(scope.Topic))
            {
                own = planned.Meaning;
            }

            if (planned.Meaning is ResponseMeaning.Assert assert)
            {
                parts.Add(new OpenQuestionPart(topic, assert, planned.Diagnostics));
            }
        }

        return new OpenQuestionPlan(scope.Topic, parts, parts.Count == 0 ? own : null, diagnostics);
    }
}
