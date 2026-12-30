using System.Reflection;
using System.Text.RegularExpressions;
using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Content;
using StadensFall.Core;
using StadensFall.Core.Archive;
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

        Assert.Empty(Violations(reachable));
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

        var offenders = boundary.SelectMany(t => PublicMembers(t).Select(m => $"{t.Name}.{m.Name}").Prepend(t.Name))
            .Where(n => ForbiddenMemberName.IsMatch(n))
            .ToList();
        Assert.Empty(offenders);
    }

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
