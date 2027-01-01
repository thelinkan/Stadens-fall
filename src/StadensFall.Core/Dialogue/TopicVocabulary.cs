using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Core.Dialogue;

// Topic matching (task 3.6 [M02-W03], Owner decision 2026-12-31: a combination of authored Swedish terms (A), referent narrowing (B) and suggested questions (D)).
//
// WHAT IT IS. A deterministic, engine-side rule that maps one validated QUESTION UNIT to at most one topic of the interviewee: no model, no clock, no random choice. Topics are reusable
// definitions (a proposition with Swedish terms and aliases and optional referents), never a per-person question list.
//
// WHAT IT IS NOT. Matching a topic is NOT disclosure authorisation. A matched topic only says which topic the planner then decides (ResponsePlanner.PlanTopic): the entries, the conditions
// and the withholding rules apply exactly as before. A match never makes anything answerable.
//
// WHAT NEVER LEAVES THE ENGINE. The vocabulary of protected propositions and the candidate set are internal. They are inputs of THIS class only. The interpretation context of task 3.5
// (InterpretationContext, the proposal types and the validator) has no member of these types (a reflection test checks it), so the interpretation model never sees a topic, a term, a
// referent list or a menu. The matcher reads the unit AFTER validation, so it works on the Player's own words and the referents that the engine itself resolved. A failed match and an
// ambiguous match both give NO selection, and a unit without a selection gets the same neutral NoContent(TopicNotIdentified) as any other unmatched question, so neither reveals a hidden
// entity or the existence of a topic.
//
// THE CANDIDATES. The topics of the interviewee itself (every topic of its narrative entries, and every proposition it knows or believes) plus the PUBLIC topics of the vocabulary. A
// protected topic that the interviewee has no entry for and holds nothing about is never a candidate, so asking about it behaves exactly like asking about anything unknown.
//
// THE RULE (provisional values are named and documented; the 3.17 corpus run measures paraphrase coverage and may change them with Owner approval).
//   1. Words. The unit's span is split into words and each word is normalised (SwedishText.Normalise): lower case (invariant), Unicode composition, and diacritics folded EXCEPT the Swedish
//      letters å, ä and ö, which are different letters ("får" and "far" are different words).
//   2. Terms. A term is one or more words. A term is MATCHED when every one of its words is matched by some word of the unit (any order, so "gula huset" matches "huset, det gula").
//      A word matches a term word when they are equal after normalisation, or when one is the other plus an inflectional ending from the closed ENDING set (SwedishText.Endings), with a
//      shared stem of at least three letters, or when a term word that ends in a or e is matched on its stem plus an ending ("flicka" matches "flickan", "flickor"; "kvitto" is matched
//      by "kvitton" through the ending "n"). Compounds are NOT split ("båthus" does not match "hus"): an author lists a compound as its own term.
//   3. Score. The score of a candidate topic is the number of distinct unit words that its matched terms cover. A candidate has to score at least 1 (MinimumCoverage).
//   4. Referent narrowing. A topic may list referents (entities). If at least one scoring candidate lists a referent that the unit resolved, only the candidates that do are kept.
//      A resolved referent alone never selects a topic (it only narrows candidates that already matched words).
//   5. Ambiguity. The best score has to beat the second best by AmbiguityMargin (1). Otherwise the unit is ambiguous and nothing is selected.
//   6. Suggested question. A suggested question may carry its topic explicitly (FromSuggestedQuestion). The topic is checked against the same candidate set and is then selected without
//      matching.
//
// MODEL ASSISTANCE. None is used. If 3.17 shows that paraphrase coverage needs it, the model may only PROPOSE words copied from the Player's text, validated like the mentions of 3.5, and
// the engine matches them against the terms. It never sees protected topics or their terms. Only genuinely Player-safe vocabulary (terms of public topics the Player has already met) may
// ever be shown to it, and that needs a further Owner decision.

/// <summary>Normalisation and word matching of Swedish text for the topic matcher.</summary>
public static class SwedishText
{
    /// <summary>The closed set of inflectional endings that the matcher accepts after a stem: definite and plural forms and the genitive (Swedish, provisional).</summary>
    public static IReadOnlySet<string> Endings { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "a", "e", "n", "t", "s", "en", "et", "na", "ar", "er", "or", "an", "as", "es", "ns", "ens", "ets", "arna", "erna", "orna", "arnas", "ernas", "ornas",
    };

    private const int MinimumStem = 3;

    /// <summary>
    /// Lower case (invariant), canonical composition, and every diacritic folded away except the Swedish letters å, ä and ö (decision: they are letters of their own).
    /// A character that is not a letter or a digit becomes a space.
    /// </summary>
    public static string Normalise(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var composed = text.Normalize(NormalizationForm.FormC).ToLowerInvariant();
        var builder = new StringBuilder(composed.Length);
        foreach (var c in composed)
        {
            if (c is 'å' or 'ä' or 'ö')
            {
                builder.Append(c);
                continue;
            }

            if (!char.IsLetterOrDigit(c))
            {
                builder.Append(' ');
                continue;
            }

            foreach (var d in c.ToString().Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(d) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(d);
                }
            }
        }

        return builder.ToString();
    }

    /// <summary>The normalised words of a text, in order.</summary>
    public static ImmutableArray<string> Words(string text) =>
        [.. Normalise(text).Split(' ', StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>True when a normalised word of the Player's text matches one normalised word of a term (rule 2).</summary>
    public static bool WordMatches(string word, string termWord)
    {
        ArgumentNullException.ThrowIfNull(word);
        ArgumentNullException.ThrowIfNull(termWord);
        if (word.Length == 0 || termWord.Length == 0)
        {
            return false;
        }

        if (string.Equals(word, termWord, StringComparison.Ordinal))
        {
            return true;
        }

        if (Extends(word, termWord) || Extends(termWord, word))
        {
            return true;
        }

        // A term in a vowel ending is matched on its stem: "flicka" gives the stem "flick".
        if (termWord.Length > MinimumStem && termWord[^1] is 'a' or 'e')
        {
            var stem = termWord[..^1];
            return stem.Length >= MinimumStem && Extends(word, stem);
        }

        return false;
    }

    private static bool Extends(string longer, string stem) =>
        stem.Length >= MinimumStem && longer.Length > stem.Length && longer.StartsWith(stem, StringComparison.Ordinal) && Endings.Contains(longer[stem.Length..]);
}

/// <summary>
/// A reusable topic: a proposition with the Swedish words that name it and the entities it concerns (contracts 3.13). Terms and aliases are one set. The definition says what the topic is
/// called and nothing about who may say anything about it.
/// </summary>
[NotForPlayerProjection]
public sealed record TopicDefinition
{
    public TopicDefinition(PropositionId topic, IEnumerable<string> terms, IEnumerable<EntityId>? referents = null, bool isProtected = false)
    {
        ArgumentNullException.ThrowIfNull(topic);
        ArgumentNullException.ThrowIfNull(terms);
        Topic = topic;
        var list = new List<ImmutableArray<string>>();
        foreach (var term in terms)
        {
            var words = SwedishText.Words(term);
            if (words.IsEmpty)
            {
                throw new ArgumentException("A topic term has at least one word.", nameof(terms));
            }

            list.Add(words);
        }

        TermWords = [.. list];
        Referents = [.. (referents ?? []).Distinct()];
        IsProtected = isProtected;
    }

    public PropositionId Topic { get; }

    /// <summary>The words of every term and alias, normalised. One entry per term.</summary>
    public ImmutableArray<ImmutableArray<string>> TermWords { get; }

    public ImmutableArray<EntityId> Referents { get; }

    /// <summary>True for a protected proposition: the topic is a candidate only for an interviewee that has an entry or a holding for it.</summary>
    public bool IsProtected { get; }
}

/// <summary>The topic definitions of the loaded content. Internal: never part of an interpretation context, a prompt or a Player projection.</summary>
[NotForPlayerProjection]
public sealed class TopicVocabulary
{
    private readonly Dictionary<PropositionId, TopicDefinition> _definitions = [];

    public IEnumerable<TopicDefinition> Definitions => _definitions.Values;

    /// <summary>Adds a definition. Returns false and adds nothing when the topic is already defined.</summary>
    public bool Add(TopicDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return _definitions.TryAdd(definition.Topic, definition);
    }

    public TopicDefinition? Find(PropositionId topic)
    {
        ArgumentNullException.ThrowIfNull(topic);
        return _definitions.GetValueOrDefault(topic);
    }
}

/// <summary>How the matcher came out for one unit. Internal: only a selection ever leaves it, and the Player cannot tell these apart.</summary>
public enum TopicMatchOutcome
{
    /// <summary>One topic was selected.</summary>
    Selected,

    /// <summary>No candidate scored.</summary>
    NotMatched,

    /// <summary>Several candidates remained within the ambiguity margin.</summary>
    Ambiguous,

    /// <summary>The unit is not a question that can be matched (a claim, a remark or a unit that needs clarification).</summary>
    NotApplicable,
}

/// <summary>Developer diagnostic of one unit. Never Player-facing: it can name hidden topics.</summary>
[NotForPlayerProjection]
public sealed record TopicMatchDiagnostic(int UnitIndex, TopicMatchOutcome Outcome, ImmutableArray<PropositionId> Remaining);

/// <summary>The selections of the matcher and its developer diagnostics.</summary>
[NotForPlayerProjection]
public sealed record TopicMatchResult(ImmutableArray<TopicSelection> Selections, ImmutableArray<TopicMatchDiagnostic> Diagnostics);

/// <summary>Maps validated question units to topics of the interviewee (see the rule at the top of this file).</summary>
public static class TopicMatcher
{
    /// <summary>The best score has to beat the second best by this much (provisional).</summary>
    public const int AmbiguityMargin = 1;

    /// <summary>A candidate has to cover at least this many words (provisional).</summary>
    public const int MinimumCoverage = 1;

    public static TopicMatchResult Match(IntervieweeHoldings holdings, TopicVocabulary vocabulary, ValidatedInterpretation interpretation)
    {
        ArgumentNullException.ThrowIfNull(holdings);
        ArgumentNullException.ThrowIfNull(vocabulary);
        ArgumentNullException.ThrowIfNull(interpretation);
        var selections = new List<TopicSelection>();
        var diagnostics = new List<TopicMatchDiagnostic>();
        foreach (var unit in interpretation.Units)
        {
            var (outcome, topic, remaining) = MatchUnit(holdings, vocabulary, unit);
            if (outcome == TopicMatchOutcome.Selected)
            {
                selections.Add(new TopicSelection(unit.Index, topic!));
            }

            diagnostics.Add(new TopicMatchDiagnostic(unit.Index, outcome, remaining));
        }

        return new TopicMatchResult([.. selections], [.. diagnostics]);
    }

    /// <summary>
    /// A suggested question that carries its topic (Owner decision, D). The topic is selected only when it is a candidate of this interviewee, so a suggested question can never reach a
    /// protected topic that the interviewee has nothing for. Returns null otherwise, which behaves like an unmatched question.
    /// </summary>
    public static TopicSelection? FromSuggestedQuestion(IntervieweeHoldings holdings, TopicVocabulary vocabulary, int unitIndex, PropositionId topic)
    {
        ArgumentNullException.ThrowIfNull(holdings);
        ArgumentNullException.ThrowIfNull(vocabulary);
        ArgumentNullException.ThrowIfNull(topic);
        return Candidates(holdings, vocabulary).Contains(topic) ? new TopicSelection(unitIndex, topic) : null;
    }

    /// <summary>The topics that may be matched for this interviewee: its own topics and the public topics of the vocabulary.</summary>
    public static IReadOnlySet<PropositionId> Candidates(IntervieweeHoldings holdings, TopicVocabulary vocabulary)
    {
        var result = new HashSet<PropositionId>();
        foreach (var entry in holdings.Narratives.For(holdings.Person))
        {
            result.Add(entry.Topic);
        }

        foreach (var known in holdings.Knowledge.Entries)
        {
            result.Add(known.Information.Content.Proposition);
        }

        foreach (var belief in holdings.Beliefs.Entries)
        {
            result.Add(belief.Information.Content.Proposition);
        }

        foreach (var definition in vocabulary.Definitions.Where(d => !d.IsProtected && !holdings.IsProtected(d.Topic)))
        {
            result.Add(definition.Topic);
        }

        return result;
    }

    private static (TopicMatchOutcome Outcome, PropositionId? Topic, ImmutableArray<PropositionId> Remaining) MatchUnit(IntervieweeHoldings holdings, TopicVocabulary vocabulary, QuestionUnit unit)
    {
        if (unit.Intent != UnitIntent.Question || unit.Clarification is not null)
        {
            return (TopicMatchOutcome.NotApplicable, null, []);
        }

        var words = SwedishText.Words(unit.Span);
        var candidates = Candidates(holdings, vocabulary);
        var scored = new List<(TopicDefinition Definition, int Score)>();
        foreach (var topic in candidates.OrderBy(t => t.ToString(), StringComparer.Ordinal))
        {
            if (vocabulary.Find(topic) is { } definition && Coverage(definition, words) is var score && score >= MinimumCoverage)
            {
                scored.Add((definition, score));
            }
        }

        if (scored.Count == 0)
        {
            return (TopicMatchOutcome.NotMatched, null, []);
        }

        var referents = unit.ResolvedReferents.Select(EntityOf).Where(e => e is not null).Select(e => e!).ToHashSet();
        if (scored.Any(s => s.Definition.Referents.Any(referents.Contains)))
        {
            scored = [.. scored.Where(s => s.Definition.Referents.Any(referents.Contains))];
        }

        var ordered = scored.OrderByDescending(s => s.Score).ToArray();
        var remaining = ordered.Select(s => s.Definition.Topic).ToImmutableArray();
        if (ordered.Length > 1 && ordered[0].Score - ordered[1].Score < AmbiguityMargin)
        {
            return (TopicMatchOutcome.Ambiguous, null, remaining);
        }

        return (TopicMatchOutcome.Selected, ordered[0].Definition.Topic, remaining);
    }

    private static int Coverage(TopicDefinition definition, ImmutableArray<string> words)
    {
        var covered = new HashSet<int>();
        foreach (var term in definition.TermWords)
        {
            var hits = new List<int>();
            var allMatched = true;
            foreach (var termWord in term)
            {
                var matches = Enumerable.Range(0, words.Length).Where(i => SwedishText.WordMatches(words[i], termWord)).ToArray();
                if (matches.Length == 0)
                {
                    allMatched = false;
                    break;
                }

                hits.AddRange(matches);
            }

            if (allMatched)
            {
                covered.UnionWith(hits);
            }
        }

        return covered.Count;
    }

    private static EntityId? EntityOf(Referent referent) => referent switch
    {
        Referent.OfPerson p => p.Person.Target,
        Referent.OfPlace p => p.Id,
        Referent.OfThing t => t.Id,
        _ => null,
    };
}
