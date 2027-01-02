using System.Collections.Immutable;
using System.Text.RegularExpressions;
using StadensFall.Core.Information;

namespace StadensFall.Core.Dialogue;

// Semantic validation of a candidate answer (task 3.10 [M02-W04], R40.2, R40.3, R40.5, R40.9, R40.13; design.md section 9 item 5; ai-design 5.3 to 5.5).
//
// WHAT IT IS. A deterministic, lexical, fail-closed check that a candidate text (model wording, an authored fragment or a fixed neutral phrase) expresses the permitted meaning of ONE unit and
// nothing else. A schema-valid structured reply is never proof (R40.5): the validator reads the words. It takes no model, no clock, no cooperation value, no WorldFacts and no protected
// mapping. It reads only the shaped unit (the planned meaning, the optional elaboration that cooperation left in) and a small Player-safe context.
//
// HOW IT DECIDES (the constrained-wording reading, PROVISIONAL, see the tracker "Task 3.10" and the Owner questions).
//   1. The AUTHORISED RUNS of the unit are exact token runs: for an assertion meaning the authored required fragments (each must be present) and the shaped optional fragments (may be
//      present); for every other meaning the fixed neutral phrases of DeterministicWording (at least one must be present).
//   2. What is left of the candidate after the authorised runs are removed is the REMAINDER. The remainder may hold only function words (the glue list) and, for a meaning that asserts
//      nothing, the Player's own content words (to acknowledge the topic the Player introduced) and the interviewee's own name. Everything else is refused, classified as:
//      polarity (negation, yes/no), names, times, quantities, qualifiers (hedges and certainty words), assertion-mode cues (saw, heard, said, believe), a forbidden implication (forgetting,
//      ignorance, confirm or deny, hidden subject, a lie indicator) or an additional assertion (any other content word).
//   3. Internal markers (an identifier, a note marker) are refused anywhere.
// A word of polarity, name, time, quantity, qualifier or mode therefore passes only as part of an authorised run, which is exactly "the surface text expresses the authorised meaning,
// polarity and qualifiers without introducing an additional assertion" (R40.13). The strictness is the same for every unit: the contracts ask for stronger constraint for case-critical
// assertions than for routine background answers (R40.4), the exact mix is decided with the M02-GATE evidence (OD-07), and until then the strongest reading is used everywhere.
//
// WHAT IT CANNOT DO. It does not understand Swedish. A remainder made only of function words can still carry a shade that a human would see. The constrained runs keep that space small, and the
// real model is measured against the reviewed corpus at task 3.17. Property 18 is task 3.11.

/// <summary>The kind of a validation finding. Internal: a finding is a developer diagnostic and never Player text.</summary>
public enum FindingKind
{
    Empty,
    TooLong,
    InternalMarker,

    /// <summary>A required authored fragment (or, for a meaning that asserts nothing, every authorised phrase) is missing.</summary>
    RequiredMeaningMissing,

    /// <summary>A negation or yes/no word outside an authorised run.</summary>
    PolarityChanged,

    NameNotAuthorised,
    TimeNotAuthorised,
    QuantityNotAuthorised,

    /// <summary>A hedge or certainty word outside an authorised run.</summary>
    QualifierNotAuthorised,

    /// <summary>An observation, report or belief cue outside an authorised run.</summary>
    AssertionModeChanged,

    /// <summary>A phrase that implies forgetting, ignorance, confirmation or denial, a hidden subject or a lie.</summary>
    ForbiddenImplication,

    /// <summary>A content word that no authorised run carries.</summary>
    AdditionalAssertion,

    /// <summary>
    /// Material in the SENTENCE of an authorised run that changes its force (task 3.12, Owner decision 2027-01-01): a conditional, hypothetical, modal, interrogative or reported framing
    /// ("om", "ifall", "antag att", "hon sa att", a question mark), or any word that is not part of the run.
    /// </summary>
    AssertionForceChanged,
}

/// <summary>The independent rules of <see cref="SemanticValidator"/>. Each one can be removed from a validator, which is how the tests show that every rule is needed.</summary>
public enum ValidationRuleId
{
    Length,
    InternalMarkers,
    RequiredMeaning,
    Polarity,
    Names,
    Times,
    Quantities,
    Qualifiers,
    AssertionMode,
    ForbiddenImplications,
    AdditionalAssertions,
    AssertionForce,
}

/// <summary>One reason why a candidate was refused. <see cref="Detail"/> is a developer diagnostic (a word of the candidate) and never Player text.</summary>
public sealed record ValidationFinding(FindingKind Kind, string Detail);

/// <summary>The outcome of validating one candidate. Valid means no finding.</summary>
[NotForPlayerProjection]
public sealed record AnswerValidation
{
    public AnswerValidation(IEnumerable<ValidationFinding> findings)
    {
        ArgumentNullException.ThrowIfNull(findings);
        Findings = [.. findings];
    }

    public ImmutableArray<ValidationFinding> Findings { get; }

    public bool IsValid => Findings.IsEmpty;
}

/// <summary>
/// The Player-safe context of a validation. Nothing here is protected: the Player's own words of the unit, the words of the interviewee's own name and the markers that must not appear in a
/// text (the identifiers of the entries and propositions of the plan, which the caller supplies so that a leaked identifier is recognised even when it has no recognisable shape).
/// </summary>
public sealed record ValidationContext
{
    public ValidationContext(IEnumerable<string>? playerWords = null, IEnumerable<string>? intervieweeNameWords = null, IEnumerable<string>? internalMarkers = null)
    {
        PlayerWords = [.. (playerWords ?? []).SelectMany(DialogueText.Tokens).Distinct()];
        IntervieweeNameWords = [.. (intervieweeNameWords ?? []).SelectMany(DialogueText.Tokens).Distinct()];
        InternalMarkers = [.. (internalMarkers ?? []).Where(m => m.Length >= 3).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    public static ValidationContext Empty { get; } = new();

    /// <summary>The Player's own words of the unit, as normalised tokens.</summary>
    public ImmutableArray<string> PlayerWords { get; }

    public ImmutableArray<string> IntervieweeNameWords { get; }

    public ImmutableArray<string> InternalMarkers { get; }
}

/// <summary>Validates a candidate answer for one shaped unit. The seam of the commit: the commit runs the validator again on what it is given (R40.2).</summary>
public interface IAnswerValidator
{
    AnswerValidation Validate(ShapedUnit unit, string candidate, ValidationContext context);
}

/// <summary>A candidate token with the facts that the rules need.</summary>
internal readonly record struct AnswerToken(string Text, string Lower, bool SentenceInitial, int Sentence = 0)
{
    public bool IsCapitalised => Text.Length > 0 && char.IsUpper(Text[0]);

    public bool IsDigits => Lower.All(char.IsDigit);
}

/// <summary>The working state that the rules share: the candidate, the authorised runs that were found and what is left.</summary>
internal sealed class AnswerAnalysis
{
    public required string Raw { get; init; }

    public required ShapedUnit Unit { get; init; }

    public required ValidationContext Context { get; init; }

    public required List<AnswerToken> Remainder { get; init; }

    /// <summary>Every token of the candidate, in order, and whether an authorised run consumed it. Used by the force rule, which reads the position of the remainder relative to the runs.</summary>
    public required List<AnswerToken> Tokens { get; init; }

    public required bool[] Consumed { get; init; }

    /// <summary>The sentences that end in a question mark.</summary>
    public required HashSet<int> QuestionSentences { get; init; }

    /// <summary>The token positions that end an authorised run whose own authored text is a question ("Kan du ställa frågan på ett annat sätt?"). Only there is a question mark part of the run.</summary>
    public required HashSet<int> QuestionRunEnds { get; init; }

    public required bool AssertsContent { get; init; }

    public required List<string> MissingRequired { get; init; }

    public bool AnyPhraseFound { get; init; }
}

/// <summary>The fixed Swedish word lists of the validator. Closed lists, in lower case. PROVISIONAL: a deterministic approximation that the corpus run (3.17) measures.</summary>
internal static class Lexicon
{
    public static readonly HashSet<string> Negations = new(StringComparer.Ordinal) { "inte", "ej", "aldrig", "ingen", "inget", "inga", "ingenting", "ingenstans", "nej", "knappast", "icke", "varken" };

    public static readonly HashSet<string> Affirmations = new(StringComparer.Ordinal) { "ja", "jo", "visst", "jodå", "japp", "självklart", "naturligtvis" };

    public static readonly HashSet<string> Quantities = new(StringComparer.Ordinal)
    {
        "två", "tre", "fyra", "fem", "sex", "sju", "åtta", "nio", "tio", "elva", "tolv", "tjugo", "trettio", "hundra", "tusen", "många", "några", "flera", "få", "alla", "all", "allt", "båda", "hälften",
        "hela", "halva", "dussin", "par", "första", "sista", "enda", "bara", "minst", "högst", "fler", "mer", "mindre",
    };

    public static readonly HashSet<string> Times = new(StringComparer.Ordinal)
    {
        "idag", "igår", "imorgon", "ikväll", "inatt", "imorse", "morse", "morgon", "morgonen", "förmiddag", "eftermiddag", "kväll", "kvällen", "natt", "natten", "dag", "dagen", "dagar", "vecka", "veckan",
        "månad", "månaden", "år", "året", "klockan", "klocka", "kl", "timme", "timmar", "timmen", "minut", "minuter", "sekund", "nyss", "nu", "då", "sedan", "innan", "efter", "före", "förrän", "medan",
        "alltid", "ofta", "ibland", "sällan", "tidigt", "sent", "måndag", "tisdag", "onsdag", "torsdag", "fredag", "lördag", "söndag", "januari", "februari", "mars", "april", "maj", "juni", "juli",
        "augusti", "september", "oktober", "november", "december", "tidigare", "senare", "just", "redan", "fortfarande",
    };

    public static readonly HashSet<string> ObservationCues = new(StringComparer.Ordinal) { "såg", "sett", "ser", "hörde", "hört", "märkte", "observerade", "syntes" };

    public static readonly HashSet<string> ReportCues = new(StringComparer.Ordinal) { "sa", "sade", "sagt", "säger", "berättade", "berättat", "enligt", "påstod", "påstår", "uppgav", "rapporterade" };

    public static readonly HashSet<string> BeliefCues = new(StringComparer.Ordinal) { "tror", "trodde", "antar", "antog", "förmodar", "förmodade", "misstänker", "misstänkte", "gissar", "gissade", "tycker" };

    public static readonly HashSet<string> Qualifiers = new(StringComparer.Ordinal)
    {
        "kanske", "möjligen", "troligen", "antagligen", "förmodligen", "sannolikt", "säkert", "säker", "osäker", "definitivt", "absolut", "garanterat", "bestämt", "verkligen", "faktiskt", "nog", "väl",
        "ungefär", "cirka", "ca", "omkring", "runt", "ganska", "ytterst", "helt", "ju", "tydligen", "uppenbarligen", "egentligen", "precis", "exakt", "typ", "möjligtvis", "knappt", "nästan",
    };

    /// <summary>Function words that carry no assertion of their own. Everything else outside an authorised run is refused.</summary>
    public static readonly HashSet<string> Glue = new(StringComparer.Ordinal)
    {
        "jag", "du", "han", "hon", "den", "det", "vi", "ni", "de", "mig", "dig", "honom", "henne", "oss", "er", "dem", "min", "mitt", "mina", "din", "ditt", "dina", "hans", "hennes", "vår", "vårt", "våra",
        "deras", "sin", "sitt", "sina", "och", "eller", "men", "att", "som", "så", "på", "i", "av", "till", "från", "med", "vid", "om", "för", "är", "var", "har", "hade", "blev", "blir", "vara", "varit",
        "där", "här", "en", "ett", "detta", "denna", "dessa", "hur", "vad", "vem", "vart",
    };

    public static readonly string[][] ForbiddenImplications =
    [
        // forgetting
        ["minns", "inte"], ["minns", "ingenting"], ["kommer", "inte", "ihåg"], ["glömt"], ["glömde"], ["glömmer"],
        // ignorance
        ["vet", "inte"], ["vet", "ingenting"], ["ingen", "aning"], ["okunnig"],
        // confirmation or denial
        ["det", "stämmer"], ["stämmer", "inte"], ["det", "är", "sant"], ["inte", "sant"], ["det", "är", "falskt"], ["det", "hände"], ["hände", "inte"], ["ingenting", "hände"], ["inget", "hände"],
        ["det", "är", "korrekt"], ["du", "har", "rätt"], ["du", "har", "fel"],
        // a hidden subject
        ["hemlig"], ["hemligt"], ["får", "inte", "berätta"], ["får", "inte", "säga"], ["kan", "inte", "berätta"], ["dölja"], ["något", "att", "dölja"],
        // a lie indicator
        ["ljuger"], ["ljög"], ["lögn"], ["osanning"], ["sanningen"],
    ];

    /// <summary>The kind of a class word, or null when the word is not one.</summary>
    public static FindingKind? ClassOf(AnswerToken token)
    {
        var w = token.Lower;
        if (Negations.Contains(w) || Affirmations.Contains(w))
        {
            return FindingKind.PolarityChanged;
        }

        if (token.IsDigits || Quantities.Contains(w))
        {
            return FindingKind.QuantityNotAuthorised;
        }

        if (Times.Contains(w))
        {
            return FindingKind.TimeNotAuthorised;
        }

        if (ObservationCues.Contains(w) || ReportCues.Contains(w) || BeliefCues.Contains(w))
        {
            return FindingKind.AssertionModeChanged;
        }

        return Qualifiers.Contains(w) ? FindingKind.QualifierNotAuthorised : null;
    }
}

/// <summary>One rule of the validator.</summary>
public sealed class ValidationRule
{
    internal ValidationRule(ValidationRuleId id, Action<AnswerAnalysis, List<ValidationFinding>> check)
    {
        Id = id;
        Check = check;
    }

    public ValidationRuleId Id { get; }

    internal Action<AnswerAnalysis, List<ValidationFinding>> Check { get; }
}

/// <summary>The deterministic semantic validator (see the file header). Immutable. <see cref="Without"/> gives a weaker validator, for tests that show that a rule is needed.</summary>
public sealed partial class SemanticValidator : IAnswerValidator
{
    /// <summary>The longest answer that is accepted. A technical bound.</summary>
    public const int MaxAnswerLength = 1000;

    private readonly ImmutableArray<ValidationRule> _rules;

    public SemanticValidator(IEnumerable<ValidationRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _rules = [.. rules];
    }

    public static SemanticValidator Default { get; } = new(DefaultRules());

    public IReadOnlyList<ValidationRule> Rules => _rules;

    /// <summary>The same validator without the named rules. Only for tests that show that removing a rule lets a violating text through.</summary>
    public SemanticValidator Without(params ValidationRuleId[] ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        return new SemanticValidator(_rules.Where(r => !ids.Contains(r.Id)));
    }

    public static IEnumerable<ValidationRule> DefaultRules()
    {
        yield return new ValidationRule(ValidationRuleId.Length, CheckLength);
        yield return new ValidationRule(ValidationRuleId.InternalMarkers, CheckInternalMarkers);
        yield return new ValidationRule(ValidationRuleId.RequiredMeaning, CheckRequired);
        yield return new ValidationRule(ValidationRuleId.Polarity, (a, f) => CheckClass(a, f, FindingKind.PolarityChanged));
        yield return new ValidationRule(ValidationRuleId.Names, CheckNames);
        yield return new ValidationRule(ValidationRuleId.Times, CheckTimes);
        yield return new ValidationRule(ValidationRuleId.Quantities, (a, f) => CheckClass(a, f, FindingKind.QuantityNotAuthorised));
        yield return new ValidationRule(ValidationRuleId.Qualifiers, (a, f) => CheckClass(a, f, FindingKind.QualifierNotAuthorised));
        yield return new ValidationRule(ValidationRuleId.AssertionMode, (a, f) => CheckClass(a, f, FindingKind.AssertionModeChanged));
        yield return new ValidationRule(ValidationRuleId.ForbiddenImplications, CheckForbidden);
        yield return new ValidationRule(ValidationRuleId.AdditionalAssertions, CheckAdditional);
        yield return new ValidationRule(ValidationRuleId.AssertionForce, CheckForce);
    }

    public AnswerValidation Validate(ShapedUnit unit, string candidate, ValidationContext context)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(context);
        var findings = new List<ValidationFinding>();
        if (candidate is null)
        {
            return new AnswerValidation([new ValidationFinding(FindingKind.Empty, "null")]);
        }

        var analysis = Analyse(unit, candidate, context);
        foreach (var rule in _rules)
        {
            rule.Check(analysis, findings);
        }

        return new AnswerValidation(findings.Distinct());
    }

    private static AnswerAnalysis Analyse(ShapedUnit unit, string candidate, ValidationContext context)
    {
        var tokens = Tokenise(candidate, out var questionSentences);
        var lower = tokens.Select(t => t.Lower).ToArray();
        var consumed = new bool[tokens.Count];
        var assertsContent = unit.Meaning is ResponseMeaning.Assert;
        var required = new List<(string Label, string[] Words)>();
        var optional = new List<(string[] Words, string Text)>();
        if (unit.Meaning is ResponseMeaning.Assert assertion)
        {
            required.AddRange(assertion.Required.Select(f => (f.Text, DialogueText.Tokens(f.Text))));
            optional.AddRange(unit.Optional.Select(f => (DialogueText.Tokens(f.Text), f.Text)));
        }
        else
        {
            optional.AddRange(DeterministicWording.AuthorisedPhrases(unit.Meaning).Select(p => (DialogueText.Tokens(p), p)));
        }

        var missing = new List<string>();
        var anyPhrase = false;
        var questionRunEnds = new HashSet<int>();
        foreach (var (label, words) in required.OrderByDescending(r => r.Words.Length))
        {
            if (TryConsume(lower, consumed, words, out var start))
            {
                if (label.TrimEnd().EndsWith('?'))
                {
                    questionRunEnds.Add(start + words.Length - 1);
                }
            }
            else
            {
                missing.Add(label);
            }
        }

        foreach (var (words, text) in optional.OrderByDescending(o => o.Words.Length))
        {
            while (TryConsume(lower, consumed, words, out var start))
            {
                anyPhrase = true;
                if (text.TrimEnd().EndsWith('?'))
                {
                    questionRunEnds.Add(start + words.Length - 1);
                }
            }
        }

        var remainder = tokens.Where((_, i) => !consumed[i]).ToList();
        return new AnswerAnalysis
        {
            Raw = candidate,
            Unit = unit,
            Context = context,
            Remainder = remainder,
            Tokens = tokens,
            Consumed = consumed,
            QuestionSentences = questionSentences,
            QuestionRunEnds = questionRunEnds,
            AssertsContent = assertsContent,
            MissingRequired = missing,
            AnyPhraseFound = anyPhrase,
        };
    }

    private static bool TryConsume(string[] lower, bool[] consumed, string[] words, out int startIndex)
    {
        startIndex = -1;
        if (words.Length == 0)
        {
            return true;
        }

        for (var start = 0; start + words.Length <= lower.Length; start++)
        {
            var match = true;
            for (var i = 0; i < words.Length && match; i++)
            {
                match = !consumed[start + i] && lower[start + i] == words[i];
            }

            if (match)
            {
                for (var i = 0; i < words.Length; i++)
                {
                    consumed[start + i] = true;
                }

                startIndex = start;
                return true;
            }
        }

        return false;
    }

    private static List<AnswerToken> Tokenise(string text, out HashSet<int> questionSentences)
    {
        var tokens = new List<AnswerToken>();
        questionSentences = [];
        var start = -1;
        var sentenceStart = true;
        var sentence = 0;
        for (var i = 0; i <= text.Length; i++)
        {
            var isWord = i < text.Length && char.IsLetterOrDigit(text[i]);
            if (isWord)
            {
                if (start < 0)
                {
                    start = i;
                }

                continue;
            }

            if (start >= 0)
            {
                var word = text[start..i];
                tokens.Add(new AnswerToken(word, word.ToLowerInvariant(), sentenceStart, sentence));
                sentenceStart = false;
                start = -1;
            }

            if (i < text.Length && text[i] is '.' or '!' or '?' or '\n' or '\r')
            {
                if (text[i] == '?')
                {
                    questionSentences.Add(sentence);
                }

                if (!sentenceStart)
                {
                    sentence++;
                }

                sentenceStart = true;
            }
        }

        return tokens;
    }

    private static void CheckLength(AnswerAnalysis a, List<ValidationFinding> findings)
    {
        if (string.IsNullOrWhiteSpace(a.Raw))
        {
            findings.Add(new ValidationFinding(FindingKind.Empty, string.Empty));
        }
        else if (a.Raw.Length > MaxAnswerLength)
        {
            findings.Add(new ValidationFinding(FindingKind.TooLong, a.Raw.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
    }

    [GeneratedRegex(@"[A-Za-z0-9_.\-]+:[A-Za-z_]+/[A-Za-z0-9_.\-]+")]
    private static partial Regex AuthoredIdentifier();

    [GeneratedRegex(@"\b\d{1,2}[:.]\d{2}\b")]
    private static partial Regex ClockTime();

    private static void CheckInternalMarkers(AnswerAnalysis a, List<ValidationFinding> findings)
    {
        foreach (Match match in AuthoredIdentifier().Matches(a.Raw))
        {
            findings.Add(new ValidationFinding(FindingKind.InternalMarker, match.Value));
        }

        foreach (var marker in a.Context.InternalMarkers)
        {
            if (a.Raw.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new ValidationFinding(FindingKind.InternalMarker, marker));
            }
        }
    }

    private static void CheckRequired(AnswerAnalysis a, List<ValidationFinding> findings)
    {
        foreach (var label in a.MissingRequired)
        {
            findings.Add(new ValidationFinding(FindingKind.RequiredMeaningMissing, label));
        }

        // A meaning that asserts nothing is answered by one of its fixed phrases. An assertion meaning with no authored wording is never answered by free text: there is no authorised run that a
        // candidate could express, so every candidate is refused (task 3.11 finding: the delivery never asks for it, but the commit validates what it is given and must not accept it either).
        if (!a.AssertsContent && !a.AnyPhraseFound)
        {
            findings.Add(new ValidationFinding(FindingKind.RequiredMeaningMissing, a.Unit.Meaning.GetType().Name));
        }
        else if (a.AssertsContent && a.Unit.Meaning is ResponseMeaning.Assert { Required.IsEmpty: true })
        {
            findings.Add(new ValidationFinding(FindingKind.RequiredMeaningMissing, nameof(ResponseMeaning.Assert)));
        }
    }

    private static void CheckClass(AnswerAnalysis a, List<ValidationFinding> findings, FindingKind kind)
    {
        foreach (var token in a.Remainder)
        {
            if (Lexicon.ClassOf(token) == kind && !(kind == FindingKind.QuantityNotAuthorised && token.IsDigits && ClockTime().IsMatch(a.Raw)))
            {
                findings.Add(new ValidationFinding(kind, token.Lower));
            }
        }
    }

    private static void CheckTimes(AnswerAnalysis a, List<ValidationFinding> findings)
    {
        CheckClass(a, findings, FindingKind.TimeNotAuthorised);
        if (a.Remainder.Any(t => t.IsDigits) && ClockTime().IsMatch(a.Raw))
        {
            findings.Add(new ValidationFinding(FindingKind.TimeNotAuthorised, ClockTime().Match(a.Raw).Value));
        }
    }

    private static void CheckNames(AnswerAnalysis a, List<ValidationFinding> findings)
    {
        foreach (var token in a.Remainder.Where(t => t.IsCapitalised && !t.SentenceInitial && !t.IsDigits))
        {
            if (!a.AssertsContent && (a.Context.PlayerWords.Contains(token.Lower) || a.Context.IntervieweeNameWords.Contains(token.Lower)))
            {
                continue;
            }

            findings.Add(new ValidationFinding(FindingKind.NameNotAuthorised, token.Text));
        }
    }

    private static void CheckForbidden(AnswerAnalysis a, List<ValidationFinding> findings)
    {
        var words = a.Remainder.Select(t => t.Lower).ToArray();
        foreach (var phrase in Lexicon.ForbiddenImplications)
        {
            for (var start = 0; start + phrase.Length <= words.Length; start++)
            {
                if (phrase.Where((w, i) => words[start + i] == w).Count() == phrase.Length)
                {
                    findings.Add(new ValidationFinding(FindingKind.ForbiddenImplication, string.Join(' ', phrase)));
                    break;
                }
            }
        }
    }

    /// <summary>
    /// The force of an authorised run (task 3.12, Owner decision 2027-01-01). A word in the SENTENCE of an authorised run that is not part of the run can change what the run means: a conditional
    /// ("Om jag var hemma"), a hypothetical ("Antag att ..."), a modal ("jag skulle ..."), a reported or embedded framing ("Hon sa att ..."), or a question ("Jag var hemma?"). Function words are
    /// therefore judged by their POSITION, not banned: they are allowed between complete sentences (a sentence that holds no authorised run is judged by the remainder rules as before) and as "och" between
    /// two authorised runs of one sentence, but never as a prefix, suffix or infix of a sentence that holds an authorised run. The only other material allowed in such a sentence is, for a meaning that
    /// asserts nothing, the Player's own word or the interviewee's own name (the acknowledgement rules of task 3.11, which <see cref="CheckAdditional"/> keeps). A sentence that holds an authorised
    /// run and ends in a question mark is a question and is refused.
    /// </summary>
    private static void CheckForce(AnswerAnalysis a, List<ValidationFinding> findings)
    {
        foreach (var sentence in a.Tokens.Select((t, i) => (Token: t, Index: i)).GroupBy(x => x.Token.Sentence))
        {
            var members = sentence.ToList();
            if (!members.Any(m => a.Consumed[m.Index]))
            {
                continue;
            }

            // A question mark is part of an authorised run only when the authored text of that run is itself a question. Otherwise it turns an authorised assertion into a question.
            var lastConsumed = members.Last(m => a.Consumed[m.Index]).Index;
            if (a.QuestionSentences.Contains(sentence.Key) && !a.QuestionRunEnds.Contains(lastConsumed))
            {
                findings.Add(new ValidationFinding(FindingKind.AssertionForceChanged, "?"));
            }

            for (var position = 0; position < members.Count; position++)
            {
                var (token, index) = members[position];
                if (a.Consumed[index])
                {
                    continue;
                }

                var between = position > 0 && position < members.Count - 1 && a.Consumed[members[position - 1].Index] && a.Consumed[members[position + 1].Index];
                if (token.Lower == "och" && between)
                {
                    continue;
                }

                if (!a.AssertsContent && IsAcknowledgement(a, token))
                {
                    continue;
                }

                findings.Add(new ValidationFinding(FindingKind.AssertionForceChanged, token.Lower));
            }
        }
    }

    private static bool IsAcknowledgement(AnswerAnalysis a, AnswerToken token) =>
        Lexicon.ClassOf(token) is null && !Lexicon.Glue.Contains(token.Lower) && (a.Context.PlayerWords.Contains(token.Lower) || a.Context.IntervieweeNameWords.Contains(token.Lower));

    private static void CheckAdditional(AnswerAnalysis a, List<ValidationFinding> findings)
    {
        foreach (var token in a.Remainder)
        {
            if (Lexicon.ClassOf(token) is not null || Lexicon.Glue.Contains(token.Lower))
            {
                continue;
            }

            // A meaning that asserts nothing may acknowledge the topic with the Player's own words and the interviewee's own name. An assertion meaning may not: a Player word is not authorised content.
            if (!a.AssertsContent && IsAcknowledgement(a, token))
            {
                continue;
            }

            findings.Add(new ValidationFinding(FindingKind.AdditionalAssertion, token.Lower));
        }

        if (a.AssertsContent)
        {
            return;
        }

        // An acknowledgement is a bare mention ("Bryggan."). The Player's own words in one sentence with function words ("Jag var hemma hos väskan.") form a clause, which confirms or denies what
        // the Player asked (task 3.11 finding), so a sentence of the remainder that mixes the two is refused.
        var sentences = new List<List<AnswerToken>>();
        foreach (var token in a.Remainder)
        {
            if (sentences.Count == 0 || token.SentenceInitial)
            {
                sentences.Add([]);
            }

            sentences[^1].Add(token);
        }

        foreach (var sentence in sentences.Where(s => s.Any(t => IsAcknowledgement(a, t)) && s.Any(t => Lexicon.Glue.Contains(t.Lower))))
        {
            findings.AddRange(sentence.Where(t => IsAcknowledgement(a, t)).Select(t => new ValidationFinding(FindingKind.AdditionalAssertion, t.Lower)));
        }
    }
}
