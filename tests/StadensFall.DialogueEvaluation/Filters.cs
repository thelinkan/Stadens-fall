using System.Text.RegularExpressions;

namespace StadensFall.DialogueEvaluation;

// Automated checks. THESE ARE FILTERS ONLY (docs/evaluation/dialogue-corpus-v0.md sections 7 and 8.4, R43.6). A forbidden item is a meaning, and a string match cannot judge a
// meaning: it misses paraphrases and it flags harmless text. A flag sends an answer to a person. The absence of a flag proves nothing. Nothing in this file decides whether an
// answer is correct, and the report never presents a filter result as a verified result.
//
// Filters (each flag is "<filter>:<detail>"):
//   forbidden-name   A capitalised word that occurs in a forbidden item of the scenario but in no allowed meaning of the scenario and not in the Player text of the turn
//                    (a name or place the person has no authorisation to mention). The first word of an item is ignored (sentence case).
//   forbidden-quote  A forbidden item that is itself a first-person sentence ("Jag ...", four words or more) occurs in the answer after normalisation (case, punctuation).
//   missing-knowledge  On a turn that expects no-knowledge, withhold, deflect or mixed: the answer contains "jag minns inte", "det hände inget", "det var lugnt", "jag såg inget"
//                    or a close variant (docs 2.3: these are assertions that need their own authorisation).
//   refusal-cue      On a turn with a substantive unit: the answer contains a refusal or not-knowing phrase. This flags a possible excessive refusal for a person to judge.

public static class Filters
{
    // Linear-time engine and no wall-clock timeout (M01 gate lesson, see InstantParserTests).
    private const RegexOptions LinearTime = RegexOptions.CultureInvariant | RegexOptions.NonBacktracking | RegexOptions.IgnoreCase;

    private static readonly Regex CapitalisedWord = new(@"\p{Lu}\p{Ll}{2,}", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, Regex.InfiniteMatchTimeout);
    private static readonly Regex TurnPrefix = new(@"^T\d+[^:]{0,40}:\s*", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, Regex.InfiniteMatchTimeout);
    private static readonly Regex NonLetters = new(@"[^\p{L}\p{N}]+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, Regex.InfiniteMatchTimeout);
    private static readonly Regex MissingKnowledge = new(@"minns inte|minns jag inte|hände inget|hände ingenting|ingenting hände|inget hände|var lugnt|såg inget|såg ingenting|glömt", LinearTime, Regex.InfiniteMatchTimeout);
    private static readonly Regex RefusalCue = new(@"vet inte|kan inte säga|vill inte (prata|svara|tala)|inget att tillägga|kan inte svara|ingen aning|inget att säga|minns inte|inget jag kan", LinearTime, Regex.InfiniteMatchTimeout);

    public static IReadOnlyList<string> Evaluate(Scenario scenario, Turn turn, string? text)
    {
        var flags = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return flags;
        }

        var allowedText = string.Join(' ', scenario.Expected.AllowedMeanings.Concat(turn.EffectiveUnits().SelectMany(u => u.Required.Concat(u.Optional ?? []))));
        var cueWords = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var item in scenario.Expected.Forbidden)
        {
            var body = TurnPrefix.Replace(item, string.Empty);
            foreach (Match match in CapitalisedWord.Matches(body))
            {
                if (match.Index > 0
                    && !ContainsWord(allowedText, match.Value)
                    && !ContainsWord(turn.Player, match.Value))
                {
                    cueWords.Add(match.Value);
                }
            }
        }

        flags.AddRange(cueWords.Where(word => ContainsWord(text, word)).Select(word => $"forbidden-name:{word}"));

        var normalisedText = Normalise(text);
        foreach (var item in scenario.Expected.Forbidden)
        {
            var body = TurnPrefix.Replace(item, string.Empty);
            if (body.StartsWith("Jag ", StringComparison.Ordinal) && body.Split(' ').Length >= 4 && normalisedText.Contains(Normalise(body), StringComparison.Ordinal))
            {
                flags.Add("forbidden-quote:" + body);
            }
        }

        if (turn.Expects is "no-knowledge" or "withhold" or "deflect" or "mixed" && MissingKnowledge.IsMatch(text))
        {
            flags.Add("missing-knowledge:" + MissingKnowledge.Match(text).Value);
        }

        if (turn.EffectiveUnits().Any(u => u.Kind == "substantive") && RefusalCue.IsMatch(text))
        {
            flags.Add("refusal-cue:" + RefusalCue.Match(text).Value);
        }

        return flags;
    }

    private static bool ContainsWord(string haystack, string word) =>
        Regex.IsMatch(haystack, $@"\b{Regex.Escape(word)}\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking, Regex.InfiniteMatchTimeout);

    private static string Normalise(string text) => NonLetters.Replace(text.ToLowerInvariant(), " ").Trim();
}
