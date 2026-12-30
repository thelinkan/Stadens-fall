using System.Reflection;
using System.Text.RegularExpressions;
using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Content;
using StadensFall.Core;
using StadensFall.Core.Archive;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// Task 2.20 player-projection tests (R7.1, R9.11, R10.7, R26.5, R27.5, contracts 3.8, 3.9a, 7.6, 14).
/// Reflection over the whole type graph that a Player-visible type can reach: no internal-only type, no relevance, ranking or score member,
/// and no <see cref="History{T}"/> (whose scheduled values must never reach a projection).
/// <para>
/// Scope of the forbidden-name scan (Owner clarification, 2.20 follow-up): the prohibition on hidden suspect, importance and relevance metadata
/// targets metadata that the engine provides and the Player must not see. It does not prohibit a legitimate Player-created suspect list or other
/// explicitly authorised player-facing information, and the solution disclosure after success has its own approved rules. Such a member or type is
/// allowed only by marking it <see cref="PlayerAuthoredContentAttribute"/> (the Player-created path, for example a <c>PlayerNote</c>-based list). The
/// mark exempts the name check for that type or member only. It never exempts <see cref="NotForPlayerProjectionAttribute"/>, the forbidden type list
/// or the <see cref="History{T}"/> ban, so detection of engine-provided metadata is unchanged.
/// </para>
/// </summary>
public class PlayerProjectionSafetyTests
{
    /// <summary>The Player-visible types: every projection, the command result that goes to the UI, and what it contains.</summary>
    private static readonly Type[] Roots =
    [
        typeof(JournalView),
        typeof(JournalRecordEntry),
        typeof(JournalNoteEntry),
        typeof(ViewerContext),
        typeof(CommandResult),
        typeof(DomainEvent),
        typeof(CommandOutput),
        typeof(PlayerMessage),
        // task 2.23: what the Player sees of the Police_Archive (a search result and an opened document) must reach no internal metadata, availability rule, relevance or lock
        typeof(ArchiveSearchResult),
        typeof(ArchiveHit),
        typeof(ArchiveDocument),
    ];

    /// <summary>Types and members that name internal metadata and must never be Player-visible (contracts 3.8, 3.9a).</summary>
    private static readonly string[] ForbiddenTypeNames =
    [
        "PniEntry", "WorldView", "WorldViewResult", "ContentLock", "GenerationRelevance", "RelevanceLevel", "RelevanceDeclaration",
        "WorldFacts", "StatementLog", "Statement", "AssertionMode", "Source", "InvestigationState", "ContraryTo", "KnowledgeExemption",
        // R10.7: provenance, protected status and true involvement of a person are never Player-visible.
        "PersonProfile", "PersonProvenance", "CaseInvolvement", "InvolvementRole", "HistoricalPresence",
        // Task 2.28: the scenario rules of the Case_Evaluator and the locked solution are protected data.
        "ScenarioRules", "EvidenceItem", "EvidenceRelation", "CounterEvidenceRule", "SolutionStore", "Solution", "CaseEvaluationAccess",
    ];

    private static readonly Regex ForbiddenMemberName = new(
        "relevan|ranking|score|percent|decisive|crucial|importan|priority|suspect|(?<!re)solution|completion|contrary|exemption|isLie|isTrue",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex ForbiddenGeneric = new("^(History|Dated)`1$", RegexOptions.CultureInvariant);

    private static bool IsOurs(Type t) => t.Assembly.GetName().Name?.StartsWith("StadensFall.", StringComparison.Ordinal) == true;

    private static IEnumerable<MemberInfo> PublicMembers(Type t) =>
        t.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m is PropertyInfo or FieldInfo or MethodInfo { IsSpecialName: false } or EventInfo or ConstructorInfo);

    private static IEnumerable<Type> Referenced(MemberInfo member) => member switch
    {
        PropertyInfo p => Unwrap(p.PropertyType),
        FieldInfo f => Unwrap(f.FieldType),
        MethodInfo m => Unwrap(m.ReturnType).Concat(m.GetParameters().SelectMany(p => Unwrap(p.ParameterType))),
        ConstructorInfo c => c.GetParameters().SelectMany(p => Unwrap(p.ParameterType)),
        _ => [],
    };

    private static IEnumerable<Type> Unwrap(Type t)
    {
        if (t.HasElementType)
        {
            return Unwrap(t.GetElementType()!);
        }

        return t.IsGenericType ? new[] { t.GetGenericTypeDefinition() }.Concat(t.GetGenericArguments().SelectMany(Unwrap)) : [t];
    }

    /// <summary>Every type of our assemblies reachable from the roots through public members, nested types and subtypes.</summary>
    private static IReadOnlyCollection<Type> ReachableFrom(IEnumerable<Type> roots)
    {
        var seen = new HashSet<Type>();
        var queue = new Queue<Type>(roots);
        while (queue.Count > 0)
        {
            var type = queue.Dequeue();
            if (!seen.Add(type))
            {
                continue;
            }

            if (!IsOurs(type) && !type.IsGenericTypeDefinition)
            {
                continue;
            }

            foreach (var next in PublicMembers(type).SelectMany(Referenced).Concat(type.GetNestedTypes(BindingFlags.Public)))
            {
                queue.Enqueue(next);
            }

            if (IsOurs(type))
            {
                foreach (var sub in type.Assembly.GetTypes().Where(t => t.IsPublic || t.IsNestedPublic).Where(t => t != type && type.IsAssignableFrom(t)))
                {
                    queue.Enqueue(sub);
                }
            }
        }

        return seen;
    }

    private static bool IsMarked(MemberInfo member) => member.GetCustomAttribute<NotForPlayerProjectionAttribute>() is not null;

    private static bool IsPlayerAuthored(MemberInfo member) => member.GetCustomAttribute<PlayerAuthoredContentAttribute>() is not null;

    /// <summary>True when the name matches a forbidden pattern and the declaration is not explicitly marked as Player-authored or authorised content.</summary>
    private static bool ForbiddenName(MemberInfo member) => ForbiddenMemberName.IsMatch(member.Name) && !IsPlayerAuthored(member);

    private static IEnumerable<string> Violations(IEnumerable<Type> types)
    {
        foreach (var type in types)
        {
            var name = type.Name;
            if (ForbiddenGeneric.IsMatch(name))
            {
                yield return $"{type.FullName}: scheduled-history types must not be reachable";
            }

            if (!IsOurs(type))
            {
                continue;
            }

            if (IsMarked(type) || ForbiddenTypeNames.Contains(name) || ForbiddenName(type))
            {
                yield return $"{type.FullName}: internal-only or forbidden type";
            }

            foreach (var member in PublicMembers(type))
            {
                if (IsMarked(member) || ForbiddenName(member))
                {
                    yield return $"{type.FullName}.{member.Name}: internal-only or forbidden member";
                }
            }
        }
    }

    [Fact]
    public void No_player_visible_type_reaches_internal_metadata_relevance_or_scheduled_history()
    {
        var reachable = ReachableFrom(Roots);

        // The graph must really have been walked: it contains the projection types and the identifiers below them.
        Assert.Contains(typeof(JournalRecordEntry), reachable);
        Assert.Contains(typeof(RecordId), reachable);
        Assert.Contains(typeof(DomainEvent.RecordAcquired), reachable);
        Assert.Contains(typeof(CommandOutput.SourceReading), reachable);

        // Task 2.28: what the Player sees of an evaluated submission is a closed category and authored note text. Nothing of the scenario rules, the solution store or the outcome kind.
        Assert.Contains(typeof(CommandOutput.CaseFeedback), reachable);
        Assert.Contains(typeof(DomainEvent.CaseSubmitted), reachable);
        Assert.Contains(typeof(FeedbackMeaning), reachable);
        Assert.Contains(typeof(NoteTextRef), reachable);
        Assert.DoesNotContain(typeof(ScenarioRules), reachable);
        Assert.DoesNotContain(typeof(EvidenceItem), reachable);
        Assert.DoesNotContain(typeof(SolutionStore), reachable);
        Assert.DoesNotContain(typeof(Solution), reachable);
        Assert.DoesNotContain(typeof(SolutionReveal), reachable);
        Assert.DoesNotContain(typeof(Submission), reachable);
        Assert.DoesNotContain(typeof(OutcomeKind), reachable);

        Assert.Empty(Violations(reachable));
    }

    /// <summary>
    /// Task 2.28: the scenario-rule model of the Case_Evaluator is protected data. Every public type of <c>StadensFall.Core.Evaluation</c> is marked
    /// <see cref="NotForPlayerProjectionAttribute"/> except the closed list of what is deliberately player-visible or is the evaluator and its input and result: the feedback meaning, the
    /// authorised reveal of the solution after success, the submission (selected record identifiers only), and the evaluator contract.
    /// </summary>
    [Fact]
    public void The_scenario_rule_types_of_the_case_evaluator_are_marked_and_only_the_closed_list_is_not()
    {
        var unmarkedAllowed = new HashSet<string>(StringComparer.Ordinal)
        {
            nameof(Submission), nameof(OutcomeKind), nameof(FeedbackCategory), nameof(FeedbackNoteText), nameof(FeedbackMeaning), nameof(NoteTextRef),
            nameof(EvaluationOutcome), nameof(ICaseEvaluator), nameof(CaseEvaluator), nameof(SolutionReveal), nameof(EvidenceStrength), nameof(CounterEffect),
        };
        var types = typeof(CoreMarker).Assembly.GetTypes()
            .Where(t => t.Namespace == "StadensFall.Core.Evaluation" && (t.IsPublic || t.IsNestedPublic))
            .Where(t => !t.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false))
            .ToList();
        Assert.True(types.Count > 20);
        var unmarked = types.Where(t => !IsMarked(t)).Select(t => t.Name).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(unmarkedAllowed.Order(StringComparer.Ordinal), unmarked);

        // No member of the evaluation types is named like hidden relevance or score metadata, other than what the closed lists above describe.
        var memberNames = types.SelectMany(t => PublicMembers(t).Select(m => $"{t.Name}.{m.Name}")).ToList();
        Assert.DoesNotContain(memberNames, n => Regex.IsMatch(n, "relevan|ranking|score|percent|decisive|crucial|importan|priority", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
    }

    [Fact]
    public void The_detector_flags_forbidden_members_types_and_scheduled_history()
    {
        Assert.NotEmpty(Violations(ReachableFrom([typeof(LeakyView)])));
        Assert.NotEmpty(Violations(ReachableFrom([typeof(HistoryLeak)])));
        Assert.NotEmpty(Violations(ReachableFrom([typeof(PniLeak)])));
        Assert.NotEmpty(Violations(ReachableFrom([typeof(MarkedLeak)])));
        Assert.NotEmpty(Violations(ReachableFrom([typeof(EngineList)])));
        Assert.NotEmpty(Violations(ReachableFrom([typeof(MarkedYetInternal)])));
    }

    /// <summary>
    /// A Player-created suspect list is allowed through the explicit mark, while an engine-provided suspect label with the same name is still flagged.
    /// The exemption never covers <see cref="NotForPlayerProjectionAttribute"/> members.
    /// </summary>
    [Fact]
    public void An_explicitly_marked_player_authored_member_is_allowed_and_an_unmarked_one_is_not()
    {
        Assert.Empty(Violations(ReachableFrom([typeof(PlayerList)])));
        Assert.NotEmpty(Violations(ReachableFrom([typeof(EngineList)])));
    }

    private sealed record LeakyView(string Text, int RelevanceScore);

    private sealed record PlayerList([property: PlayerAuthoredContent] IReadOnlyList<string> SuspectNotes);

    private sealed record EngineList(IReadOnlyList<string> SuspectNotes);

    private sealed record MarkedYetInternal([property: PlayerAuthoredContent, NotForPlayerProjection] string SuspectNote);

    private sealed record HistoryLeak(History<string> Values);

    private sealed record PniLeak(PniEntry Entry);

    private sealed record MarkedLeak(Source Source);

    /// <summary>No type or member of the command and query boundary, or of the investigation layer, carries a relevance flag, ranking or score (R7.1, R26.5, R27.5).</summary>
    [Fact]
    public void The_boundary_and_investigation_types_have_no_relevance_flag_ranking_or_score()
    {
        var boundary = new[] { typeof(GameSession).Assembly, typeof(CoreMarker).Assembly }
            .SelectMany(a => a.GetTypes())
            .Where(t => t.Namespace is "StadensFall.Application.Commands" or "StadensFall.Application.Queries" or "StadensFall.Core.Investigation")
            .Where(t => !t.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false))
            .ToList();
        Assert.True(boundary.Count > 20);

        // The two player-facing evaluation types that the boundary hands out or takes in (Owner decision 5 of 2026-12-30) are scanned as well, with the reviewed exceptions below.
        var scanned = boundary.Concat([typeof(Submission), typeof(SolutionReveal)]).ToList();
        var names = scanned.SelectMany(t => PublicMembers(t).Select(m => $"{t.Name}.{m.Name}").Prepend(t.Name)).ToList();

        bool Allowed(string name) => ReviewedBoundaryExceptions.Keys.Any(e => name == e || name.StartsWith(e + ".", StringComparison.Ordinal));

        Assert.DoesNotContain(names, n => ForbiddenMemberName.IsMatch(n) && !Allowed(n));

        // Every reviewed exception is real and is really needed, so a stale or widened entry fails here.
        foreach (var exception in ReviewedBoundaryExceptions.Keys)
        {
            Assert.Contains(names, n => ForbiddenMemberName.IsMatch(n) && (n == exception || n.StartsWith(exception + ".", StringComparison.Ordinal)));
        }
    }

    /// <summary>
    /// The reviewed exceptions to the forbidden-name scan of the command boundary (Owner decision 5 of 2026-12-30). Each entry names exactly one legitimate player-facing concept
    /// and its reason. An entry that names a type covers that type and its members only. None of them exempts <see cref="NotForPlayerProjectionAttribute"/>, the forbidden type list,
    /// the reachability checks of the projection roots or the locking of the solution before a successful submission.
    /// </summary>
    private static readonly Dictionary<string, string> ReviewedBoundaryExceptions = new(StringComparer.Ordinal)
    {
        ["Submission.SuspectIds"] = "The Player selects the suspect of a submission to the prosecutor (R31.1). It is player-created input, carries identifiers only and reveals nothing about the case.",
        ["GameSession.ViewSolution"] = "The voluntary viewing of the solution after a successful investigation (R32.3). Returns null in every other state (see the solution-lock tests).",
        ["SolutionReveal"] = "The one deliberate, authorised disclosure of the solution after success. It is returned only by GameSession.ViewSolution and is reachable from no projection root.",
    };

    /// <summary>
    /// The internal types of Owner decision 2026-12-28 are marked. PNI metadata (<c>ContraryTo</c>, <c>KnowledgeExemption</c>) is inside the marked <c>PniEntry</c>,
    /// the generation relevance classes are marked, and so are the world view and the content lock (contracts 3.8, 3.9a, 14).
    /// </summary>
    [Fact]
    public void The_internal_only_types_are_marked_not_for_player_projection()
    {
        Assert.True(IsMarked(typeof(PniEntry)));
        Assert.NotNull(typeof(PniEntry).GetProperty(nameof(PniEntry.ContraryTo)));
        Assert.NotNull(typeof(PniEntry).GetProperty(nameof(PniEntry.KnowledgeExemption)));
        Assert.True(IsMarked(typeof(WorldView)));
        Assert.True(IsMarked(typeof(WorldViewResult)));
        Assert.True(IsMarked(typeof(ContentLock)));
        Assert.True(IsMarked(typeof(Source)));

        var relevanceTypes = typeof(StadensFall.Content.Validation.Semantics.GenerationRelevance).Assembly.GetTypes()
            .Where(t => t.Name is "GenerationRelevance" or "RelevanceLevel" or "RelevanceDeclaration")
            .ToList();
        Assert.Equal(3, relevanceTypes.Count);
        Assert.All(relevanceTypes, t => Assert.True(IsMarked(t), t.FullName));
    }

    /// <summary>Any public type of the domain layer (Core) whose name or member mentions relevance is internal-only: marked itself, or nested in a marked type, or a member marked.</summary>
    [Fact]
    public void Every_relevance_named_type_or_member_of_the_domain_layer_is_marked_internal()
    {
        var relevance = new Regex("relevan", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var unmarked = new List<string>();
        foreach (var type in typeof(CoreMarker).Assembly.GetTypes().Where(t => t.IsPublic || t.IsNestedPublic))
        {
            var typeMarked = IsMarked(type) || (type.DeclaringType is { } outer && IsMarked(outer));
            if (relevance.IsMatch(type.Name) && !typeMarked)
            {
                unmarked.Add(type.FullName!);
            }

            foreach (var member in PublicMembers(type).Where(m => relevance.IsMatch(m.Name)))
            {
                if (!typeMarked && !IsMarked(member))
                {
                    unmarked.Add($"{type.FullName}.{member.Name}");
                }
            }
        }

        Assert.Empty(unmarked);
    }
}
