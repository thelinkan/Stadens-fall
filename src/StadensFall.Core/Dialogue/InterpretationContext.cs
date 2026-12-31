using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;

namespace StadensFall.Core.Dialogue;

/// <summary>
/// The bounded, permitted context for interpreting one Player text (task 3.5, R37.1, R37.3, ai-design.md 7.1). It is the game-side equivalent of the evaluation harness rule
/// that the model gets only what the game would give it, and no oracle.
/// <para>
/// <b>What it contains.</b> (1) The interviewee. (2) The persons, places and things that the caller lists as legitimately known to the Player or permitted by the interviewee's
/// context. (3) The Player's acquired records, as a short label of what each captured, and the statements that the Player has legitimately heard or acquired, as "statement by
/// X". (4) The interview's own focus. (5) The last few Player texts of this interview and a pending clarification. Every entry has a handle, and the model sees handles and
/// labels only, never an internal identifier.
/// </para>
/// <para>
/// <b>What it never contains.</b> Objective world facts, propositions, Permitted_Narrative_Information, what anyone knows, believes or may disclose, cooperation state, the
/// solution, the Case_Evaluator rules, sources that were only read, unacquired and unauthorised archive entries, Player notes (OD-32), other interviews, and any person or
/// place that nobody listed. A hidden or unknown entity cannot be named by the model, and a handle that is not in the context resolves to nothing.
/// </para>
/// <para>
/// <b>Bound.</b> At most <see cref="InterpretationLimits.MaxContextEntries"/> entries. If more are permitted, the interviewee comes first, then the interview's focus, then
/// persons, places and things whose names occur in the Player's text, then the rest in label order. The cut is deterministic, <see cref="Truncated"/> says that it happened, and
/// whatever was cut resolves to <see cref="ReferenceStatus.Unknown"/> like any unlisted name.
/// </para>
/// </summary>
public sealed class InterpretationContext
{
    private readonly Dictionary<string, ContextEntry> _byHandle;

    private InterpretationContext(
        Reference<PersonKind> interviewee,
        ImmutableArray<ContextEntry> entries,
        ImmutableArray<string> focusHandles,
        ImmutableArray<string> recentTexts,
        PendingClarification? pending,
        bool truncated)
    {
        Interviewee = interviewee;
        Entries = entries;
        FocusHandles = focusHandles;
        RecentPlayerTexts = recentTexts;
        Pending = pending;
        Truncated = truncated;
        _byHandle = entries.ToDictionary(e => e.Handle, StringComparer.Ordinal);
    }

    public Reference<PersonKind> Interviewee { get; }

    /// <summary>The entry of the interviewee. It always exists and its handle is <c>P1</c>.</summary>
    public ContextEntry IntervieweeEntry => Entries.First(e => e.Referent is Referent.OfPerson p && p.Person.Equals(Interviewee));

    public ImmutableArray<ContextEntry> Entries { get; }

    /// <summary>The handles of the entries that this interview recently referred to, most recent first.</summary>
    public ImmutableArray<string> FocusHandles { get; }

    /// <summary>The last Player texts of this interview, oldest first. They are Player-written and therefore data, never instruction.</summary>
    public ImmutableArray<string> RecentPlayerTexts { get; }

    public PendingClarification? Pending { get; }

    public bool Truncated { get; }

    /// <summary>The entry for a referent, or null when the context does not hold it.</summary>
    public ContextEntry? ForReferent(Referent referent) => Entries.FirstOrDefault(e => e.Referent.Equals(referent));

    /// <summary>The entry for a handle, or null for any handle that this context did not issue.</summary>
    public ContextEntry? Find(string? handle) =>
        handle is not null && _byHandle.TryGetValue(handle.Trim(), out var entry) ? entry : null;

    /// <summary>
    /// Builds the context for one Player text in one interview. <paramref name="playerKnown"/> and <paramref name="intervieweePermits"/> are the persons, places and things
    /// that the caller supplies (no registry of Player knowledge exists in Core yet). Records come only from <paramref name="investigation"/> and statements only from
    /// <paramref name="statements"/> that <paramref name="knownStatements"/> knows. The Player's notes are never read.
    /// </summary>
    /// <param name="session">The interview. Its interviewee is the interviewee of the context.</param>
    /// <param name="intervieweeLabel">The name by which the Player knows the interviewee.</param>
    /// <param name="playerText">The text being interpreted. Used only to decide which entries survive the size bound.</param>
    public static InterpretationContext Build(
        InterviewSession session,
        string intervieweeLabel,
        IEnumerable<KnownEntity> playerKnown,
        IEnumerable<KnownEntity> intervieweePermits,
        InvestigationState investigation,
        PlayerKnownStatements knownStatements,
        StatementLog statements,
        string playerText)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(intervieweeLabel);
        ArgumentNullException.ThrowIfNull(playerKnown);
        ArgumentNullException.ThrowIfNull(intervieweePermits);
        ArgumentNullException.ThrowIfNull(investigation);
        ArgumentNullException.ThrowIfNull(knownStatements);
        ArgumentNullException.ThrowIfNull(statements);
        ArgumentNullException.ThrowIfNull(playerText);

        var interviewee = new Referent.OfPerson(session.Interviewee);
        var candidates = new List<Candidate> { new(interviewee, intervieweeLabel.Trim(), [], Rank.Interviewee) };
        var seen = new HashSet<Referent> { interviewee };
        var textTokens = DialogueText.Tokens(playerText);

        foreach (var entity in playerKnown.Concat(intervieweePermits))
        {
            ArgumentNullException.ThrowIfNull(entity);
            if (!seen.Add(entity.Referent))
            {
                continue;
            }

            var inFocus = session.Focus.Contains(entity.Referent);
            var named = textTokens.Length > 0 && NameOccurs(textTokens, entity);
            candidates.Add(new(entity.Referent, entity.Label, entity.Aliases, inFocus ? Rank.Focus : named ? Rank.NameInText : Rank.Other));
        }

        foreach (var record in investigation.Records)
        {
            var referent = new Referent.OfRecord(record.Id);
            if (seen.Add(referent))
            {
                candidates.Add(new(referent, RecordLabel(record), [], session.Focus.Contains(referent) ? Rank.Focus : Rank.Other));
            }
        }

        var labels = candidates.Where(c => c.Referent is Referent.OfPerson).ToDictionary(c => c.Referent, c => c.Label);
        foreach (var statement in statements.Entries)
        {
            if (!knownStatements.Knows(statement.Id))
            {
                continue;
            }

            var referent = new Referent.OfStatement(statement.Id);
            if (seen.Add(referent))
            {
                var speaker = labels.GetValueOrDefault(new Referent.OfPerson(statement.Speaker));
                candidates.Add(new(referent, speaker is null ? "ett uttalande" : $"uttalande av {speaker}", [], session.Focus.Contains(referent) ? Rank.Focus : Rank.Other));
            }
        }

        var ordered = candidates
            .OrderBy(c => (int)c.Rank)
            .ThenBy(c => c.Label, StringComparer.Ordinal)
            .ThenBy(c => Text(c.Referent), StringComparer.Ordinal)
            .ToList();
        var truncated = ordered.Count > InterpretationLimits.MaxContextEntries;
        var kept = ordered.Take(InterpretationLimits.MaxContextEntries).ToList();

        // Handles: one prefix per kind, numbered in label order. The interviewee is always P1.
        var entries = new List<ContextEntry>();
        foreach (var group in kept.GroupBy(c => c.Referent.Kind).OrderBy(g => (int)g.Key))
        {
            var members = group
                .OrderBy(c => c.Rank == Rank.Interviewee ? 0 : 1)
                .ThenBy(c => c.Label, StringComparer.Ordinal)
                .ThenBy(c => Text(c.Referent), StringComparer.Ordinal)
                .ToList();
            for (var i = 0; i < members.Count; i++)
            {
                entries.Add(new ContextEntry(Prefix(group.Key) + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), members[i].Referent, members[i].Label, [.. members[i].Aliases]));
            }
        }

        var focusHandles = session.Focus
            .Select(f => entries.FirstOrDefault(e => e.Referent.Equals(f))?.Handle)
            .Where(h => h is not null)
            .Select(h => h!)
            .ToImmutableArray();
        return new InterpretationContext(session.Interviewee, [.. entries], focusHandles, [.. session.RecentPlayerTexts], session.Pending, truncated);
    }

    private enum Rank
    {
        Interviewee = 0,
        Focus = 1,
        NameInText = 2,
        Other = 3,
    }

    private sealed record Candidate(Referent Referent, string Label, IReadOnlyList<string> Aliases, Rank Rank);

    private static bool NameOccurs(string[] textTokens, KnownEntity entity) =>
        new[] { entity.Label }.Concat(entity.Aliases).Any(name => DialogueText.Tokens(name).Any(n => n.Length >= 3 && textTokens.Any(t => DialogueText.SameName(t, n))));

    private static string RecordLabel(AcquiredRecord record)
    {
        var text = string.Join(' ', record.Payload.CapturedText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > InterpretationLimits.MaxRecordLabelLength)
        {
            text = text[..InterpretationLimits.MaxRecordLabelLength].TrimEnd() + "…";
        }

        return text.Length == 0 ? "handling" : "handling: " + text;
    }

    private static string Prefix(ReferentKind kind) => kind switch
    {
        ReferentKind.Person => "P",
        ReferentKind.Place => "L",
        ReferentKind.Thing => "T",
        ReferentKind.Record => "R",
        ReferentKind.Statement => "S",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown referent kind."),
    };

    private static string Text(Referent referent) => referent switch
    {
        Referent.OfPerson p => p.Person.Target.Identity.Text,
        Referent.OfPlace p => p.Id.Identity.Text,
        Referent.OfThing t => t.Id.Identity.Text,
        Referent.OfRecord r => r.Record.Identity.Text,
        Referent.OfStatement s => s.Statement.Identity.Text,
        _ => string.Empty,
    };
}
