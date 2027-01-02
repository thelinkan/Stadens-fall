using System.Text.RegularExpressions;
using CsCheck;
using StadensFall.Application.Commands;
using StadensFall.Application.Dialogue;
using StadensFall.Application.Queries;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.11, Property 18: dialogue answers are validated and committed once. **Validates: Requirements R40.2, R40.3, R40.6, R40.7, R40.9.**
/// <para>
/// A seed generates one interviewee (holdings and authored narrative entries of every assertion mode, including a lie with a cover story, withholds, a conditional entry whose condition cannot be
/// evaluated, conflicting entries, entries without wording, a partly worded entry, required and optional surface fragments), a cooperation level, one to three Player units, a retry bound and
/// a SCRIPTED provider: every call of the provider is a pure function of the seed, the call number and the unit, and yields valid wording, a polarity flip, a changed name, time, quantity or qualifier,
/// an assertion-mode cue, over-disclosing text, an internal marker, a forgetting or ignorance implication, an unauthorised elaboration, blank, overlong or malformed output, or a provider failure.
/// The REAL <see cref="InterviewTurnService"/>, <see cref="SemanticValidator"/> and <see cref="CommitInterviewTurn"/> (through <see cref="GameSession"/>) are run and compared with an independent
/// oracle. The oracle is written from the contracts (an answer is made of the authorised runs of the selected meaning and function words, and of the Player's own non-sensitive words and the
/// interviewee's name for a meaning that asserts nothing) and shares no code with the validator: it is a WHITELIST where the validator is a classifying check. The delivery that the contract
/// demands is simulated word for word (the first permitted candidate within the retry bound, a provider failure ends the turn as a technical state, the fallback by meaning kind), and the real delivery
/// must equal it. The commit is then checked for what it changes: once, from the authored entry only, and nothing for a rejected, discarded or technical answer.
/// </para>
/// <para>
/// The provisional choices of 3.10 (the retry bound, the strongest constraint for every unit, the fixed neutral phrases, omission records nothing, the certainty placeholder) are not pinned: the bound is
/// a parameter of the generator, the neutral phrases are read from <see cref="DeterministicWording"/>, and the certainty is compared with the mode-independent placeholder only to show that it does not depend on the mode.
/// </para>
/// </summary>
public sealed class DialogueAnswerPropertyTests
{
    private const int Iterations = 150;
    private const int TeethSeeds = 400;
    private const string Interviewee = "Anna";

    private static readonly Reference<PersonKind> Anna = Info.Person("anna");

    // ==== the vocabulary: every authored text is unique, so a run is recognised and nothing else resembles it =========================================

    private static readonly string[] Nouns = ["båten", "nyckeln", "cykeln", "lampan", "väskan", "bilen", "dörren", "kappan"];
    private static readonly string[] Places = ["bryggan", "kiosken", "skolan", "torget", "parken", "hamnen", "macken", "kyrkan"];
    private static readonly string[] Adjectives = ["gammal", "blå", "rostig", "tung", "liten", "smutsig", "ny", "röd"];
    private static readonly string[] Secrets = ["Jag gömde nyckeln i lådan.", "Jag hade en hemlig plan med Karin."];
    private static readonly string[] GlueSentences = ["det är så", "jag har det", "och så var det", "det är här", "men det är det"];

    /// <summary>Template 0 observation, 1 belief, 2 report, 3 the lie. Each with both polarities.</summary>
    private static string Say(int template, int topic, bool affirms)
    {
        var noun = Nouns[topic];
        var place = Places[topic];
        return template switch
        {
            0 => affirms ? $"Jag såg {noun} vid {place}." : $"Jag såg inte {noun} vid {place}.",
            1 => affirms ? $"Jag tror att {noun} stod vid {place}." : $"Jag tror inte att {noun} stod vid {place}.",
            2 => affirms ? $"Lisa sa att {noun} låg vid {place}." : $"Lisa sa att {noun} inte låg vid {place}.",
            _ => affirms ? $"Jag var hemma hos {noun}." : $"Jag var inte hemma hos {noun}.",
        };
    }

    private static string OptionalText(int topic) => $"Den var {Adjectives[topic]}.";

    private static readonly IReadOnlyList<(string Text, int Template, int Topic, bool Affirms)> Grid =
    [
        .. from template in Enumerable.Range(0, 4)
           from topic in Enumerable.Range(0, Nouns.Length)
           from affirms in new[] { true, false }
           select (Say(template, topic, affirms), template, topic, affirms),
    ];

    private static string? FlipOf(string text) => Grid.Where(g => g.Text == text).Select(g => Say(g.Template, g.Topic, !g.Affirms)).FirstOrDefault();

    private static string? ModeVariantOf(string text) => Grid.Where(g => g.Text == text).Select(g => Say((g.Template + 1) % 4, g.Topic, g.Affirms)).FirstOrDefault();

    // ==== the generated model =========================================================================================================================

    private enum TopicKind
    {
        Observation,
        Belief,
        Report,
        Lie,
        Withheld,
        Unworded,
        Conflict,
        Conditional,
        HeldOnly,
        Nothing,
    }

    private static readonly TopicKind[] KindPool =
    [
        TopicKind.Observation, TopicKind.Observation, TopicKind.Observation, TopicKind.Belief, TopicKind.Belief, TopicKind.Report, TopicKind.Report, TopicKind.Lie, TopicKind.Lie,
        TopicKind.Withheld, TopicKind.Unworded, TopicKind.Conflict, TopicKind.Conditional, TopicKind.HeldOnly, TopicKind.Nothing,
    ];

    private sealed record Topic(int Index, TopicKind Kind, bool Affirms, bool HasOptional, bool Partial)
    {
        public PropositionId Prop => Info.Prop($"t{Index}");

        public PropositionId Second => Info.Prop($"t{Index}b");

        public PropositionId Contrary => Info.Prop($"t{Index}c");
    }

    private enum UnitKind
    {
        Question,
        NoTopic,
        Claim,
        Remark,
        Clarify,
    }

    private sealed record UnitSpec(UnitKind Kind, int Topic, string Text);

    private sealed record Scenario(
        int Seed,
        IReadOnlyList<Topic> Topics,
        IReadOnlyList<UnitSpec> Units,
        int Cooperation,
        int Bound,
        bool AllBad,
        int Retries,
        int Repeats,
        bool Accuse,
        bool SecondTurn);

    private static Scenario ScenarioOf(int seed)
    {
        var r = new Rng(seed);
        var count = r.Next(5, Nouns.Length + 1);
        var topics = Enumerable.Range(0, count).Select(i => new Topic(i, r.Pick(KindPool), r.Chance(60), r.Chance(45), r.Chance(20))).ToList();
        var units = new List<UnitSpec>();
        for (var k = r.Next(1, 4); k > 0; k--)
        {
            var roll = r.Next(100);
            if (roll < 70)
            {
                var t = r.Next(count);
                units.Add(new UnitSpec(UnitKind.Question, t, r.Chance(15) ? $"Var du inte hemma hos {Nouns[t]}?" : $"Såg du {Nouns[t]} vid {Places[t]}?"));
            }
            else if (roll < 78)
            {
                units.Add(new UnitSpec(UnitKind.NoTopic, -1, "Vad hände egentligen?"));
            }
            else if (roll < 86)
            {
                units.Add(new UnitSpec(UnitKind.Claim, -1, "Du var vid bryggan!"));
            }
            else if (roll < 91)
            {
                units.Add(new UnitSpec(UnitKind.Remark, -1, "Hej."));
            }
            else
            {
                units.Add(new UnitSpec(UnitKind.Clarify, -1, "Han"));
            }
        }

        return new Scenario(seed, topics, units, r.Next(0, 5), r.Next(1, 5), r.Chance(25), r.Next(0, 3), r.Next(1, 5), r.Chance(40), r.Chance(35));
    }

    // ==== the real objects built from a scenario ======================================================================================================

    private sealed class FixedClock : IWorldClock
    {
        public WorldInstant Now => new(5_000);
    }

    private static IntervieweeHoldings BuildHoldings(Scenario s, PermittedNarrativeInformation pni)
    {
        var knowledge = new KnowledgeState(Anna);
        var beliefs = new BeliefState(Anna);
        foreach (var t in s.Topics)
        {
            var a = t.Affirms ? Info.Yes(t.Prop) : Info.No(t.Prop);
            SurfaceFragment[] Surface(int template, Assertion about) =>
                t.HasOptional ? [new SurfaceFragment(about, Say(template, t.Index, about.Polarity == Polarity.Affirms)), new SurfaceFragment(about, OptionalText(t.Index), isOptional: true)]
                              : [new SurfaceFragment(about, Say(template, t.Index, about.Polarity == Polarity.Affirms))];
            void Add(string suffix, AssertionMode mode, DisclosurePermission permission, Assertion[] asserts, SurfaceFragment[]? surface = null, AuthoredId? condition = null, PropositionId[]? contrary = null, AuthoredId? exemption = null)
            {
                var entry = new PniEntry(
                    new PniEntryId(Info.Authored($"test:pni/e{t.Index}{suffix}")),
                    Anna,
                    t.Prop,
                    mode,
                    permission,
                    PniAuthorship.AuthoredByMystery,
                    asserts,
                    condition: condition is null ? null : new DisclosureCondition.Unevaluable(condition.Value),
                    contraryTo: contrary,
                    knowledgeExemption: exemption,
                    surface: surface ?? []);
                Assert.True(pni.Add(entry));
            }

            switch (t.Kind)
            {
                case TopicKind.Observation:
                    knowledge.Grant(Info.Entry(a), Info.Assigned());
                    if (t.Partial)
                    {
                        var b = Info.Yes(t.Second);
                        knowledge.Grant(Info.Entry(b), Info.Assigned());
                        Add(string.Empty, AssertionMode.Observation, DisclosurePermission.Disclose, [a, b], Surface(0, a));
                    }
                    else
                    {
                        Add(string.Empty, AssertionMode.Observation, DisclosurePermission.Disclose, [a], Surface(0, a));
                    }

                    break;
                case TopicKind.Belief:
                    beliefs.Add(new BeliefEntry(Info.Entry(a, InformationSourceKind.Communication), Certainty.Medium));
                    Add(string.Empty, AssertionMode.Belief, DisclosurePermission.Disclose, [a], Surface(1, a));
                    break;
                case TopicKind.Report:
                    knowledge.Grant(Info.Entry(a, InformationSourceKind.Communication), Info.Assigned());
                    Add(string.Empty, AssertionMode.Report, DisclosurePermission.Disclose, [a], Surface(2, a));
                    break;
                case TopicKind.Lie:
                    knowledge.Grant(Info.Entry(Info.Yes(t.Contrary)), Info.Assigned());
                    Add(string.Empty, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [a], Surface(3, a), contrary: [t.Contrary], exemption: Info.Authored($"test:cover/x{t.Index}"));
                    break;
                case TopicKind.Withheld:
                    knowledge.Grant(Info.Entry(Info.Yes(t.Prop)), Info.Assigned());
                    Add(string.Empty, AssertionMode.Omission, DisclosurePermission.Withhold, []);
                    break;
                case TopicKind.Unworded:
                    knowledge.Grant(Info.Entry(a, InformationSourceKind.Communication), Info.Assigned());
                    Add(string.Empty, AssertionMode.Report, DisclosurePermission.Disclose, [a]);
                    break;
                case TopicKind.Conflict:
                    knowledge.Grant(Info.Entry(Info.Yes(t.Prop), InformationSourceKind.Communication), Info.Assigned());
                    Add("a", AssertionMode.Report, DisclosurePermission.Disclose, [Info.Yes(t.Prop)], [new SurfaceFragment(Info.Yes(t.Prop), Say(2, t.Index, true))]);
                    Add("b", AssertionMode.Report, DisclosurePermission.Disclose, [Info.No(t.Prop)], [new SurfaceFragment(Info.No(t.Prop), Say(2, t.Index, false))]);
                    break;
                case TopicKind.Conditional:
                    knowledge.Grant(Info.Entry(Info.Yes(t.Prop)), Info.Assigned());
                    Add(string.Empty, AssertionMode.Observation, DisclosurePermission.Disclose, [Info.Yes(t.Prop)], Surface(0, Info.Yes(t.Prop)), condition: Info.Authored($"test:condition/c{t.Index}"));
                    break;
                case TopicKind.HeldOnly:
                    knowledge.Grant(Info.Entry(Info.Yes(t.Prop)), Info.Assigned());
                    break;
            }
        }

        var profile = new PersonProfile(Anna.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        return new IntervieweeHoldings(profile, knowledge, beliefs, [], new StatementLog(), pni);
    }

    private static ValidatedInterpretation InterpretationOf(Scenario s) =>
        new(
            string.Join(' ', s.Units.Select(u => u.Text)),
            s.Units.Select((u, i) => new QuestionUnit(
                i,
                u.Text,
                u.Kind switch { UnitKind.Question or UnitKind.NoTopic => UnitIntent.Question, UnitKind.Claim => UnitIntent.Assertion, _ => UnitIntent.Other },
                [],
                null,
                null,
                u.Kind == UnitKind.Clarify ? new ClarificationMeaning(i, ClarificationReason.UnresolvedReference, "han") : null)));

    private sealed class Fixture
    {
        public Fixture(Scenario s, IAnswerValidator validator)
        {
            Pni = new PermittedNarrativeInformation();
            var holdings = BuildHoldings(s, Pni);
            Interpretation = InterpretationOf(s);
            Plan = ResponsePlanner.Plan(
                holdings,
                Interpretation,
                s.Units.Select((u, i) => (u, i)).Where(x => x.u.Kind == UnitKind.Question).Select(x => new TopicSelection(x.i, s.Topics[x.u.Topic].Prop)));
            Token = new SessionToken(Guid.Parse("66666666-6666-6666-6666-666666666666"));
            Log = new StatementLog();
            Known = new PlayerKnownStatements();
            Interviews = new InterviewState();
            Interviews.Interpersonal.Register(InterpersonalScale.Initial(Anna, new AuthoredInitialState(Cooperation: s.Cooperation)));
            Game = new GameSession(
                Token,
                new FixedClock(),
                new InvestigationState([]),
                Log,
                new SequentialGeneratedIdSource(CareerId.Parse("0123456789abcdef0123456789abcdef").Value),
                knownStatements: Known,
                authoredNarratives: new AuthoredNarrativeAccess(Pni.Entries),
                interviews: Interviews,
                answerValidator: validator);
            Actions = s.Accuse ? new[] { PlayerAction.Accused } : null;
        }

        public PermittedNarrativeInformation Pni { get; }

        public ValidatedInterpretation Interpretation { get; }

        public ResponsePlan Plan { get; }

        public SessionToken Token { get; }

        public StatementLog Log { get; }

        public PlayerKnownStatements Known { get; }

        public InterviewState Interviews { get; }

        public GameSession Game { get; }

        public IReadOnlyList<PlayerAction>? Actions { get; }

        public long Command { get; set; } = 1_000;

        public InterpersonalState State => Interviews.Interpersonal.For(Anna)!;

        public string Fingerprint() =>
            string.Join(
                '|',
                Log.Count,
                Log.Entries.Count(e => Known.Knows(e.Id)),
                State.Mood.Value,
                State.Trust.Value,
                State.Cooperation.Value,
                Interviews.Transcripts.Turns.Count,
                Interviews.Claims.Count,
                Interviews.Heard.Count);
    }

    // ==== the scripted provider =======================================================================================================================

    private sealed record Step(ProviderFailureKind? Failure, string? Text, string Category);

    private sealed record UnitInfo(int Index, ShapedUnit Unit, string Prompt, IReadOnlyList<string> PlayerWords, IReadOnlyList<string> Allowed);

    private static readonly string[] Categories =
    [
        "polarity", "namechange", "name", "time", "quantity", "qualifier", "mode", "forgetting", "confirm", "hidden", "additional", "marker", "overdisclose", "polarityflip", "modeflip",
        "droprequired", "droppedoptional", "overlong", "blank", "conditional", "embedded", "interrogative",
    ];

    private static readonly Dictionary<string, string[]> Injections = new()
    {
        ["polarity"] = ["Nej.", "Det var inte så.", "Ja.", "Jag gjorde det aldrig."],
        ["name"] = ["Det var Karin.", "Det var Karin och Gunnar.", "Det var med Roland."],
        ["time"] = ["Det var igår.", "Klockan 20:30.", "Det var i maj.", "Det var på kvällen."],
        ["quantity"] = ["Det var två.", "Det var många.", "Tre stycken.", "Det var 12."],
        ["qualifier"] = ["Kanske.", "Det var nog så.", "Jag är helt säker."],
        ["mode"] = ["Jag tror det.", "Jag såg det.", "Det sa Lisa.", "Jag hörde det."],
        ["forgetting"] = ["Jag minns inte mer.", "Jag vet inte.", "Jag har glömt det.", "Jag har ingen aning."],
        ["confirm"] = ["Det stämmer.", "Det hände inte.", "Du har rätt.", "Det är sant."],
        ["hidden"] = ["Det är hemligt.", "Jag får inte berätta.", "Det är en lögn.", "Jag ljuger."],
        ["additional"] = ["Båten var röd.", "Det regnade hela tiden.", "Jag bor nära."],
    };

    private static string Capitalised(string sentence) => char.ToUpperInvariant(sentence[0]) + sentence[1..] + ".";

    private static List<string> ValidParts(Rng r, UnitInfo info)
    {
        var parts = new List<string>();
        if (info.Unit.Meaning is ResponseMeaning.Assert assertion)
        {
            parts.AddRange(assertion.Required.Select(f => f.Text));
            parts.AddRange(info.Unit.Optional.Where(_ => r.Chance(50)).Select(f => f.Text));
            for (var i = parts.Count - 1; i > 0; i--)
            {
                var j = r.Next(i + 1);
                (parts[i], parts[j]) = (parts[j], parts[i]);
            }
        }
        else
        {
            parts.Add(r.Pick(info.Allowed));
            // The Player's word "hände" is left out: the validator reads "det. Hände" across the sentence boundary as "det hände" (a confirmation). It is stricter than the oracle there, in the safe direction.
            var own = info.PlayerWords.Where(w => !Oracle.Sensitive.Contains(w) && !Oracle.Function.Contains(w) && w.Length > 3 && w != "hände").ToList();
            if (own.Count > 0 && r.Chance(25))
            {
                parts.Add(Capitalised(r.Pick(own)));
            }

            if (r.Chance(15))
            {
                parts.Add(Interviewee + ".");
            }
        }

        for (var g = r.Next(0, 3); g > 0; g--)
        {
            parts.Insert(r.Next(parts.Count + 1), Capitalised(r.Pick(GlueSentences)));
        }

        return parts;
    }

    private static (string Category, string? Text) Violation(Rng r, UnitInfo info)
    {
        var parts = ValidParts(r, info);
        var category = r.Pick(Categories);
        var assertion = info.Unit.Meaning as ResponseMeaning.Assert;

        (string, string?) Inject(string kind)
        {
            parts.Insert(r.Next(parts.Count + 1), r.Pick(Injections[kind]));
            return (kind, string.Join(' ', parts));
        }

        switch (category)
        {
            case "blank":
                return (category, r.Pick(new string?[] { string.Empty, "   ", null, "\n\t" }));
            case "conditional" or "embedded" or "interrogative":
                {
                    // Only function words frame an authorised run here (task 3.12): every other rule accepts them, and only the force of the sentence changes. An authored run is always the target.
                    var targets = parts.Where(info.Allowed.Contains).ToList();
                    if (targets.Count == 0)
                    {
                        return Inject("additional");
                    }

                    var target = r.Pick(targets);
                    var framed = category switch
                    {
                        "interrogative" when target.TrimEnd().EndsWith('.') => target.TrimEnd()[..^1] + "?",
                        "embedded" => "Det är så att " + target,
                        _ => "Om " + target,
                    };
                    parts[parts.IndexOf(target)] = framed;
                    return (category, string.Join(' ', parts));
                }

            case "overlong":
                return (category, string.Join(' ', parts) + " " + string.Concat(Enumerable.Repeat("Och det var så. ", 80)));
            case "marker":
                parts.Insert(r.Next(parts.Count + 1), $"Se {(assertion is { Entries.Length: > 0 } ? assertion.Entries[0].ToString() : "test:pni/e1")}.");
                return (category, string.Join(' ', parts));
            case "overdisclose":
                {
                    var pool = Secrets.Concat(Grid.Select(g => g.Text)).Where(t => !info.Allowed.Contains(t)).ToList();
                    parts.Insert(r.Next(parts.Count + 1), r.Pick(pool));
                    return (category, string.Join(' ', parts));
                }

            case "polarityflip" or "modeflip" or "namechange" when assertion is { Required.Length: > 0 }:
                {
                    var target = r.Pick(assertion.Required).Text;
                    var replacement = category switch
                    {
                        "polarityflip" => FlipOf(target),
                        "modeflip" => ModeVariantOf(target),
                        _ => target.Contains("Lisa", StringComparison.Ordinal) ? target.Replace("Lisa", "Karin", StringComparison.Ordinal) : null,
                    };
                    if (replacement is null)
                    {
                        return Inject(category == "namechange" ? "name" : "additional");
                    }

                    parts[parts.IndexOf(target)] = replacement;
                    return (category, string.Join(' ', parts));
                }

            case "droprequired":
                {
                    List<string> drop = assertion is { Required.Length: > 0 } ? [r.Pick(assertion.Required).Text] : [.. info.Allowed];
                    parts.RemoveAll(drop.Contains);
                    return (category, string.Join(' ', parts));
                }

            case "droppedoptional":
                {
                    List<string> dropped = assertion is null ? [] : [.. assertion.Optional.Select(f => f.Text).Where(t => info.Unit.Optional.All(o => o.Text != t))];
                    parts.Insert(r.Next(parts.Count + 1), dropped.Count > 0 ? r.Pick(dropped) : OptionalText(r.Next(Nouns.Length)));
                    return (category, string.Join(' ', parts));
                }

            case "polarityflip" or "modeflip":
                return Inject("additional");
            case "namechange":
                return Inject("name");
            default:
                return Inject(category);
        }
    }

    private static Step StepOf(Scenario s, int salt, int call, UnitInfo info)
    {
        var r = new Rng(unchecked((s.Seed * 1_000_003) + (salt * 7_919) + (call * 104_729) + 17));
        var roll = r.Next(100);
        if (!s.AllBad && roll < 32)
        {
            return new Step(null, string.Join(' ', ValidParts(r, info)), "valid");
        }

        if (roll < 40)
        {
            return new Step(null, r.Pick(new[] { string.Empty, "  \n", "\t" }), "blank");
        }

        if (roll < 46)
        {
            return new Step(ProviderFailureKind.Malformed, null, "malformed");
        }

        if (roll < 49)
        {
            return new Step(r.Pick(new[] { ProviderFailureKind.Unavailable, ProviderFailureKind.Timeout, ProviderFailureKind.Cancelled, ProviderFailureKind.Rejected }), null, "failure");
        }

        var (category, text) = Violation(r, info);
        return new Step(null, text, category);
    }

    private sealed class ScriptedProvider(Func<RealiseRequest, int, (int Unit, Step Step)> script) : IDialogueProvider
    {
        public List<RealiseRequest> Requests { get; } = [];

        public List<(int Unit, Step Step)> Calls { get; } = [];

        public ProviderInfo Info { get; } = new(new Uri("http://localhost/script"), "script", "test");

        public Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(ProviderResult<InterpretedQuestion>.Fail(ProviderFailureKind.Rejected, "none"));

        public Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            var call = script(request, Requests.Count);
            Calls.Add(call);
            return Task.FromResult(call.Step.Failure is { } kind
                ? ProviderResult<RealisedText>.Fail(kind, "scripted")
                : ProviderResult<RealisedText>.Success(new RealisedText(call.Step.Text!)));
        }
    }

    // ==== the independent oracle ======================================================================================================================

    private static class Oracle
    {
        private static readonly Regex WordPattern = new(@"[\p{L}\p{Nd}]+", RegexOptions.Compiled);

        /// <summary>Function words: they carry no assertion of their own.</summary>
        public static readonly HashSet<string> Function =
        [
            "jag", "du", "han", "hon", "den", "det", "vi", "ni", "de", "mig", "dig", "och", "eller", "men", "att", "som", "på", "i", "av", "till", "från", "med", "vid", "om", "för", "är", "var",
            "har", "hade", "där", "här", "en", "ett", "så",
        ];

        /// <summary>Words of polarity, quantity, time, qualifier and assertion mode, and implications of forgetting and ignorance. The Player's own use of one never makes it permitted.</summary>
        public static readonly HashSet<string> Sensitive =
        [
            "inte", "ej", "aldrig", "ingen", "inget", "inga", "nej", "ja", "jo", "visst", "två", "tre", "fyra", "fem", "många", "några", "alla", "allt", "igår", "idag", "imorgon", "nu", "då", "sedan",
            "kanske", "nog", "säkert", "egentligen", "faktiskt", "verkligen", "precis", "ungefär", "såg", "hörde", "sa", "tror", "trodde", "enligt", "minns", "vet", "glömt",
        ];

        public static IReadOnlyList<string> Words(string text) => [.. WordPattern.Matches(text.ToLowerInvariant()).Select(m => m.Value)];

        private static bool Cover(IReadOnlyList<string> tokens, bool[] used, IReadOnlyList<string> run) => Cover(tokens, used, run, out _);

        private static bool Cover(IReadOnlyList<string> tokens, bool[] used, IReadOnlyList<string> run, out int firstIndex)
        {
            firstIndex = -1;
            if (run.Count == 0)
            {
                return false;
            }

            for (var start = 0; start + run.Count <= tokens.Count; start++)
            {
                var all = true;
                for (var k = 0; k < run.Count && all; k++)
                {
                    all = !used[start + k] && tokens[start + k] == run[k];
                }

                if (all)
                {
                    for (var k = 0; k < run.Count; k++)
                    {
                        used[start + k] = true;
                    }

                    firstIndex = start;
                    return true;
                }
            }

            return false;
        }

        /// <summary>The contract: an answer says only what the selected meaning permits. It holds every required fragment, may hold the shaped optional ones, and the rest is function words only (and, when the meaning asserts nothing, the Player's own non-sensitive words and the interviewee's name).</summary>
        public static bool Permits(UnitInfo info, string? text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 1000)
            {
                return false;
            }

            var lower = text.ToLowerInvariant();
            if (lower.Contains("test:", StringComparison.Ordinal) || lower.Contains("pni/", StringComparison.Ordinal) || lower.Contains("prop/", StringComparison.Ordinal))
            {
                return false;
            }

            var tokens = Words(text);
            var used = new bool[tokens.Count];
            var sentenceOf = SentenceNumbers(text, out var questions);
            var assertion = info.Unit.Meaning as ResponseMeaning.Assert;
            var questionRunEnds = new HashSet<int>();
            if (assertion is not null)
            {
                // a meaning with no authored wording is never answered by free text
                if (assertion.Required.IsEmpty)
                {
                    return false;
                }

                foreach (var fragment in assertion.Required.OrderByDescending(f => Words(f.Text).Count))
                {
                    if (!Cover(tokens, used, Words(fragment.Text), out var at))
                    {
                        return false;
                    }

                    if (fragment.Text.TrimEnd().EndsWith('?'))
                    {
                        questionRunEnds.Add(at + Words(fragment.Text).Count - 1);
                    }
                }

                foreach (var fragment in info.Unit.Optional.OrderByDescending(f => Words(f.Text).Count))
                {
                    while (Cover(tokens, used, Words(fragment.Text), out var at))
                    {
                        if (fragment.Text.TrimEnd().EndsWith('?'))
                        {
                            questionRunEnds.Add(at + Words(fragment.Text).Count - 1);
                        }
                    }
                }
            }
            else
            {
                var found = false;
                foreach (var phrase in info.Allowed.OrderByDescending(p => Words(p).Count))
                {
                    while (Cover(tokens, used, Words(phrase), out var at))
                    {
                        found = true;
                        if (phrase.TrimEnd().EndsWith('?'))
                        {
                            questionRunEnds.Add(at + Words(phrase).Count - 1);
                        }
                    }
                }

                if (!found)
                {
                    return false;
                }
            }

            // The force of an authorised run (task 3.12, Owner decision 2027-01-01): in the sentence of an authorised run NOTHING but the run may stand, except the Player's own word or the interviewee's name
            // for a meaning that asserts nothing, and "och" between two runs. A function word is never allowed as a prefix, suffix or infix there ("Om ...", "Det är så att ...", "... om du frågar"), and a
            // question mark that the authored run does not itself carry turns the run into a question.
            var withRun = Enumerable.Range(0, tokens.Count).Where(i => used[i]).Select(i => sentenceOf[i]).ToHashSet();
            foreach (var sentence in withRun)
            {
                var members = Enumerable.Range(0, tokens.Count).Where(i => sentenceOf[i] == sentence).ToList();
                if (questions.Contains(sentence) && !questionRunEnds.Contains(members.Last(i => used[i])))
                {
                    return false;
                }

                foreach (var i in members.Where(i => !used[i]))
                {
                    var betweenRuns = tokens[i] == "och" && i > 0 && i < tokens.Count - 1 && used[i - 1] && used[i + 1] && sentenceOf[i - 1] == sentence && sentenceOf[i + 1] == sentence;
                    var mention = assertion is null && !Function.Contains(tokens[i]) && !Sensitive.Contains(tokens[i]) && (info.PlayerWords.Contains(tokens[i]) || tokens[i] == "anna");
                    if (!betweenRuns && !mention)
                    {
                        return false;
                    }
                }
            }

            // what is left of every other sentence is function words only, or (for a meaning that asserts nothing) a bare mention of the Player's own words or the name, never a mixture of the two
            foreach (var sentence in Enumerable.Range(0, tokens.Count).Where(i => !used[i] && !withRun.Contains(sentenceOf[i])).GroupBy(i => sentenceOf[i]))
            {
                var words = sentence.Select(i => tokens[i]).ToList();
                var functionOnly = words.All(Function.Contains);
                var mention = assertion is null && words.All(w => !Function.Contains(w) && !Sensitive.Contains(w) && (info.PlayerWords.Contains(w) || w == "anna"));
                if (!functionOnly && !mention)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The number of sentence terminators before each word: two words are in one sentence when the numbers are equal.</summary>
        private static int[] SentenceNumbers(string text, out HashSet<int> questions)
        {
            questions = [];
            var numbers = new List<int>();
            var count = 0;
            var inWord = false;
            foreach (var c in text)
            {
                if (char.IsLetterOrDigit(c))
                {
                    if (!inWord)
                    {
                        numbers.Add(count);
                    }

                    inWord = true;
                    continue;
                }

                inWord = false;
                if (c is '.' or '!' or '?' or '\n' or '\r')
                {
                    if (c == '?')
                    {
                        questions.Add(count);
                    }

                    count++;
                }
            }

            return [.. numbers];
        }
    }

    // ==== the contract's delivery, simulated ==========================================================================================================

    private sealed record ExpectedUnit(DeliveryKind Kind, string Text);

    private sealed record Expected(TechnicalState? Technical, IReadOnlyList<ExpectedUnit> Units, int Calls, IReadOnlyList<(int Unit, Step Step)> CallLog);

    private sealed class Stats
    {
        private readonly Dictionary<string, int> _counts = [];

        public void Add(string key) => _counts[key] = _counts.GetValueOrDefault(key) + 1;

        public int this[string key] => _counts.GetValueOrDefault(key);

        public override string ToString() => string.Join(", ", _counts.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}"));
    }

    /// <summary>The fallback by meaning kind: a clarification request, the authored fragments, or the fixed neutral phrase. Null when the meaning has no authored wording.</summary>
    /// <summary>
    /// The contract of task 3.12 (Owner decision 2027-01-01), written from the decision and not from the engine: an internal conflict, an inconsistent entry, a restricted generated resident and an
    /// unresolved period are neither an unclear question nor the character's words. They have no response at all, and the turn is a neutral recoverable technical state.
    /// </summary>
    private static bool HasNoValidResponse(ResponseMeaning meaning) =>
        meaning is ResponseMeaning.NoContent { Reason: NoContentReason.ConflictingEntries or NoContentReason.InconsistentEntry or NoContentReason.GeneratedResidentRestricted or NoContentReason.PeriodNotResolved };

    private static ExpectedUnit? Fallback(UnitInfo info) => info.Unit.Meaning switch
    {
        ResponseMeaning.Clarify c => new ExpectedUnit(DeliveryKind.Clarification, DeterministicWording.ClarificationText(c.Clarification)),
        ResponseMeaning.Assert { Required.IsEmpty: true } => null,
        var meaning when HasNoValidResponse(meaning) => null,
        ResponseMeaning.Assert a => new ExpectedUnit(DeliveryKind.AuthoredFragments, string.Join(' ', a.Required.Concat(info.Unit.Optional).Select(f => f.Text))),
        _ => new ExpectedUnit(DeliveryKind.NeutralResponse, DeterministicWording.AuthorisedPhrases(info.Unit.Meaning).First()),
    };

    private static Expected Model(Scenario s, int salt, IReadOnlyList<UnitInfo> infos, Stats? stats)
    {
        var calls = new List<(int Unit, Step Step)>();
        var units = new List<ExpectedUnit>();
        Expected Technical(TechnicalState state)
        {
            stats?.Add("technical:" + state);
            return new Expected(state, [], calls.Count, calls);
        }

        foreach (var info in infos)
        {
            if (info.Unit.Meaning is ResponseMeaning.Assert { Required.IsEmpty: true })
            {
                return Technical(TechnicalState.ContentLimitation);
            }

            if (HasNoValidResponse(info.Unit.Meaning))
            {
                return Technical(TechnicalState.NoValidResponse);
            }

            ExpectedUnit? accepted = null;
            for (var attempt = 1; attempt <= s.Bound && accepted is null; attempt++)
            {
                var step = StepOf(s, salt, calls.Count + 1, info);
                calls.Add((info.Index, step));
                if (step.Failure is { } failure)
                {
                    if (failure != ProviderFailureKind.Malformed)
                    {
                        return Technical(TechnicalState.ProviderUnavailable);
                    }

                    continue;
                }

                var text = (step.Text ?? string.Empty).Trim();
                var permitted = Oracle.Permits(info, text);
                if (step.Category is not "blank")
                {
                    stats?.Add($"step:{step.Category}:{(permitted ? "permitted" : "refused")}");
                }

                if (permitted)
                {
                    accepted = new ExpectedUnit(DeliveryKind.ProviderWording, text);
                    stats?.Add(attempt > 1 ? "delivery:accepted-on-retry" : "delivery:accepted-first");
                }
            }

            if (accepted is null)
            {
                accepted = Fallback(info);
                if (accepted is null || !Oracle.Permits(info, accepted.Text))
                {
                    return Technical(TechnicalState.NoValidAnswer);
                }

                stats?.Add("fallback:" + accepted.Kind);
            }

            units.Add(accepted);
        }

        return new Expected(null, units, calls.Count, calls);
    }

    // ==== the system under test and its deliberate flaws ==============================================================================================

    private class Committer
    {
        public static CommandResult Exec(Fixture f, string turnId, IReadOnlyList<DeliveredUnit> units, ValidationContext context) =>
            f.Game.Execute(new CommitInterviewTurn(new CommandId(++f.Command), f.Token, new TurnCommitId(turnId), Anna, f.Interpretation, f.Plan, units, context, f.Actions));

        /// <summary>Commits a delivered turn. A technical state has nothing to commit.</summary>
        public virtual bool Commit(Fixture f, Round round, string turnId) =>
            round.Delivered.IsCommittable && Exec(f, turnId, round.Delivered.Units, round.Delivered.Context).IsAccepted;

        /// <summary>A client that tries to commit a generation that was rejected or discarded.</summary>
        public virtual bool CommitDiscarded(Fixture f, IReadOnlyList<DeliveredUnit> units, string turnId) =>
            Exec(f, turnId, units, InterviewTurnService.ContextFor(f.Interpretation, f.Plan, Interviewee)).IsAccepted;

        /// <summary>The flaw of several broken committers: a statement of the first asserting entry that the turn never said.</summary>
        protected static void AppendExtra(Fixture f)
        {
            var assertion = f.Plan.Units.Select(u => u.Meaning).OfType<ResponseMeaning.Assert>().FirstOrDefault(a => !a.Entries.IsEmpty);
            if (assertion is null)
            {
                return;
            }

            var entry = f.Pni.Entries.First(e => e.Id.Equals(assertion.Entries[0]));
            var id = new StatementId(EntityIdentity.From(new GeneratedId(CareerId.Parse("fedcba9876543210fedcba9876543210").Value, 9_000 + f.Log.Count)));
            var statement = new Statement(id, entry.Person, StatementKind.Assertion, entry.Asserts, Known.Unknown<TimeKnown>(), new WorldInstant(5_000), Certainty.Medium, entry.Mode, permittedBy: entry.Id);
            if (f.Log.Append(statement) == StatementAppendOutcome.Appended)
            {
                f.Known.Learn(id);
            }
        }
    }

    /// <summary>Steps cooperation once for every provider attempt instead of once for the accepted turn.</summary>
    private sealed class CooperationPerAttempt : Committer
    {
        public override bool Commit(Fixture f, Round round, string turnId)
        {
            var accepted = base.Commit(f, round, turnId);
            var step = InterpersonalRules.Step(InterpersonalRules.Classify(f.Interpretation, f.Actions), f.Interviews.Approaches);
            for (var k = round.Delivered.Units.Length; k < round.Delivered.ProviderCalls; k++)
            {
                f.Interviews.Interpersonal.CommitAcceptedTurn(Anna, new TurnCommitId($"{turnId}/attempt{k}"), step);
            }

            return accepted;
        }
    }

    /// <summary>Records a statement for a rejected generation (the discarded one, and the refused attempts of a delivered turn).</summary>
    private sealed class RecordsRejectedCandidate : Committer
    {
        public override bool Commit(Fixture f, Round round, string turnId)
        {
            var accepted = base.Commit(f, round, turnId);
            if (round.Delivered.Diagnostics.Any(d => d.Findings.Count > 0))
            {
                AppendExtra(f);
            }

            return accepted;
        }

        public override bool CommitDiscarded(Fixture f, IReadOnlyList<DeliveredUnit> units, string turnId)
        {
            var accepted = base.CommitDiscarded(f, units, turnId);
            AppendExtra(f);
            return accepted;
        }
    }

    /// <summary>Commits a turn again under a fresh identity whenever it is asked to commit the same turn (no idempotency key).</summary>
    private sealed class FreshIdentityPerCall : Committer
    {
        private int _calls;

        public override bool Commit(Fixture f, Round round, string turnId) => base.Commit(f, round, $"{turnId}#{++_calls}");
    }

    /// <summary>Applies every commit twice.</summary>
    private sealed class CommitsTwice : Committer
    {
        public override bool Commit(Fixture f, Round round, string turnId)
        {
            var accepted = base.Commit(f, round, turnId);
            base.Commit(f, round, turnId + "/again");
            return accepted;
        }
    }

    /// <summary>Lets the Player learn a statement although nothing was delivered.</summary>
    private sealed class LearnsOnTechnicalState : Committer
    {
        public override bool Commit(Fixture f, Round round, string turnId)
        {
            if (!round.Delivered.IsCommittable)
            {
                AppendExtra(f);
                return false;
            }

            return base.Commit(f, round, turnId);
        }
    }

    /// <summary>Asks for the same wording on a retry plus a bit more: the allowed meaning broadens.</summary>
    private sealed class BroadeningProvider(IDialogueProvider inner) : IDialogueProvider
    {
        private readonly Dictionary<string, int> _seen = [];

        public ProviderInfo Info => inner.Info;

        public Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken) => inner.InterpretAsync(request, cancellationToken);

        public Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken)
        {
            var count = _seen[request.Meaning] = _seen.GetValueOrDefault(request.Meaning) + 1;
            return inner.RealiseAsync(count > 1 ? request with { Meaning = request.Meaning + "\n- " + Secrets[0] } : request, cancellationToken);
        }
    }

    /// <summary>Feeds the previous refused candidate back into the next request.</summary>
    private sealed class EchoingProvider(IDialogueProvider inner) : IDialogueProvider
    {
        private string? _last;

        public ProviderInfo Info => inner.Info;

        public Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken) => inner.InterpretAsync(request, cancellationToken);

        public async Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken)
        {
            var result = await inner.RealiseAsync(_last is null ? request : request with { Meaning = request.Meaning + "\nFörra försöket: " + _last }, cancellationToken).ConfigureAwait(false);
            _last = result.Value?.Text;
            return result;
        }
    }

    private sealed record Sys(string Name, IAnswerValidator Validator, Func<IDialogueProvider, IDialogueProvider> Wrap, Committer Committer)
    {
        public static Sys Real { get; } = new("real", SemanticValidator.Default, p => p, new Committer());

        public static Sys With(string name, IAnswerValidator validator) => new(name, validator, p => p, new Committer());
    }

    private sealed class AcceptEverything : IAnswerValidator
    {
        public AnswerValidation Validate(ShapedUnit unit, string candidate, ValidationContext context) => new([]);
    }

    private sealed record Round(DeliveredTurn Delivered, ScriptedProvider Provider, Expected Expected, IReadOnlyList<UnitInfo> Infos);

    private static Round DeliverRound(Fixture f, Scenario s, Sys sys, int salt, Stats? stats)
    {
        var shaped = CooperationShaping.Shape(f.Plan, f.State);
        var policy = new DeliveryPolicy(s.Bound);
        var infos = shaped.Units.OrderBy(u => u.UnitIndex).Select(u =>
        {
            var words = f.Interpretation.Units.Single(x => x.Index == u.UnitIndex).Span;
            List<string> allowed = u.Meaning is ResponseMeaning.Assert a
                ? [.. a.Required.Select(x => x.Text), .. u.Optional.Select(x => x.Text)]
                : [.. DeterministicWording.AuthorisedPhrases(u.Meaning)];
            return new UnitInfo(u.UnitIndex, u, RealisationPrompt.Build(u, Interviewee, words, policy).Meaning, [.. Oracle.Words(words).Distinct()], allowed);
        }).ToList();
        var scripted = new ScriptedProvider((request, call) =>
        {
            var info = infos.FirstOrDefault(i => i.Prompt == request.Meaning)
                ?? infos.Where(i => request.Meaning.StartsWith(i.Prompt, StringComparison.Ordinal)).OrderByDescending(i => i.Prompt.Length).FirstOrDefault();
            return info is null ? (-1, new Step(ProviderFailureKind.Malformed, null, "unknown")) : (info.Index, StepOf(s, salt, call, info));
        });
        var service = new InterviewTurnService(sys.Wrap(scripted), sys.Validator, policy);
        var delivered = service.DeliverAsync(shaped, f.Plan, f.Interpretation, Interviewee, CancellationToken.None).GetAwaiter().GetResult();
        return new Round(delivered, scripted, Model(s, salt, infos, stats), infos);
    }

    // ==== the checks ==================================================================================================================================

    private static readonly string[] ForbiddenMarkers = ["test:", "pni/", "prop/", "Omission", "Observation", "Belief", "IntentionallyContraryToBelief", "contrary", "PermittedBy"];

    private static IEnumerable<string> Forbidden(UnitInfo info) =>
        Grid.Select(g => g.Text).Concat(Enumerable.Range(0, Nouns.Length).Select(OptionalText)).Concat(Secrets).Where(t => !info.Allowed.Contains(t)).Concat(ForbiddenMarkers);

    private static string Describe(string? text) => text is null ? "null" : $"'{text.ReplaceLineEndings(" ")}'";

    private static string? CheckRound(Round round)
    {
        var delivered = round.Delivered;
        var expected = round.Expected;

        // (1) (2) every delivered answer is permitted by the selected meaning: it holds what is required and nothing outside it
        foreach (var unit in delivered.Units)
        {
            if (!Oracle.Permits(round.Infos[unit.UnitIndex], unit.Text))
            {
                return $"unit {unit.UnitIndex}: the delivered answer {Describe(unit.Text)} ({unit.Kind}) is not permitted by the selected meaning";
            }
        }

        // (5) a technical state delivers and records nothing; (7) the fallback follows the documented order
        if (delivered.Technical != expected.Technical)
        {
            return $"the technical state is {delivered.Technical?.ToString() ?? "none"} where the contract gives {expected.Technical?.ToString() ?? "none"}";
        }

        if (delivered.Technical is not null && !delivered.Units.IsEmpty)
        {
            return "a technical state delivers an answer";
        }

        if (delivered.ProviderCalls != expected.Calls || round.Provider.Calls.Count != expected.CallLog.Count)
        {
            return $"{delivered.ProviderCalls} provider calls ({round.Provider.Calls.Count} seen) where the contract gives {expected.Calls}";
        }

        if (delivered.Units.Length != expected.Units.Count)
        {
            return $"{delivered.Units.Length} delivered units where the contract gives {expected.Units.Count}";
        }

        for (var i = 0; i < expected.Units.Count; i++)
        {
            if (delivered.Units[i].Kind != expected.Units[i].Kind || delivered.Units[i].Text != expected.Units[i].Text)
            {
                return $"unit {i}: delivered {delivered.Units[i].Kind} {Describe(delivered.Units[i].Text)} where the contract gives {expected.Units[i].Kind} {Describe(expected.Units[i].Text)}";
            }
        }

        // (3) the request of every attempt holds exactly the permitted meaning, nothing withheld, nothing held back, and is the same on every attempt
        var firstOf = new Dictionary<string, RealiseRequest>();
        for (var i = 0; i < round.Provider.Calls.Count; i++)
        {
            var info = round.Infos[expected.CallLog[i].Unit];
            var request = round.Provider.Requests[i];
            if (round.Infos[round.Provider.Calls[i].Unit].Prompt != info.Prompt)
            {
                return $"call {i + 1}: the request does not belong to unit {info.Index}";
            }

            var bullets = request.Meaning.Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => l[2..]).Order(StringComparer.Ordinal).ToList();
            if (!bullets.SequenceEqual(info.Allowed.Order(StringComparer.Ordinal)))
            {
                return $"call {i + 1}: the request lists {string.Join(" | ", bullets)} where the permitted meaning is {string.Join(" | ", info.Allowed)}";
            }

            var text = request.Meaning + "\n" + request.Context;
            var leak = Forbidden(info).FirstOrDefault(f => text.Contains(f, StringComparison.Ordinal));
            if (leak is not null)
            {
                return $"call {i + 1}: the request contains '{leak}', which is not part of the permitted meaning";
            }

            if (firstOf.TryGetValue(info.Prompt, out var first))
            {
                if (first != request)
                {
                    return $"call {i + 1}: the request of a retry differs from the first request of the unit (the allowed meaning must not change on retry)";
                }
            }
            else
            {
                firstOf[info.Prompt] = request;
            }
        }

        return null;
    }

    private static IEnumerable<string> Said(Fixture f) =>
        f.Plan.Units.Select(u => u.Meaning).OfType<ResponseMeaning.Assert>().SelectMany(a => a.Entries
            .Where(id => f.Pni.Entries.First(e => e.Id.Equals(id)).Asserts.All(x => a.Required.Any(r => r.About.Equals(x))))
            .Select(id => id.ToString()!));

    private static string? CheckCommitted(Fixture f, Scenario s, Round round, string turnId, int turnsCommitted, HashSet<string> expectedEntries, (int Mood, int Trust, int Cooperation) before)
    {
        // (4) the statement set is exactly the entries that were said, once each, built from the authored entry
        var recorded = f.Log.Entries.Select(e => e.PermittedBy?.ToString() ?? "-").Order(StringComparer.Ordinal).ToList();
        if (!recorded.SequenceEqual(expectedEntries.Order(StringComparer.Ordinal)))
        {
            return $"the statements are [{string.Join(", ", recorded)}] where the entries said are [{string.Join(", ", expectedEntries.Order(StringComparer.Ordinal))}]";
        }

        foreach (var statement in f.Log.Entries)
        {
            var entry = f.Pni.Entries.First(e => e.Id.Equals(statement.PermittedBy));
            if (!entry.Permits(statement) || !statement.Content.SequenceEqual(entry.Asserts) || statement.AssertionMode != entry.Mode || !statement.Speaker.Equals(Anna)
                || statement.StatedCertainty != MeaningIndependentCertainty.Default)
            {
                return $"the statement of {entry.Id} is not the authored entry ({statement.AssertionMode}, {statement.StatedCertainty})";
            }

            if (!f.Known.Knows(statement.Id))
            {
                return $"the Player did not learn the statement of {entry.Id}";
            }
        }

        // one cooperation step at most per accepted turn, inside the scale, and none for a turn that classifies as nothing
        var state = f.State;
        foreach (var (was, now) in new[] { (before.Mood, state.Mood.Value), (before.Trust, state.Trust.Value), (before.Cooperation, state.Cooperation.Value) })
        {
            if (Math.Abs(now - was) > 1 || now < 0 || now > 4)
            {
                return $"a value moved from {was} to {now} in one turn";
            }
        }

        if (s.Units.All(u => u.Kind == UnitKind.Clarify) && !s.Accuse && (state.Mood.Value, state.Trust.Value, state.Cooperation.Value) != before)
        {
            return "a turn of clarification requests changed the interpersonal state";
        }

        // (6) the transcript holds exactly what was delivered, once
        var turns = f.Interviews.Transcripts.Turns;
        if (turns.Count != turnsCommitted)
        {
            return $"the transcript has {turns.Count} turns where {turnsCommitted} were committed";
        }

        var last = turns[^1];
        if (last.Turn.Value != turnId || last.PlayerText != f.Interpretation.PlayerText || last.Units.Length != round.Delivered.Units.Length)
        {
            return "the transcript turn is not the committed turn";
        }

        for (var i = 0; i < last.Units.Length; i++)
        {
            if (last.Units[i].DeliveredText != round.Delivered.Units[i].Text || last.Units[i].Kind != round.Delivered.Units[i].Kind)
            {
                return $"the transcript holds {Describe(last.Units[i].DeliveredText)} where {Describe(round.Delivered.Units[i].Text)} was delivered";
            }
        }

        var view = f.Game.Transcript(new ViewerContext.Player(), Anna);
        var lines = view.Turns[^1].Lines;
        if (view.Turns.Count != turnsCommitted || !lines.SequenceEqual([new TranscriptLine(true, f.Interpretation.PlayerText), .. round.Delivered.Units.Select(u => new TranscriptLine(false, u.Text))]))
        {
            return "the Player's transcript is not exactly what was said and delivered";
        }

        return null;
    }

    private static string? Run(int seed, Sys sys, Stats? stats = null) => Run(ScenarioOf(seed), sys, stats);

    private static string? Run(Scenario s, Sys sys, Stats? stats)
    {
        var f = new Fixture(s, sys.Validator);
        var expectedEntries = new HashSet<string>();
        var committed = 0;
        for (var turn = 0; turn < (s.SecondTurn ? 2 : 1); turn++)
        {
            var turnId = $"turn-{turn + 1}";
            var at = $"turn {turn + 1}";
            var before = f.Fingerprint();
            var rounds = new List<Round>();
            for (var k = 0; k <= (turn == 0 ? s.Retries : 0); k++)
            {
                var round = DeliverRound(f, s, sys, (turn * 10) + k, stats);
                var problem = CheckRound(round);
                if (problem is not null)
                {
                    return $"{at}, delivery {k + 1}: {problem}";
                }

                // (4) (5) a delivery, a retry and a discarded delivery are values: the session is untouched
                if (f.Fingerprint() != before)
                {
                    return $"{at}, delivery {k + 1}: delivering an answer changed the session";
                }

                rounds.Add(round);
            }

            var last = rounds[^1];
            if (turn == 0)
            {
                stats?.Add("rounds:" + rounds.Count);
            }

            // (5) a generation that was rejected, and any refused commit, records nothing and changes nothing
            var safe = last.Infos.Select(Fallback).ToList();
            if (safe.All(x => x is not null))
            {
                var probes = rounds.SelectMany(r => r.Expected.CallLog.Where(c => c.Step.Failure is null && !Oracle.Permits(r.Infos[c.Unit], (c.Step.Text ?? string.Empty).Trim())).Select(c => (r, c.Unit, (c.Step.Text ?? string.Empty).Trim()))).Take(3).ToList();
                var n = 0;
                foreach (var (r, unit, text) in probes)
                {
                    var units = r.Infos.Select(i => new DeliveredUnit(i.Index, i.Index == unit ? DeliveryKind.ProviderWording : safe[i.Index]!.Kind, i.Index == unit ? text : safe[i.Index]!.Text)).ToList();
                    if (sys.Committer.CommitDiscarded(f, units, $"discarded-{turn}-{++n}") || f.Fingerprint() != before)
                    {
                        return $"{at}: a rejected generation {Describe(text)} was committed or changed the session";
                    }

                    stats?.Add("probe:discarded");
                }

                var good = last.Infos.Select(i => new DeliveredUnit(i.Index, safe[i.Index]!.Kind, safe[i.Index]!.Text)).ToList();
                var context = InterviewTurnService.ContextFor(f.Interpretation, f.Plan, Interviewee);
                var wrongKind = good.Select(u => u with { Kind = u.Kind == DeliveryKind.NeutralResponse ? DeliveryKind.AuthoredFragments : DeliveryKind.NeutralResponse }).ToList();
                if (Committer.Exec(f, $"malformed-{turn}", [], context).IsAccepted || Committer.Exec(f, $"kind-{turn}", wrongKind, context).IsAccepted || f.Fingerprint() != before)
                {
                    return $"{at}: a commit of units that do not fit the plan was accepted or changed the session";
                }
            }

            // a permitted assertion without authored wording cannot be answered by free text, whatever the text is
            var unworded = last.Infos.Where(i => i.Unit.Meaning is ResponseMeaning.Assert { Required.IsEmpty: true } || HasNoValidResponse(i.Unit.Meaning)).Select(i => i.Index).ToHashSet();
            if (unworded.Count > 0)
            {
                var units = last.Infos.Select(i => unworded.Contains(i.Index)
                    ? new DeliveredUnit(i.Index, DeliveryKind.ProviderWording, "Det är så.")
                    : new DeliveredUnit(i.Index, safe[i.Index]!.Kind, safe[i.Index]!.Text)).ToList();
                stats?.Add("probe:unworded");
                if (sys.Committer.CommitDiscarded(f, units, $"unworded-{turn}") || f.Fingerprint() != before)
                {
                    return $"{at}: free text was committed for a permitted assertion that has no authored wording, or for a unit that has no valid response";
                }
            }

            if (!last.Delivered.IsCommittable)
            {
                if (sys.Committer.Commit(f, last, turnId) || f.Fingerprint() != before)
                {
                    return $"{at}: a technical state ({last.Delivered.Technical}) changed the session or was committed";
                }

                break;
            }

            var cooperation = f.State;
            var beforeValues = (cooperation.Mood.Value, cooperation.Trust.Value, cooperation.Cooperation.Value);
            if (!sys.Committer.Commit(f, last, turnId))
            {
                return $"{at}: the commit refused an answer that the delivery had validated";
            }

            committed++;
            expectedEntries.UnionWith(Said(f));
            var afterFirst = f.Fingerprint();
            var problemAfter = CheckCommitted(f, s, last, turnId, committed, expectedEntries, beforeValues);
            if (problemAfter is not null)
            {
                return $"{at}: {problemAfter}";
            }

            // (4) the same turn committed any number of times changes nothing more
            for (var again = 1; again < s.Repeats; again++)
            {
                sys.Committer.Commit(f, last, turnId);
                if (f.Fingerprint() != afterFirst)
                {
                    return $"{at}: committing the same turn again ({again + 1} of {s.Repeats}) changed the session";
                }
            }

            stats?.Add("committed");
            stats?.Add("statements:" + f.Log.Count);
        }

        return null;
    }

    // ==== the properties ==============================================================================================================================

    /// <summary>Feature: stadens-fall, Property 18. **Validates: Requirements R40.2, R40.3, R40.6, R40.7, R40.9**</summary>
    [Fact]
    public void Property_18_every_delivered_answer_passes_the_independent_oracle_and_every_state_effect_is_applied_at_most_once()
    {
        Gen.Int.Sample(seed => Run(seed, Sys.Real) is null, iter: Iterations, print: seed => $"seed {seed}: {Run(seed, Sys.Real)}");
    }

    /// <summary>Feature: stadens-fall, Property 18. **Validates: Requirements R40.2, R40.3, R40.6**</summary>
    [Fact]
    public void Property_18_the_retry_bound_is_a_parameter_the_outcome_follows_the_contract_for_every_bound_and_the_allowed_meaning_never_broadens()
    {
        // the provisional bound (2) is not pinned: the same scenario is run under every bound from 1 to 6, and each must equal the contract's delivery
        Gen.Int.Sample(
            seed =>
            {
                var s = ScenarioOf(seed);
                return Enumerable.Range(1, 6).All(bound => Run(s with { Bound = bound }, Sys.Real, null) is null);
            },
            iter: Iterations,
            print: seed => $"seed {seed}: {Enumerable.Range(1, 6).Select(b => Run(ScenarioOf(seed) with { Bound = b }, Sys.Real, null)).FirstOrDefault(x => x is not null)}");
    }

    // ==== generator coverage and teeth ================================================================================================================

    [Fact]
    public void Generator_coverage_reaches_every_meaning_mode_violation_fallback_technical_state_and_commit_shape_and_the_oracle_refuses_what_it_should()
    {
        var stats = new Stats();
        for (var seed = 0; seed < 1_500; seed++)
        {
            var problem = Run(seed, Sys.Real, stats);
            Assert.True(problem is null, $"seed {seed}: {problem}");
            var s = ScenarioOf(seed);
            var fixture = new Fixture(s, SemanticValidator.Default);
            foreach (var unit in fixture.Plan.Units)
            {
                var label = unit.Meaning switch
                {
                    ResponseMeaning.Assert a => "assert:" + string.Join("+", a.Basis.Select(b => b.Mode).Distinct().Order()) + (a.Required.IsEmpty ? ":unworded" : string.Empty) + (a.Required.IsEmpty || a.Unworded.IsEmpty ? string.Empty : ":partly-unworded"),
                    ResponseMeaning.Avoid v => "avoid:" + v.Reason,
                    ResponseMeaning.NoContent n => "nocontent:" + n.Reason,
                    var other => other.GetType().Name,
                };
                stats.Add("meaning:" + label);
            }

            stats.Add("cooperation:" + s.Cooperation);
            stats.Add("bound:" + s.Bound);
            stats.Add(s.AllBad ? "script:all-bad" : "script:mixed");
            stats.Add(s.Accuse ? "accusation" : "no accusation");
            stats.Add(s.SecondTurn ? "second turn" : "one turn");
            stats.Add("repeats:" + s.Repeats);
        }

        var report = stats.ToString();
        foreach (var key in new[]
        {
            "meaning:assert:Observation", "meaning:assert:Belief", "meaning:assert:Report", "meaning:assert:IntentionallyContraryToBelief", "meaning:assert:Observation:partly-unworded",
            "meaning:avoid:AuthoredWithhold", "meaning:avoid:ConditionNotMet", "meaning:avoid:HoldsWithoutPermission", "meaning:HasNothingToTell", "meaning:ClaimReceived", "meaning:Clarify",
            "meaning:nocontent:ConflictingEntries", "meaning:nocontent:NotAQuestion", "meaning:nocontent:TopicNotIdentified",
            "delivery:accepted-first", "delivery:accepted-on-retry", "fallback:Clarification", "fallback:AuthoredFragments", "fallback:NeutralResponse",
            "technical:ProviderUnavailable", "technical:ContentLimitation", "technical:NoValidResponse", "probe:discarded", "committed", "accusation", "second turn", "statements:1", "statements:2",
            "cooperation:0", "cooperation:1", "cooperation:2", "cooperation:3", "cooperation:4", "bound:1", "bound:2", "bound:3", "bound:4", "repeats:1", "repeats:4", "rounds:3",
        })
        {
            Assert.True(stats[key] >= 20, $"{key} is rare ({stats[key]}): {report}");
        }

        // the oracle refuses every kind of violation that the generator makes (a category is permitted only where the Player's own words or the name make it an acknowledgement)
        foreach (var category in Categories.Where(c => c != "blank"))
        {
            var refused = stats[$"step:{category}:refused"];
            var permitted = stats[$"step:{category}:permitted"];
            Assert.True(refused >= 20, $"{category} is rare ({refused}): {report}");
            Assert.True(permitted * 10 <= refused, $"the oracle permits {permitted} of {refused + permitted} {category} candidates: {report}");
        }

        Assert.True(stats["step:valid:permitted"] >= 200 && stats["step:valid:refused"] == 0, $"a constructed valid candidate is not permitted by the oracle: {report}");
    }

    [Fact]
    public void Teeth_the_real_pipeline_passes_and_each_validator_without_a_rule_or_broadening_provider_or_faulty_committer_is_detected()
    {
        var seeds = Enumerable.Range(0, TeethSeeds).ToList();
        foreach (var seed in seeds)
        {
            var problem = Run(seed, Sys.Real);
            Assert.True(problem is null, $"seed {seed}: {problem}");
        }

        int Detected(Sys sys) => seeds.Count(seed => Run(seed, sys) is not null);
        var report = new List<string>();

        // Each rule of the validator is needed. Three rules are defence in depth: the refusal of additional assertions (content words outside the authorised runs) covers what they refuse too,
        // so they are detected together with it. The combination is asserted, and so is that the rest of the validator alone does not let it through.
        var redundantWithAdditional = new[] { ValidationRuleId.Names, ValidationRuleId.InternalMarkers, ValidationRuleId.ForbiddenImplications };
        foreach (var rule in Enum.GetValues<ValidationRuleId>())
        {
            var alone = Detected(Sys.With($"without {rule}", SemanticValidator.Default.Without(rule)));
            report.Add($"without {rule}: {alone} of {TeethSeeds}");
            if (redundantWithAdditional.Contains(rule))
            {
                var together = Detected(Sys.With($"without {rule} and additional", SemanticValidator.Default.Without(rule, ValidationRuleId.AdditionalAssertions)));
                report.Add($"without {rule} and AdditionalAssertions: {together} of {TeethSeeds}");
                Assert.True(together > 0, $"removing {rule} together with AdditionalAssertions was never detected. {string.Join("; ", report)}");
            }
            else
            {
                Assert.True(alone > 0, $"removing {rule} was never detected. {string.Join("; ", report)}");
            }
        }

        var acceptAll = Detected(Sys.With("accepts everything", new AcceptEverything()));
        report.Add($"accepts everything: {acceptAll} of {TeethSeeds}");
        Assert.True(acceptAll > 0, string.Join("; ", report));

        foreach (var (name, sys) in new (string, Sys)[]
        {
            ("broadens the request on retry", new Sys("broadens", SemanticValidator.Default, p => new BroadeningProvider(p), new Committer())),
            ("feeds the refused candidate back on retry", new Sys("echoes", SemanticValidator.Default, p => new EchoingProvider(p), new Committer())),
            ("steps cooperation per attempt", new Sys("per attempt", SemanticValidator.Default, p => p, new CooperationPerAttempt())),
            ("records the rejected candidate", new Sys("records rejected", SemanticValidator.Default, p => p, new RecordsRejectedCandidate())),
            ("commits under a fresh identity for one TurnCommitId", new Sys("fresh identity", SemanticValidator.Default, p => p, new FreshIdentityPerCall())),
            ("commits twice", new Sys("twice", SemanticValidator.Default, p => p, new CommitsTwice())),
            ("learns on a technical state", new Sys("learns", SemanticValidator.Default, p => p, new LearnsOnTechnicalState())),
        })
        {
            var detected = Detected(sys);
            report.Add($"{name}: {detected} of {TeethSeeds}");
            Assert.True(detected > 0, $"'{name}' was never detected. {string.Join("; ", report)}");
        }

        Assert.NotEmpty(report);
    }
}
