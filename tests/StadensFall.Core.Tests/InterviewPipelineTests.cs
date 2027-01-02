using System.Collections.Immutable;
using StadensFall.Application.Commands;
using StadensFall.Application.Dialogue;
using StadensFall.Application.Queries;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.10 [M02-W04]: semantic validation, bounded retry, fallbacks, the single commit and exact transcripts, with a scripted provider only (no model). Property 18 as a property test is task 3.11;
/// every API used here is a plain value or a pure function so that the property test can call it. Requirements R40.1 to R40.9, R40.13, R42.1 to R42.4, R9.13, R38.13, R38.14, R39.8, R39.9.
/// </summary>
public sealed class InterviewPipelineTests
{
    // ---- the fixture: one interviewee, one topic per kind of meaning ----

    private static readonly PropositionId Boat = Info.Prop("boat-at-jetty");
    private static readonly PropositionId Home = Info.Prop("anna-at-home");
    private static readonly PropositionId Key = Info.Prop("who-had-the-key");
    private static readonly PropositionId Secret = Info.Prop("the-secret");
    private static readonly PropositionId Rumour = Info.Prop("elin-wanted-to-leave");
    private static readonly PropositionId Kiosk = Info.Prop("anna-passed-the-kiosk");
    private static readonly PropositionId Hidden = Info.Prop("protected-topic");
    private static readonly PropositionId Hotel = Info.Prop("anna-at-hotel");

    private const string BoatText = "Jag såg båten vid bryggan.";
    private const string HomeText = "Jag var hemma hela kvällen.";
    private const string KeyText = "Jag tror att Karin hade nyckeln.";
    private const string KioskText = "Jag gick förbi kiosken.";
    private const string KioskOptional = "Det var ganska tyst där.";
    private const string HotelText = "Jag var på hotellet.";

    private sealed class Anna
    {
        private readonly Func<AssertionMode, Certainty?> _certaintyOf;

        public Anna(Func<AssertionMode, Certainty?>? certaintyOf = null)
        {
            _certaintyOf = certaintyOf ?? (_ => null);
            Reference = Info.Person("anna");
            Profile = new PersonProfile(Reference.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
            Knowledge = new KnowledgeState(Reference);
            Beliefs = new BeliefState(Reference);
            Knowledge.Grant(Info.Entry(Info.Yes(Boat)), Info.Assigned());
            Knowledge.Grant(Info.Entry(Info.Yes(Kiosk)), Info.Assigned());
            Knowledge.Grant(Info.Entry(Info.Yes(Rumour), InformationSourceKind.Communication), Info.Assigned());
            Knowledge.Grant(Info.Entry(Info.Yes(Secret)), Info.Assigned());
            Knowledge.Grant(Info.Entry(Info.Yes(Hotel)), Info.Assigned());
            Beliefs.Add(new BeliefEntry(Info.Entry(Info.Yes(Key), InformationSourceKind.Communication), Certainty.Medium));
            Boated = Add(Boat, AssertionMode.Observation, DisclosurePermission.Disclose, [Info.Yes(Boat)], [new SurfaceFragment(Info.Yes(Boat), BoatText)]);
            Lie = Add(Home, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [Info.Yes(Home)], [new SurfaceFragment(Info.Yes(Home), HomeText)], contraryTo: [Hotel], exemption: Info.Authored("test:cover/home"));
            Belief = Add(Key, AssertionMode.Belief, DisclosurePermission.Disclose, [Info.Yes(Key)], [new SurfaceFragment(Info.Yes(Key), KeyText)]);
            Withheld = Add(Secret, AssertionMode.Omission, DisclosurePermission.Withhold, []);
            Unworded = Add(Rumour, AssertionMode.Report, DisclosurePermission.Disclose, [Info.Yes(Rumour)], []);
            WithOptional = Add(Kiosk, AssertionMode.Observation, DisclosurePermission.Disclose, [Info.Yes(Kiosk)], [new SurfaceFragment(Info.Yes(Kiosk), KioskText), new SurfaceFragment(Info.Yes(Kiosk), KioskOptional, isOptional: true)]);
            Changed = Add(Hotel, AssertionMode.Observation, DisclosurePermission.Disclose, [Info.Yes(Hotel)], [new SurfaceFragment(Info.Yes(Hotel), HotelText)], change: Info.Event("change-hotel"));
        }

        /// <summary>The entry of a genuinely changed account (an authorised change of the earlier account). The full change-of-account mechanism is task 3.12.</summary>
        public PniEntry Changed { get; }

        public Reference<PersonKind> Reference { get; }

        public PersonProfile Profile { get; }

        public KnowledgeState Knowledge { get; }

        public BeliefState Beliefs { get; }

        public PermittedNarrativeInformation Pni { get; } = new();

        public PniEntry Boated { get; }

        public PniEntry Lie { get; }

        public PniEntry Belief { get; }

        public PniEntry Withheld { get; }

        public PniEntry Unworded { get; }

        public PniEntry WithOptional { get; }

        private int _count;

        private PniEntry Add(PropositionId topic, AssertionMode mode, DisclosurePermission permission, Assertion[] asserts, SurfaceFragment[]? surface = null, PropositionId[]? contraryTo = null, AuthoredId? exemption = null, EventId? change = null)
        {
            var entry = new PniEntry(new PniEntryId(Info.Authored($"test:pni/e{++_count}")), Reference, topic, mode, permission, PniAuthorship.AuthoredByMystery, asserts, null, contraryTo, exemption, change, surface ?? [], statedCertainty: _certaintyOf(mode));
            Assert.True(Pni.Add(entry));
            return entry;
        }

        public IntervieweeHoldings Holdings() => new(Profile, Knowledge, Beliefs, [], new StatementLog(), Pni);
    }

    private sealed class FixedClock : IWorldClock
    {
        public WorldInstant Now => new(5_000);
    }

    private sealed class Session
    {
        public Session(IAnswerValidator? validator = null, Anna? anna = null, IStatedCertaintySource? certainty = null)
        {
            Anna = anna ?? new Anna();
            Token = new SessionToken(Guid.Parse("55555555-5555-5555-5555-555555555555"));
            Log = new StatementLog();
            Known = new PlayerKnownStatements();
            Interviews = new InterviewState();
            Interviews.Interpersonal.Register(InterpersonalScale.Initial(Anna.Reference));
            Game = new GameSession(
                Token,
                new FixedClock(),
                new InvestigationState([]),
                Log,
                new SequentialGeneratedIdSource(CareerId.Parse("0123456789abcdef0123456789abcdef").Value),
                knownStatements: Known,
                authoredNarratives: new AuthoredNarrativeAccess(Anna.Pni.Entries),
                interviews: Interviews,
                answerValidator: validator,
                statedCertainty: certainty);
        }

        public Anna Anna { get; }

        public SessionToken Token { get; }

        public StatementLog Log { get; }

        public PlayerKnownStatements Known { get; }

        public InterviewState Interviews { get; }

        public GameSession Game { get; }

        public long Command { get; set; } = 1_000;

        public int Cooperation => Interviews.Interpersonal.For(Anna.Reference)!.Cooperation.Value;
    }

    private static ValidatedInterpretation Asked(string words = "Fråga", UnitIntent intent = UnitIntent.Question, ClarificationMeaning? clarification = null) =>
        new(words, [new QuestionUnit(0, words, intent, [], null, null, clarification)]);

    private static ResponsePlan PlanOf(Anna anna, ValidatedInterpretation interpretation, PropositionId? topic) =>
        ResponsePlanner.Plan(anna.Holdings(), interpretation, topic is null ? [] : [new TopicSelection(0, topic)]);

    private static ShapedUnit Shaped(ResponsePlan plan, InterpersonalState? state = null) => CooperationShaping.Shape(plan, state).Units[0];

    private static ShapedUnit ShapedFor(Anna anna, PropositionId topic) => Shaped(PlanOf(anna, Asked(), topic));

    private static AnswerValidation Validate(ShapedUnit unit, string text, ValidationContext? context = null) => SemanticValidator.Default.Validate(unit, text, context ?? new ValidationContext(["Fråga"], ["Anna"]));

    private static IEnumerable<FindingKind> Kinds(AnswerValidation validation) => validation.Findings.Select(f => f.Kind).Distinct();

    // ==== the semantic validator ==============================================================================================================

    [Fact]
    public void The_authored_fragment_and_a_neutral_phrase_for_each_meaning_are_valid()
    {
        var anna = new Anna();
        foreach (var topic in new[] { Boat, Home, Key, Kiosk })
        {
            var unit = ShapedFor(anna, topic);
            Assert.True(Validate(unit, DeterministicWording.FallbackText(unit)!).IsValid, topic.ToString());
        }

        foreach (var meaning in new ResponseMeaning[]
        {
            new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), new ResponseMeaning.HasNothingToTell(), new ResponseMeaning.ClaimReceived(),
            new ResponseMeaning.NoContent(NoContentReason.TopicNotIdentified), new ResponseMeaning.NoContent(NoContentReason.NotAQuestion),
            new ResponseMeaning.Clarify(new ClarificationMeaning(0, ClarificationReason.UnclearRequest, null)),
            new ResponseMeaning.Clarify(new ClarificationMeaning(0, ClarificationReason.AmbiguousReference, "Ragnar")),
        })
        {
            var unit = new ShapedUnit(0, meaning, [], ToneHints.Neutral);
            var text = DeterministicWording.FallbackText(unit)!;
            Assert.True(SemanticValidator.Default.Validate(unit, text, new ValidationContext(["Ragnar"])).IsValid, meaning.ToString());
        }
    }

    public static TheoryData<string, string, FindingKind> Violations => new()
    {
        { BoatText + " Det var inte Karin.", "polarity and name", FindingKind.PolarityChanged },
        { BoatText + " Nej.", "a yes or no word", FindingKind.PolarityChanged },
        { "Jag såg inte båten vid bryggan.", "polarity flipped inside the fragment", FindingKind.RequiredMeaningMissing },
        { BoatText + " Det var Karin.", "a name", FindingKind.NameNotAuthorised },
        { BoatText + " Det var igår.", "a time", FindingKind.TimeNotAuthorised },
        { BoatText + " Klockan 20:30.", "a clock time", FindingKind.TimeNotAuthorised },
        { BoatText + " Det var två båtar.", "a quantity", FindingKind.QuantityNotAuthorised },
        { BoatText + " Kanske.", "a hedge", FindingKind.QualifierNotAuthorised },
        { BoatText + " Det var säkert.", "a certainty word", FindingKind.QualifierNotAuthorised },
        { BoatText + " Jag tror det.", "a belief cue", FindingKind.AssertionModeChanged },
        { BoatText + " Det sa Lisa.", "a report cue", FindingKind.AssertionModeChanged },
        { BoatText + " Båten var röd.", "an additional assertion", FindingKind.AdditionalAssertion },
        { BoatText + " Jag minns inte mer.", "forgetting", FindingKind.ForbiddenImplication },
        { BoatText + " Det är en lögn.", "a lie indicator", FindingKind.ForbiddenImplication },
        { BoatText + " Se test:prop/boat-at-jetty.", "an internal identifier", FindingKind.InternalMarker },
        { "Det var en fin kväll.", "the required fragment missing", FindingKind.RequiredMeaningMissing },
        { "  ", "empty", FindingKind.Empty },
    };

    [Theory]
    [MemberData(nameof(Violations))]
    public void A_candidate_that_changes_or_adds_to_the_authorised_meaning_is_refused_with_its_finding(string text, string why, FindingKind expected)
    {
        var validation = Validate(ShapedFor(new Anna(), Boat), text);

        Assert.False(validation.IsValid, why);
        Assert.Contains(expected, Kinds(validation));
    }

    // ---- Owner decision 2027-01-01, point 7: semantic regressions. A matching vocabulary alone never establishes equivalence. ----

    private static ShapedUnit UnitWording(string authored)
    {
        var assertion = Info.Yes(Boat);
        var meaning = new ResponseMeaning.Assert(
            [new PniEntryId(Info.Authored("test:pni/regression"))],
            [assertion],
            [new AssertionBasis(assertion, AssertionMode.Observation, HeldAs.Knowledge, null, null, null, null, null)],
            [new SurfaceFragment(assertion, authored)],
            [],
            []);
        return new ShapedUnit(0, meaning, [], ToneHints.Neutral);
    }

    public static TheoryData<string, string, string> SemanticRegressions => new()
    {
        // swapped subject and object: the same words, a different claim
        { "Karin såg Lisa vid bryggan.", "Lisa såg Karin vid bryggan.", "swapped subject and object" },
        { "Karin såg Lisa vid bryggan.", "Karin såg Lisa vid bryggan. Lisa såg Karin vid bryggan.", "the authored claim with the swapped claim added" },
        { "Karin och Lisa såg Nils.", "Nils och Karin såg Lisa.", "a different permutation of the same names" },
        { "Karin såg Lisa vid bryggan.", "Karin vid bryggan såg Lisa.", "the same words in another order" },
        { "Karin såg Lisa vid bryggan.", "Lisa Karin såg bryggan vid.", "the authored words shuffled: a vocabulary match alone" },
        // negation added, removed or moved
        { "Jag såg Karin vid bryggan.", "Jag såg inte Karin vid bryggan.", "negation added" },
        { "Jag såg inte Karin vid bryggan.", "Jag såg Karin vid bryggan.", "negation removed" },
        { "Jag såg inte Karin vid bryggan.", "Jag såg Karin inte vid bryggan.", "negation moved" },
        { "Jag såg inte Karin vid bryggan.", "Inte såg jag Karin vid bryggan.", "negation moved to the front" },
        // source attribution: a report is not an observation and the reverse
        { "Lisa sa att båten låg vid bryggan.", "Jag såg att båten låg vid bryggan.", "a report worded as an observation" },
        { "Jag såg båten vid bryggan.", "Lisa sa att båten låg vid bryggan.", "an observation worded as a report" },
        { "Lisa sa att båten låg vid bryggan.", "Karin sa att båten låg vid bryggan.", "another source" },
        { "Jag såg båten vid bryggan.", "Jag hörde båten vid bryggan.", "another perception" },
        // changed certainty: a qualifier added, removed or swapped
        { "Jag såg båten vid bryggan.", "Jag såg säkert båten vid bryggan.", "certainty added inside the claim" },
        { "Jag såg båten vid bryggan.", "Kanske såg jag båten vid bryggan.", "a hedge added" },
        { "Jag såg båten vid bryggan.", "Jag såg båten vid bryggan, kanske.", "a hedge appended" },
        { "Kanske såg jag båten vid bryggan.", "Jag såg båten vid bryggan.", "a hedge removed" },
        { "Jag såg säkert båten vid bryggan.", "Jag såg båten vid bryggan.", "certainty removed" },
        { "Jag såg kanske båten vid bryggan.", "Jag såg säkert båten vid bryggan.", "a hedge replaced by certainty" },
    };

    [Theory]
    [MemberData(nameof(SemanticRegressions))]
    public void Regression_a_candidate_with_the_same_words_but_another_meaning_is_refused(string authored, string candidate, string why)
    {
        var unit = UnitWording(authored);

        Assert.True(Validate(unit, authored).IsValid, "the authored wording itself: " + why);
        var validation = Validate(unit, candidate);
        Assert.False(validation.IsValid, why);
    }

    [Fact]
    public void Regression_an_authorised_run_must_appear_unbroken_and_in_order_so_a_swapped_claim_is_a_missing_required_meaning()
    {
        var validation = Validate(UnitWording("Karin såg Lisa vid bryggan."), "Lisa såg Karin vid bryggan.");

        Assert.Contains(FindingKind.RequiredMeaningMissing, Kinds(validation));
    }

    [Fact]
    public void A_schema_valid_but_wrong_reply_is_never_proof_the_prose_is_what_is_read()
    {
        // Every attempt is a well-formed, non-empty Swedish sentence. None of them expresses the authorised meaning.
        var unit = ShapedFor(new Anna(), Boat);
        foreach (var text in new[] { "Jag var aldrig vid bryggan.", "Bryggan är ganska lång.", "Ja, det stämmer.", "Jag vet inte något om det." })
        {
            Assert.False(Validate(unit, text).IsValid, text);
        }
    }

    [Fact]
    public void A_meaning_that_asserts_nothing_is_never_confirmed_denied_or_worded_as_ignorance_or_forgetting()
    {
        var avoid = new ShapedUnit(0, new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), [], ToneHints.Neutral);
        var context = new ValidationContext(["bryggan", "båten"], ["Anna"]);
        foreach (var text in new[] { "Nej, det hände inte.", "Ja, det stämmer.", "Jag vet inte något om bryggan.", "Jag minns inte båten.", "Det är hemligt.", "Jag var inte där.", "Båten var röd." })
        {
            Assert.False(SemanticValidator.Default.Validate(avoid, text, context).IsValid, text);
        }

        // It may acknowledge the topic with the Player's own words.
        Assert.True(SemanticValidator.Default.Validate(avoid, "Bryggan. " + DeterministicWording.Decline, context).IsValid);
    }

    [Fact]
    public void Task_3_11_finding_the_Players_words_are_acknowledged_as_a_bare_mention_and_never_recombined_with_function_words_into_a_confirmation()
    {
        var avoid = new ShapedUnit(0, new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), [], ToneHints.Neutral);
        var context = new ValidationContext(["Var du hemma hos väskan?"], ["Anna"]);

        Assert.True(SemanticValidator.Default.Validate(avoid, "Väskan. Anna. " + DeterministicWording.Decline, context).IsValid);
        foreach (var text in new[] { "Jag var hemma hos väskan. " + DeterministicWording.Decline, DeterministicWording.Decline + " Det var hemma." })
        {
            Assert.Contains(FindingKind.AdditionalAssertion, Kinds(SemanticValidator.Default.Validate(avoid, text, context)));
        }
    }

    [Fact]
    public void Task_3_11_finding_a_permitted_assertion_without_authored_wording_is_answered_by_no_free_text_not_even_function_words()
    {
        var anna = new Anna();
        var unit = ShapedFor(anna, Rumour);

        Assert.True(Assert.IsType<ResponseMeaning.Assert>(unit.Meaning).Required.IsEmpty);
        foreach (var text in new[] { "Det är så.", "Jag har det. Och så var det.", DeterministicWording.NothingToTell })
        {
            Assert.Contains(FindingKind.RequiredMeaningMissing, Kinds(Validate(unit, text)));
        }
    }

    [Fact]
    public void An_optional_elaboration_is_allowed_only_while_it_is_shaped_in()
    {
        var anna = new Anna();
        var plan = PlanOf(anna, Asked(), Kiosk);
        var full = Shaped(plan, InterpersonalScale.Initial(anna.Reference));
        var lowCooperation = Shaped(plan, InterpersonalScale.Initial(anna.Reference).Apply(new StateChange(0, 0, -1)));

        Assert.True(Validate(full, KioskText + " " + KioskOptional).IsValid);
        Assert.Empty(lowCooperation.Optional);

        // A lower cooperation level drops the optional fragment and never the required one (R39.8). The dropped elaboration is then an unauthorised addition.
        Assert.True(Validate(lowCooperation, KioskText).IsValid);
        Assert.False(Validate(lowCooperation, KioskText + " " + KioskOptional).IsValid);
        Assert.False(Validate(lowCooperation, KioskOptional).IsValid);
    }

    [Theory]
    [InlineData(ValidationRuleId.Polarity, BoatText + " Nej.")]
    [InlineData(ValidationRuleId.Times, BoatText + " Det var igår.")]
    [InlineData(ValidationRuleId.Quantities, BoatText + " Det var två.")]
    [InlineData(ValidationRuleId.Qualifiers, BoatText + " Kanske.")]
    [InlineData(ValidationRuleId.AssertionMode, BoatText + " Jag tror det.")]
    [InlineData(ValidationRuleId.RequiredMeaning, "Det är jag.")]
    public void Teeth_a_validator_without_a_rule_lets_the_violating_text_through_and_the_real_one_refuses_it(ValidationRuleId rule, string text)
    {
        var unit = ShapedFor(new Anna(), Boat);
        var weaker = SemanticValidator.Default.Without(rule);

        Assert.False(SemanticValidator.Default.Validate(unit, text, new ValidationContext()).IsValid);
        Assert.True(weaker.Validate(unit, text, new ValidationContext()).IsValid, $"{rule} was not needed for this text");
    }

    [Fact]
    public void Teeth_the_validator_has_exactly_the_documented_rules_so_none_is_silently_missing()
    {
        Assert.Equal(Enum.GetValues<ValidationRuleId>().Order(), SemanticValidator.Default.Rules.Select(r => r.Id).Order());
    }

    // ---- task 3.12 (Owner decision 2027-01-01, point 10): the force of an authorised assertion run ----

    private static string WithoutStop(string sentence) => sentence[..^1];

    public static TheoryData<string, string> ForceChangingFrames => new()
    {
        // conditionalised (function words only: every other rule accepted these before the fix)
        { "Om " + BoatText, "a conditional prefix" },
        { "Så att " + BoatText, "a subordinating prefix" },
        { "Det är så att " + BoatText, "an embedding made of function words" },
        { "Men " + BoatText, "a contrastive prefix inside the sentence" },
        { WithoutStop(BoatText) + " om det.", "a conditional suffix" },
        { WithoutStop(BoatText) + " och om det.", "a conditional tail" },
        // interrogative mood
        { WithoutStop(BoatText) + "?", "a question mark turns the assertion into a question" },
        { BoatText + " " + WithoutStop(BoatText) + "?", "the run repeated as a question" },
        // hypothetical, modal and embedded under another speaker (refused by the force rule and by the word rules)
        { "Ifall " + BoatText, "a hypothetical" },
        { "Såvida " + BoatText, "a condition" },
        { "Antag att " + BoatText, "a supposition" },
        { "Tänk om " + BoatText, "a hypothetical question" },
        { "Kanske " + BoatText, "a hedge" },
        { "Skulle " + BoatText, "a conditional mood" },
        { "Borde " + BoatText, "a modal" },
        { "Kunde " + BoatText, "a modal of possibility" },
        { "Hon sa att " + BoatText, "embedded under another speaker" },
        { "Jag hörde att " + BoatText, "embedded as hearsay" },
    };

    [Theory]
    [MemberData(nameof(ForceChangingFrames))]
    public void An_authorised_assertion_run_is_refused_when_its_sentence_is_conditionalised_questioned_modalised_or_embedded(string text, string why)
    {
        var unit = ShapedFor(new Anna(), Boat);

        Assert.True(Validate(unit, BoatText).IsValid);
        Assert.False(Validate(unit, text).IsValid, why);
    }

    [Theory]
    [InlineData("Om " + BoatText)]
    [InlineData("Så att " + BoatText)]
    [InlineData("Det är så att " + BoatText)]
    [InlineData("Men " + BoatText)]
    [InlineData("Jag såg båten vid bryggan om det.")]
    [InlineData("Jag såg båten vid bryggan?")]
    public void Teeth_the_validator_before_the_fix_accepted_function_word_framing_and_a_question_mark_and_the_force_rule_refuses_them(string text)
    {
        var unit = ShapedFor(new Anna(), Boat);
        var before = SemanticValidator.Default.Without(ValidationRuleId.AssertionForce);

        Assert.True(before.Validate(unit, text, new ValidationContext()).IsValid, "the pre-fix validator accepted it");
        Assert.Contains(FindingKind.AssertionForceChanged, Kinds(SemanticValidator.Default.Validate(unit, text, new ValidationContext())));
    }

    [Fact]
    public void Function_words_are_judged_by_their_position_so_they_stay_allowed_between_complete_sentences_and_as_och_between_two_authorised_runs()
    {
        var anna = new Anna();
        var unit = ShapedFor(anna, Kiosk);
        var optional = Shaped(PlanOf(anna, Asked(), Kiosk), InterpersonalScale.Initial(anna.Reference));

        // Glue as a sentence of its own, before or after a complete authorised sentence, is not part of the sentence of the run.
        Assert.True(Validate(unit, "Det är så. " + KioskText).IsValid);
        Assert.True(Validate(unit, KioskText + " Det är så.").IsValid);
        Assert.True(Validate(unit, KioskText + " Och så var det.").IsValid);

        // "och" between two authorised runs of one sentence is sentence-level glue between complete authorised parts.
        Assert.True(Validate(optional, WithoutStop(KioskText) + " och " + WithoutStop(KioskOptional).ToLowerInvariant() + ".").IsValid);

        // "och" at the edge of a sentence of a run is not between two runs.
        Assert.False(Validate(optional, "Och " + KioskText).IsValid);
        Assert.False(Validate(optional, KioskText[..^1] + " och.").IsValid);
    }

    [Fact]
    public void A_neutral_phrase_is_judged_the_same_way_and_a_phrase_that_is_a_question_in_its_own_authored_text_stays_valid()
    {
        var avoid = new ShapedUnit(0, new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), [], ToneHints.Neutral);
        var notUnderstood = new ShapedUnit(0, new ResponseMeaning.NoContent(NoContentReason.TopicNotIdentified), [], ToneHints.Neutral);

        Assert.True(SemanticValidator.Default.Validate(notUnderstood, DeterministicWording.NotUnderstood, ValidationContext.Empty).IsValid);
        Assert.False(SemanticValidator.Default.Validate(avoid, "Om " + DeterministicWording.Decline, ValidationContext.Empty).IsValid);
        Assert.False(SemanticValidator.Default.Validate(avoid, WithoutStop(DeterministicWording.Decline) + "?", ValidationContext.Empty).IsValid);
        Assert.True(SemanticValidator.Default.Validate(avoid, DeterministicWording.Decline, ValidationContext.Empty).IsValid);
    }

    // ---- task 3.12: the outcomes of a question that has no response ----

    [Theory]
    [InlineData(NoContentReason.ConflictingEntries)]
    [InlineData(NoContentReason.InconsistentEntry)]
    [InlineData(NoContentReason.GeneratedResidentRestricted)]
    [InlineData(NoContentReason.PeriodNotResolved)]
    public async Task A_question_without_a_valid_response_is_a_neutral_recoverable_failure_that_never_asks_the_Player_to_rephrase(NoContentReason reason)
    {
        var meaning = new ResponseMeaning.NoContent(reason);
        var plan = new ResponsePlan([new UnitPlan(0, meaning)]);
        var provider = new QueueProvider(Says(DeterministicWording.NotUnderstood));

        var turn = await new InterviewTurnService(provider, SemanticValidator.Default).DeliverAsync(CooperationShaping.Shape(plan, null), plan, Asked(), "Anna", CancellationToken.None);

        // No character phrase exists for it, the provider is never asked, nothing is delivered and nothing can be committed.
        Assert.True(DeterministicWording.IsNeutralFailure(meaning));
        Assert.Empty(DeterministicWording.AuthorisedPhrases(meaning));
        Assert.Null(DeterministicWording.FallbackText(new ShapedUnit(0, meaning, [], ToneHints.Neutral)));
        Assert.Empty(provider.Requests);
        Assert.Equal(TechnicalState.NoValidResponse, turn.Technical);
        Assert.False(turn.IsCommittable);
        Assert.Empty(turn.Units);

        // The Swedish system text does not ask for a rephrase, does not say that the question was unclear, and implies neither forgetting nor ignorance.
        AssertNotCharacterIgnorance(turn.SystemText!);
        foreach (var rephrase in new[] { "annat sätt", "förstår inte", "förklara", "tydligare", "omformulera", "Försök igen" })
        {
            Assert.DoesNotContain(rephrase, turn.SystemText!, StringComparison.OrdinalIgnoreCase);
        }

        Assert.NotEqual(DeterministicWording.SystemText(TechnicalState.NoValidAnswer), turn.SystemText);
        Assert.NotEqual(DeterministicWording.SystemText(TechnicalState.ContentLimitation), turn.SystemText);

        // The same outcome is a value: a candidate of the character's voice is never valid for it, so a commit of a delivered text is refused as well.
        Assert.False(SemanticValidator.Default.Validate(new ShapedUnit(0, meaning, [], ToneHints.Neutral), DeterministicWording.NotUnderstood, ValidationContext.Empty).IsValid);
    }

    [Fact]
    public async Task A_question_the_engine_could_not_place_keeps_the_request_to_rephrase_a_real_ambiguity_is_a_clarification_and_a_remark_is_listened_to()
    {
        var anna = new Anna();
        var provider = () => new QueueProvider(Says("Vad som helst."), Says("Vad som helst."));
        var unplaced = new ResponsePlan([new UnitPlan(0, new ResponseMeaning.NoContent(NoContentReason.TopicNotIdentified))]);
        var remark = new ResponsePlan([new UnitPlan(0, new ResponseMeaning.NoContent(NoContentReason.NotAQuestion))]);
        var ambiguous = Asked("Han", clarification: new ClarificationMeaning(0, ClarificationReason.AmbiguousReference, "han"));

        var notPlaced = await new InterviewTurnService(provider(), SemanticValidator.Default).DeliverAsync(CooperationShaping.Shape(unplaced, null), unplaced, Asked(), "Anna", CancellationToken.None);
        var listened = await new InterviewTurnService(provider(), SemanticValidator.Default).DeliverAsync(CooperationShaping.Shape(remark, null), remark, Asked(), "Anna", CancellationToken.None);
        var clarified = await Deliver(provider(), anna, null, ambiguous);

        Assert.Equal(new DeliveredUnit(0, DeliveryKind.NeutralResponse, DeterministicWording.NotUnderstood), Assert.Single(notPlaced.Units));
        Assert.Equal(DeliveryKind.NeutralResponse, Assert.Single(listened.Units).Kind);
        Assert.Contains(listened.Units[0].Text, new[] { DeterministicWording.Listening, DeterministicWording.Greeting });
        Assert.Equal(DeliveryKind.Clarification, Assert.Single(clarified.Units).Kind);
        Assert.False(DeterministicWording.IsNeutralFailure(new ResponseMeaning.NoContent(NoContentReason.TopicNotIdentified)));
        Assert.False(DeterministicWording.IsNeutralFailure(new ResponseMeaning.NoContent(NoContentReason.NotAQuestion)));
        Assert.False(DeterministicWording.IsNeutralFailure(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold)));
    }

    [Fact]
    public async Task Limited_historical_knowledge_is_an_authored_answer_and_is_never_replaced_by_the_neutral_failure_or_by_invented_ignorance()
    {
        // Where an authored entry expresses the limitation, it is an ordinary assertion with its own authored wording: the neutral failure is not involved.
        var anna = new Anna();
        var provider = new QueueProvider(Says(BoatText));

        var turn = await Deliver(provider, anna, Boat);

        Assert.Null(turn.Technical);
        Assert.Equal(DeliveryKind.ProviderWording, Assert.Single(turn.Units).Kind);
        Assert.False(DeterministicWording.IsNeutralFailure(ShapedFor(anna, Boat).Meaning));

        // Where none exists, the unresolved period has no character wording at all, so it can never be said as "I do not know".
        foreach (var forbidden in new[] { "Jag vet inte", "Jag minns inte", "Det minns jag inte" })
        {
            Assert.False(SemanticValidator.Default.Validate(new ShapedUnit(0, new ResponseMeaning.NoContent(NoContentReason.PeriodNotResolved), [], ToneHints.Neutral), forbidden + ".", ValidationContext.Empty).IsValid);
        }
    }

    // ==== delivery: bounded retry, fallbacks, technical states ================================================================================

    private sealed class QueueProvider(params ProviderResult<RealisedText>[] results) : IDialogueProvider
    {
        private readonly Queue<ProviderResult<RealisedText>> _results = new(results);

        public List<RealiseRequest> Requests { get; } = [];

        public ProviderInfo Info { get; } = new(new Uri("http://localhost/queue"), "queue", "test");

        public Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(ProviderResult<InterpretedQuestion>.Fail(ProviderFailureKind.Rejected, "none"));

        public Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(_results.Count > 0 ? _results.Dequeue() : ProviderResult<RealisedText>.Fail(ProviderFailureKind.Rejected, "script exhausted"));
        }
    }

    private static ProviderResult<RealisedText> Says(string text) => ProviderResult<RealisedText>.Success(new RealisedText(text));

    private static ProviderResult<RealisedText> Fails(ProviderFailureKind kind) => ProviderResult<RealisedText>.Fail(kind, "scripted");

    private static async Task<DeliveredTurn> Deliver(QueueProvider provider, Anna anna, PropositionId? topic, ValidatedInterpretation? interpretation = null, DeliveryPolicy? policy = null, InterpersonalState? state = null)
    {
        interpretation ??= Asked();
        var plan = PlanOf(anna, interpretation, topic);
        return await new InterviewTurnService(provider, SemanticValidator.Default, policy).DeliverAsync(CooperationShaping.Shape(plan, state), plan, interpretation, "Anna", CancellationToken.None);
    }

    [Fact]
    public async Task A_valid_first_answer_is_delivered_with_one_provider_call()
    {
        var provider = new QueueProvider(Says(BoatText));

        var turn = await Deliver(provider, new Anna(), Boat);

        Assert.True(turn.IsCommittable);
        Assert.Equal(new DeliveredUnit(0, DeliveryKind.ProviderWording, BoatText), Assert.Single(turn.Units));
        Assert.Equal(1, turn.ProviderCalls);
        Assert.Empty(turn.Diagnostics);
    }

    [Fact]
    public async Task A_refused_answer_is_retried_within_the_bound_with_the_same_request_and_the_allowed_meaning_never_broadens()
    {
        var provider = new QueueProvider(Says("Jag såg inte båten."), Says(BoatText + " Det var Karin."), Says(BoatText));

        var turn = await Deliver(provider, new Anna(), Boat, policy: new DeliveryPolicy(3));

        Assert.Equal(3, provider.Requests.Count);
        Assert.Single(provider.Requests.Select(r => (r.Meaning, r.Context)).Distinct());
        Assert.Equal(BoatText, Assert.Single(turn.Units).Text);

        // The refused candidates are developer diagnostics by finding kind only. Their text is nowhere.
        Assert.Equal(2, turn.Diagnostics.Length);
        Assert.DoesNotContain("Karin", string.Join('|', turn.Diagnostics.Select(d => string.Join(',', d.Findings))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task When_every_attempt_is_refused_the_bound_ends_with_the_authored_fragment_and_never_a_model_text()
    {
        var provider = new QueueProvider(Says("Jag såg inte båten."), Says("Ja, det stämmer."), Says(BoatText + " Klockan åtta."));

        var turn = await Deliver(provider, new Anna(), Boat);

        Assert.Equal(2, provider.Requests.Count);
        Assert.Equal(new DeliveredUnit(0, DeliveryKind.AuthoredFragments, BoatText), Assert.Single(turn.Units));
        Assert.True(turn.IsCommittable);
    }

    [Fact]
    public async Task The_fallback_order_is_clarification_then_authored_fragment_then_neutral_phrase()
    {
        var anna = new Anna();
        var clarify = Asked("Han", clarification: new ClarificationMeaning(0, ClarificationReason.UnresolvedReference, "han"));
        var bad = () => new QueueProvider(Says("Vad som helst."), Says("Vad som helst."));

        var clarification = await Deliver(bad(), anna, null, clarify);
        var fragment = await Deliver(bad(), anna, Boat);
        var neutral = await Deliver(bad(), anna, Secret);

        Assert.Equal(DeliveryKind.Clarification, Assert.Single(clarification.Units).Kind);
        Assert.Equal(DeterministicWording.ClarificationText(new ClarificationMeaning(0, ClarificationReason.UnresolvedReference, "han")), clarification.Units[0].Text);
        Assert.Equal(DeliveryKind.AuthoredFragments, Assert.Single(fragment.Units).Kind);
        Assert.Equal(new DeliveredUnit(0, DeliveryKind.NeutralResponse, DeterministicWording.Decline), Assert.Single(neutral.Units));
    }

    [Fact]
    public async Task A_provider_failure_is_an_honest_technical_state_with_nothing_delivered_and_no_retry()
    {
        foreach (var kind in new[] { ProviderFailureKind.Unavailable, ProviderFailureKind.Timeout, ProviderFailureKind.Cancelled, ProviderFailureKind.Rejected })
        {
            var provider = new QueueProvider(Fails(kind), Says(BoatText));

            var turn = await Deliver(provider, new Anna(), Boat);

            Assert.False(turn.IsCommittable);
            Assert.Equal(TechnicalState.ProviderUnavailable, turn.Technical);
            Assert.Empty(turn.Units);
            Assert.Single(provider.Requests);
            AssertNotCharacterIgnorance(turn.SystemText!);
        }
    }

    [Fact]
    public async Task A_malformed_reply_is_an_attempt_and_then_the_fallback_applies()
    {
        var provider = new QueueProvider(Fails(ProviderFailureKind.Malformed), Fails(ProviderFailureKind.Malformed));

        var turn = await Deliver(provider, new Anna(), Boat);

        Assert.Equal(2, provider.Requests.Count);
        Assert.Equal(DeliveryKind.AuthoredFragments, Assert.Single(turn.Units).Kind);
    }

    [Fact]
    public async Task A_permitted_assertion_without_authored_wording_is_a_content_limitation_and_never_an_invented_answer_or_ignorance()
    {
        var provider = new QueueProvider(Says("Jag har hört att Elin ville flytta."));

        var turn = await Deliver(provider, new Anna(), Rumour);

        Assert.False(turn.IsCommittable);
        Assert.Equal(TechnicalState.ContentLimitation, turn.Technical);
        Assert.Empty(provider.Requests);
        Assert.Empty(turn.Units);
        AssertNotCharacterIgnorance(turn.SystemText!);
    }

    private static void AssertNotCharacterIgnorance(string text)
    {
        // A technical or content limitation is in the system voice. It never says that the person does not know, remembers nothing or has forgotten (R38.13, R40.8).
        foreach (var forbidden in new[] { "vet inte", "minns", "glömt", "glömde", "ingen aning", "känner inte till" })
        {
            Assert.DoesNotContain(forbidden, text, StringComparison.OrdinalIgnoreCase);
        }

        Assert.False(SemanticValidator.Default.Validate(new ShapedUnit(0, new ResponseMeaning.HasNothingToTell(), [], ToneHints.Neutral), text, ValidationContext.Empty).IsValid, "system text is not a character reply");
    }

    [Fact]
    public async Task The_request_holds_only_the_authored_fragment_and_the_Players_words_no_identifier_no_note_and_no_protected_topic()
    {
        var anna = new Anna();
        var provider = new QueueProvider(Says(BoatText));

        await Deliver(provider, anna, Boat, Asked("Såg du båten?"));

        var request = Assert.Single(provider.Requests);
        var text = request.Meaning + "\n" + request.Context;
        Assert.Contains(BoatText, text, StringComparison.Ordinal);
        foreach (var leak in new[] { "test:", "pni/", "prop/", Boat.ToString(), anna.Boated.Id.ToString(), "Omission", "Observation", "IntentionallyContraryToBelief", "HeldAs", "contrary" })
        {
            Assert.DoesNotContain(leak, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task A_lie_is_worded_from_its_authored_fragment_without_a_marker_and_the_request_is_shaped_like_a_sincere_one()
    {
        var anna = new Anna();
        var lieProvider = new QueueProvider(Says(HomeText));
        var sincereProvider = new QueueProvider(Says(BoatText));

        await Deliver(lieProvider, anna, Home);
        await Deliver(sincereProvider, anna, Boat);

        static string Shape(string text, string fragment) => text.Replace(fragment, "<fragment>", StringComparison.Ordinal);
        Assert.Equal(Shape(sincereProvider.Requests[0].Meaning, BoatText), Shape(lieProvider.Requests[0].Meaning, HomeText));
        Assert.Equal(sincereProvider.Requests[0].Context, lieProvider.Requests[0].Context);
    }

    [Fact]
    public async Task R38_14_the_real_pipeline_reveals_nothing_of_a_protected_topic_through_a_topic_term_or_a_referent()
    {
        // The interviewee has nothing for the protected topic. A question that names its terms matches it (or not) in the vocabulary, but the person is not given it as a candidate, so the unit gets the
        // same neutral meaning as any unmatched question, and neither the plan nor the request names it.
        var anna = new Anna();
        var vocabulary = new TopicVocabulary();
        Assert.True(vocabulary.Add(new TopicDefinition(Hidden, ["lönndörren"], isProtected: true)));
        Assert.True(vocabulary.Add(new TopicDefinition(Boat, ["båten"])));
        var interpretation = Asked("Vad vet du om lönndörren?");
        var selections = TopicMatcher.Match(anna.Holdings(), vocabulary, interpretation).Selections;
        var plan = ResponsePlanner.Plan(anna.Holdings(), interpretation, selections);
        var provider = new QueueProvider(Says(DeterministicWording.NotUnderstood));

        var turn = await new InterviewTurnService(provider, SemanticValidator.Default).DeliverAsync(CooperationShaping.Shape(plan, null), plan, interpretation, "Anna", CancellationToken.None);

        Assert.Empty(selections);
        Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.TopicNotIdentified), plan.Units[0].Meaning);
        var request = Assert.Single(provider.Requests);
        Assert.DoesNotContain(Hidden.ToString(), request.Meaning + request.Context, StringComparison.Ordinal);
        Assert.Equal(DeterministicWording.NotUnderstood, Assert.Single(turn.Units).Text);

        // A question that matches a public topic with a term gives no permission either: the entries of the topic decide, and this topic is answered only from its own entry.
        var matched = TopicMatcher.Match(anna.Holdings(), vocabulary, Asked("Såg du båten?")).Selections;
        Assert.Equal(Boat, Assert.Single(matched).Topic);
        Assert.Equal(BoatText, Assert.Single(Assert.IsType<ResponseMeaning.Assert>(PlanOf(anna, Asked("Såg du båten?"), Boat).Units[0].Meaning).Required).Text);
    }

    // ==== the single commit ====================================================================================================================

    private static CommitInterviewTurn Commit(Session s, PropositionId? topic, string? text = null, string turn = "t1", ValidatedInterpretation? interpretation = null, IReadOnlyList<PlayerAction>? actions = null, DeliveryKind? kind = null, ResponsePlan? planOverride = null)
    {
        interpretation ??= Asked();
        var plan = planOverride ?? PlanOf(s.Anna, interpretation, topic);
        var unit = CooperationShaping.Shape(plan, s.Interviews.Interpersonal.For(s.Anna.Reference)).Units[0];
        var delivered = text ?? DeterministicWording.FallbackText(unit) ?? throw new InvalidOperationException("no wording");
        var delivery = kind ?? unit.Meaning switch
        {
            ResponseMeaning.Assert => DeliveryKind.AuthoredFragments,
            ResponseMeaning.Clarify => DeliveryKind.Clarification,
            _ => DeliveryKind.NeutralResponse,
        };
        return new CommitInterviewTurn(
            new CommandId(++s.Command),
            s.Token,
            new TurnCommitId(turn),
            s.Anna.Reference,
            interpretation,
            plan,
            [new DeliveredUnit(0, delivery, delivered)],
            InterviewTurnService.ContextFor(interpretation, plan, "Anna"),
            actions);
    }

    private static (int Statements, int Known, int Cooperation, int Turns, int Claims) Fingerprint(Session s) =>
        (s.Log.Count, s.Log.Entries.Count(e => s.Known.Knows(e.Id)), s.Cooperation, s.Interviews.Transcripts.Turns.Count, s.Interviews.Claims.Count);

    [Fact]
    public void A_committed_statement_comes_from_the_authored_entry_and_only_the_commit_lets_the_player_learn_it()
    {
        var s = new Session();
        Assert.Equal(0, s.Log.Count);

        var result = s.Game.Execute(Commit(s, Boat));

        Assert.True(result.IsAccepted);
        var statement = Assert.Single(s.Log.Entries);
        Assert.Equal(s.Anna.Boated.Id, statement.PermittedBy);
        Assert.Equal(s.Anna.Boated.Asserts.AsEnumerable(), statement.Content.AsEnumerable());
        Assert.Equal(AssertionMode.Observation, statement.AssertionMode);
        Assert.True(s.Anna.Boated.Permits(statement));
        Assert.True(s.Known.Knows(statement.Id));
        Assert.Equal(MeaningIndependentCertainty.Default, statement.StatedCertainty);
    }

    [Fact]
    public void The_same_turn_committed_twice_applies_once_and_an_accusation_steps_cooperation_once_by_at_most_one_level()
    {
        var s = new Session();
        var first = s.Game.Execute(Commit(s, Boat, turn: "t1", actions: [PlayerAction.Accused, PlayerAction.Accused, PlayerAction.Accused]));
        var after = Fingerprint(s);

        var second = s.Game.Execute(Commit(s, Boat, turn: "t1", actions: [PlayerAction.Accused]));

        Assert.True(first.IsAccepted);
        Assert.Equal(InterpersonalScale.Neutral - 1, after.Cooperation);
        Assert.True(second.IsAccepted);
        Assert.Empty(second.Events);
        Assert.Equal(Assert.IsType<CommandOutput.TurnCommitted>(first.Output).NewStatements, Assert.IsType<CommandOutput.TurnCommitted>(second.Output).NewStatements);
        Assert.Equal(after, Fingerprint(s));
    }

    [Fact]
    public void A_rejected_generation_records_nothing_changes_no_cooperation_and_allocates_nothing()
    {
        var s = new Session();
        var before = Fingerprint(s);

        foreach (var text in new[] { BoatText + " Det var Karin.", "Jag såg inte båten vid bryggan.", "", "Ja, det stämmer." })
        {
            var result = s.Game.Execute(Commit(s, Boat, text, turn: "bad-" + text.Length, actions: [PlayerAction.Accused], kind: DeliveryKind.ProviderWording));
            Assert.False(result.IsAccepted);
            Assert.Equal(RejectionReason.NotPossible, result.Reason);
        }

        Assert.Equal(before, Fingerprint(s));

        // the next accepted statement gets the identity that a fresh session would give: nothing was allocated by the rejected commits
        Assert.True(s.Game.Execute(Commit(s, Boat, turn: "good")).IsAccepted);
        var fresh = new Session();
        Assert.True(fresh.Game.Execute(Commit(fresh, Boat, turn: "good")).IsAccepted);
        Assert.Equal(fresh.Log.Entries[0].Id, Assert.Single(s.Log.Entries).Id);
    }

    [Fact]
    public async Task A_technical_failure_a_retry_or_a_discarded_response_never_reaches_the_commit_so_no_state_changes()
    {
        var s = new Session();
        var before = Fingerprint(s);

        // a technical state is not committable: the service returns a value and changes no session state, and the session has nothing to commit
        var turn = await Deliver(new QueueProvider(Fails(ProviderFailureKind.Timeout)), s.Anna, Boat);
        Assert.False(turn.IsCommittable);
        Assert.Empty(turn.Units);
        Assert.Equal(before, Fingerprint(s));
        Assert.Empty(s.Interviews.Transcripts.Turns);
        Assert.Empty(s.Game.Transcript(new ViewerContext.Player(), s.Anna.Reference).Turns);
    }

    [Fact]
    public void A_withholding_person_records_nothing_and_an_unworded_entry_is_never_said_or_recorded()
    {
        var s = new Session();

        var avoided = s.Game.Execute(Commit(s, Secret, turn: "a"));
        var unworded = s.Game.Execute(Commit(s, Rumour, DeterministicWording.NothingToTell, turn: "b", kind: DeliveryKind.ProviderWording));

        Assert.True(avoided.IsAccepted);
        Assert.Empty(s.Log.Entries);

        // an assertion meaning with no authored wording cannot be delivered, so the text is judged against the plan: the required fragment list is empty and free text is refused
        Assert.False(unworded.IsAccepted);
        Assert.Empty(s.Log.Entries);
    }

    [Fact]
    public void A_knowledge_exemption_does_not_bypass_the_validator_and_the_statement_stays_inside_the_carrying_entry()
    {
        var s = new Session();

        var extra = s.Game.Execute(Commit(s, Home, HomeText + " Jag var också på bryggan.", turn: "x", kind: DeliveryKind.ProviderWording));
        Assert.False(extra.IsAccepted);
        Assert.Empty(s.Log.Entries);

        var ok = s.Game.Execute(Commit(s, Home, turn: "y"));
        Assert.True(ok.IsAccepted);
        var lie = Assert.Single(s.Log.Entries);
        Assert.Equal(AssertionMode.IntentionallyContraryToBelief, lie.AssertionMode);
        Assert.True(s.Anna.Lie.Permits(lie));
        Assert.Equal(s.Anna.Lie.Asserts.AsEnumerable(), lie.Content.AsEnumerable());

        // a forged plan that asserts more than the carrying entry permits is refused by the commit, whatever the text says
        var forged = new ResponsePlan([new UnitPlan(0, new ResponseMeaning.Assert(
            [s.Anna.Lie.Id],
            [Info.Yes(Home), Info.Yes(Secret)],
            [new AssertionBasis(Info.Yes(Home), AssertionMode.IntentionallyContraryToBelief, HeldAs.NotHeld, null, null, null, null, null), new AssertionBasis(Info.Yes(Secret), AssertionMode.IntentionallyContraryToBelief, HeldAs.NotHeld, null, null, null, null, null)],
            [new SurfaceFragment(Info.Yes(Home), HomeText), new SurfaceFragment(Info.Yes(Secret), "Jag har en hemlighet.")],
            [],
            []))]);
        var before = Fingerprint(s);
        var refused = s.Game.Execute(Commit(s, Home, HomeText + " Jag har en hemlighet.", turn: "z", kind: DeliveryKind.ProviderWording, planOverride: forged));
        Assert.False(refused.IsAccepted);
        Assert.Equal(before, Fingerprint(s));

        // an entry that does not disclose cannot be the source of a statement either
        var withheld = new ResponsePlan([new UnitPlan(0, new ResponseMeaning.Assert(
            [s.Anna.Withheld.Id], [Info.Yes(Secret)], [new AssertionBasis(Info.Yes(Secret), AssertionMode.Omission, HeldAs.Knowledge, null, null, null, null, null)], [new SurfaceFragment(Info.Yes(Secret), "Jag har en hemlighet.")], [], []))]);
        Assert.False(s.Game.Execute(Commit(s, Secret, "Jag har en hemlighet.", turn: "w", kind: DeliveryKind.ProviderWording, planOverride: withheld)).IsAccepted);
        Assert.Equal(before, Fingerprint(s));
    }

    [Fact]
    public void A_delivered_refusal_is_recorded_verbatim_and_neither_the_player_view_nor_the_internal_references_name_the_protected_entry()
    {
        // Owner decision 2027-01-01, point 2: no specialised omission statement. The refusal is an ordinary delivered turn.
        var s = new Session();

        Assert.True(s.Game.Execute(Commit(s, Secret, DeterministicWording.Decline, turn: "w", interpretation: Asked("Vad döljer du?"), kind: DeliveryKind.ProviderWording)).IsAccepted);

        var stored = Assert.Single(s.Interviews.Transcripts.Turns);
        var unit = Assert.Single(stored.Units);
        Assert.Equal(DeterministicWording.Decline, unit.DeliveredText);
        Assert.Equal("Vad döljer du?", stored.PlayerText);

        // The internal references do not name the withheld entry or its proposition either (nothing is needed for diagnostics: the commit records none for a unit that asserts nothing).
        Assert.Empty(unit.PermittedBy);
        Assert.Null(unit.Topic);
        Assert.Empty(unit.Statements);
        Assert.Empty(stored.PresentedRecords);
        Assert.Empty(stored.PresentedStatements);
        Assert.Null(stored.Occasion);
        Assert.Empty(s.Log.Entries);

        var view = s.Game.Transcript(new ViewerContext.Player(), s.Anna.Reference);
        Assert.Equal(
            [new TranscriptLine(true, "Vad döljer du?"), new TranscriptLine(false, DeterministicWording.Decline)],
            Assert.Single(view.Turns).Lines.ToArray());
        var text = string.Join("\n", view.Turns.SelectMany(t => t.Lines).Select(l => l.Text));
        foreach (var marker in new[] { "test:", "pni/", "omission", "Omission", "withhold", "Withhold", s.Anna.Withheld.Id.ToString(), Secret.ToString() })
        {
            Assert.DoesNotContain(marker, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Every_delivered_turn_stays_in_the_transcript_exactly_once_per_turn_commit_id_and_a_rejected_turn_is_never_in_it()
    {
        var s = new Session();

        Assert.True(s.Game.Execute(Commit(s, Boat, turn: "t1")).IsAccepted);
        var again = s.Game.Execute(Commit(s, Boat, turn: "t1"));
        var differing = s.Game.Execute(Commit(s, Boat, BoatText + " ", turn: "t1", kind: DeliveryKind.ProviderWording));
        Assert.True(s.Game.Execute(Commit(s, Boat, turn: "t2")).IsAccepted);
        Assert.True(s.Game.Execute(Commit(s, Secret, turn: "t3")).IsAccepted);
        Assert.False(s.Game.Execute(Commit(s, Boat, BoatText + " Det var Karin.", turn: "t4", kind: DeliveryKind.ProviderWording)).IsAccepted);

        // an idempotent re-commit applies nothing and appends nothing, and the turn that was committed first stays exactly as delivered
        Assert.True(again.IsAccepted);
        Assert.Empty(again.Events);
        Assert.True(differing.IsAccepted);
        Assert.Empty(differing.Events);
        Assert.Equal(["t1", "t2", "t3"], s.Interviews.Transcripts.Turns.Select(t => t.Turn.Value).ToArray());
        Assert.Equal(BoatText, Assert.Single(s.Interviews.Transcripts.Turns[0].Units).DeliveredText);

        // a repeated question is a new delivered turn: it is kept, and the earlier statement stands (provisional duplicate handling)
        Assert.Equal(1, s.Log.Count);
        var view = s.Game.Transcript(new ViewerContext.Player(), s.Anna.Reference);
        Assert.Equal(3, view.Turns.Count);
        Assert.Equal(2, view.Turns.Count(t => t.Lines.Any(l => !l.FromPlayer && l.Text == BoatText)));
    }

    [Fact]
    public void A_genuinely_changed_account_creates_a_new_statement_and_never_overwrites_the_old_one()
    {
        // Only the seam is checked here: an entry with an authorised change is another entry, so the commit records a NEW statement from it. Whether and how the new one supersedes the old is task 3.12.
        var s = new Session();
        Assert.True(s.Game.Execute(Commit(s, Home, turn: "first")).IsAccepted);
        var old = Assert.Single(s.Log.Entries);

        var changed = s.Game.Execute(Commit(s, Hotel, turn: "changed"));

        Assert.True(changed.IsAccepted);
        Assert.Equal(2, s.Log.Count);
        var newStatement = s.Log.Entries.Single(e => !e.Id.Equals(old.Id));
        Assert.Same(old, s.Log.Entries.Single(e => e.Id.Equals(old.Id)));
        Assert.Equal(s.Anna.Lie.Id, old.PermittedBy);
        Assert.Equal(s.Anna.Lie.Asserts.AsEnumerable(), old.Content.AsEnumerable());
        Assert.Equal(AssertionMode.IntentionallyContraryToBelief, old.AssertionMode);
        Assert.Equal(s.Anna.Changed.Id, newStatement.PermittedBy);
        Assert.True(s.Anna.Changed.Permits(newStatement));
        Assert.Null(newStatement.Supersedes);
        Assert.True(s.Known.Knows(old.Id));
        Assert.True(s.Known.Knows(newStatement.Id));

        // asking the old question again records nothing new and both accounts stay
        Assert.True(s.Game.Execute(Commit(s, Home, turn: "again")).IsAccepted);
        Assert.Equal(2, s.Log.Count);
        Assert.Equal(3, s.Interviews.Transcripts.Turns.Count);
    }

    /// <summary>A clarification is correct only for a unit that Game_Core planned as a clarification (a real ambiguity). Null when the turn is fine.</summary>
    private static string? ClarificationDisguise(ResponsePlan plan, DeliveredTurn turn)
    {
        var clarifying = new[] { DeterministicWording.ClarifyUnclear, "Vad menar du med" };
        foreach (var unit in turn.Units)
        {
            var planned = plan.ForUnit(unit.UnitIndex)!.Meaning;
            if (planned is not ResponseMeaning.Clarify && (unit.Kind == DeliveryKind.Clarification || clarifying.Any(c => unit.Text.Contains(c, StringComparison.Ordinal))))
            {
                return $"unit {unit.UnitIndex} asks for clarification but the plan is {planned.GetType().Name}";
            }
        }

        return turn.SystemText is { } system && clarifying.Any(c => system.Contains(c, StringComparison.Ordinal)) ? "a technical state asks for clarification" : null;
    }

    private static async Task<DeliveredTurn> DeliverWithClarifyingFallback(QueueProvider provider, Anna anna, PropositionId? topic)
    {
        // test-only: the wrong behaviour that the check must detect. After a failure or an exhausted retry it asks the Player to clarify instead of using the authored wording or a technical state.
        var real = await Deliver(provider, anna, topic);
        return real.Technical is not null || real.Units.Any(u => u.Kind != DeliveryKind.ProviderWording)
            ? new DeliveredTurn([new DeliveredUnit(0, DeliveryKind.Clarification, DeterministicWording.ClarifyUnclear)], null, real.Diagnostics, real.ProviderCalls, real.Context)
            : real;
    }

    [Fact]
    public async Task A_clarification_reflects_a_real_ambiguity_and_is_never_the_fallback_of_a_technical_failure_or_a_refused_wording()
    {
        var anna = new Anna();
        var failures = new Func<QueueProvider>[]
        {
            () => new QueueProvider(Fails(ProviderFailureKind.Unavailable)),
            () => new QueueProvider(Fails(ProviderFailureKind.Timeout)),
            () => new QueueProvider(Fails(ProviderFailureKind.Malformed), Fails(ProviderFailureKind.Malformed)),
            () => new QueueProvider(Says("Vad som helst."), Says("Vad som helst.")),
        };

        foreach (var topic in new PropositionId?[] { Boat, Home, Key, Secret, Rumour, null })
        {
            foreach (var failure in failures)
            {
                var plan = PlanOf(anna, Asked(), topic);
                var turn = await Deliver(failure(), anna, topic);

                Assert.Null(ClarificationDisguise(plan, turn));
                Assert.DoesNotContain(turn.Units, u => u.Kind == DeliveryKind.Clarification);
            }
        }

        // a real ambiguity (an unresolved reference of the interpretation) is asked about, even when the wording fails
        var ambiguous = Asked("Han", clarification: new ClarificationMeaning(0, ClarificationReason.UnresolvedReference, "han"));
        var ambiguousTurn = await Deliver(new QueueProvider(Says("Vad som helst."), Says("Vad som helst.")), anna, null, ambiguous);
        Assert.Equal(DeliveryKind.Clarification, Assert.Single(ambiguousTurn.Units).Kind);
        Assert.Null(ClarificationDisguise(PlanOf(anna, ambiguous, null), ambiguousTurn));

        // the commit refuses a clarification for a meaning that is not one
        var s = new Session();
        var refused = s.Game.Execute(Commit(s, Boat, DeterministicWording.ClarifyUnclear, turn: "c", kind: DeliveryKind.Clarification));
        Assert.Equal(RejectionReason.InvalidRequest, refused.Reason);
    }

    [Fact]
    public async Task Teeth_a_service_that_asks_for_clarification_after_a_provider_failure_is_detected()
    {
        var anna = new Anna();
        var plan = PlanOf(anna, Asked(), Boat);

        var wrong = await DeliverWithClarifyingFallback(new QueueProvider(Fails(ProviderFailureKind.Malformed), Fails(ProviderFailureKind.Malformed)), anna, Boat);
        var wrongAfterRefusal = await DeliverWithClarifyingFallback(new QueueProvider(Says("Vad som helst."), Says("Vad som helst.")), anna, Boat);
        var real = await Deliver(new QueueProvider(Fails(ProviderFailureKind.Malformed), Fails(ProviderFailureKind.Malformed)), anna, Boat);

        Assert.NotNull(ClarificationDisguise(plan, wrong));
        Assert.NotNull(ClarificationDisguise(plan, wrongAfterRefusal));
        Assert.Null(ClarificationDisguise(plan, real));
    }

    [Fact]
    public void A_lie_and_the_sincere_entries_get_the_same_stated_certainty_and_the_transcript_shows_no_indicator()
    {
        var s = new Session();
        foreach (var topic in new[] { Boat, Home, Key })
        {
            Assert.True(s.Game.Execute(Commit(s, topic, turn: "t-" + topic)).IsAccepted);
        }

        Assert.Equal(3, s.Log.Count);
        Assert.Single(s.Log.Entries.Select(e => e.StatedCertainty).Distinct());
        Assert.Equal(Certainty.Medium, s.Log.Entries[0].StatedCertainty);

        var view = s.Game.Transcript(new ViewerContext.Player(), s.Anna.Reference);
        var text = string.Join("\n", view.Turns.SelectMany(t => t.Lines).Select(l => l.Text));
        Assert.Contains(HomeText, text, StringComparison.Ordinal);
        foreach (var marker in new[] { "lögn", "ljug", "Lie", "Contrary", "Omission", "test:", "statement", "Statement" })
        {
            Assert.DoesNotContain(marker, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Where_no_certainty_is_authored_the_provisional_default_is_recorded_for_every_mode_and_the_wording_is_unchanged()
    {
        // Owner decision 2027-01-01, option B: Medium is only the recorded default. It adds and removes no qualifier of the authored wording.
        var s = new Session();
        foreach (var topic in new[] { Boat, Home, Key })
        {
            Assert.True(s.Game.Execute(Commit(s, topic, turn: "d-" + topic)).IsAccepted);
        }

        Assert.All(s.Log.Entries, e => Assert.Equal(Certainty.Medium, e.StatedCertainty));
        Assert.Equal(MeaningIndependentCertainty.Default, AuthoredStatedCertainty.Instance.For(s.Anna.Lie));
        Assert.Equal(
            [BoatText, HomeText, KeyText],
            s.Interviews.Transcripts.Turns.Select(t => Assert.Single(t.Units).DeliveredText).ToArray());
    }

    [Fact]
    public void An_authored_certainty_is_recorded_as_authored_for_every_level_and_every_mode_including_a_lie()
    {
        foreach (var level in Enum.GetValues<Certainty>())
        {
            var s = new Session(anna: new Anna(_ => level));
            foreach (var topic in new[] { Boat, Home, Key })
            {
                Assert.True(s.Game.Execute(Commit(s, topic, turn: "a-" + topic)).IsAccepted);
            }

            var modes = s.Log.Entries.Select(e => e.AssertionMode).ToHashSet();
            Assert.Contains(AssertionMode.IntentionallyContraryToBelief, modes);
            Assert.Contains(AssertionMode.Belief, modes);
            Assert.Contains(AssertionMode.Observation, modes);
            Assert.All(s.Log.Entries, e => Assert.Equal(level, e.StatedCertainty));
        }

        // Different levels for different entries are recorded independently: a lie may be expressed with low certainty and a belief with high certainty (the speaker's certainty, not the truth).
        var mixed = new Session(anna: new Anna(mode => mode switch
        {
            AssertionMode.IntentionallyContraryToBelief => Certainty.Low,
            AssertionMode.Belief => Certainty.Certain,
            _ => Certainty.High,
        }));
        foreach (var topic in new[] { Boat, Home, Key })
        {
            Assert.True(mixed.Game.Execute(Commit(mixed, topic, turn: "m-" + topic)).IsAccepted);
        }

        Assert.Equal(Certainty.High, mixed.Log.Entries.Single(e => e.AssertionMode == AssertionMode.Observation).StatedCertainty);
        Assert.Equal(Certainty.Low, mixed.Log.Entries.Single(e => e.AssertionMode == AssertionMode.IntentionallyContraryToBelief).StatedCertainty);
        Assert.Equal(Certainty.Certain, mixed.Log.Entries.Single(e => e.AssertionMode == AssertionMode.Belief).StatedCertainty);
        Assert.Null(CertaintyViolation(mixed));
    }

    [Fact]
    public void An_authored_certainty_adds_no_qualifier_and_the_lie_has_no_player_visible_indicator()
    {
        var s = new Session(anna: new Anna(mode => mode == AssertionMode.IntentionallyContraryToBelief ? Certainty.Certain : Certainty.Low));
        Assert.True(s.Game.Execute(Commit(s, Home, turn: "lie")).IsAccepted);
        Assert.True(s.Game.Execute(Commit(s, Boat, turn: "sincere")).IsAccepted);

        var view = s.Game.Transcript(new ViewerContext.Player(), s.Anna.Reference);
        Assert.Equal(
            [HomeText, BoatText],
            view.Turns.Select(t => t.Lines.Single(l => !l.FromPlayer).Text).ToArray());

        // no Player-facing type has a member that could carry the certainty, the mode or the truth of a statement
        foreach (var type in new[] { typeof(TranscriptView), typeof(TranscriptTurnView), typeof(TranscriptLine) })
        {
            Assert.DoesNotContain(type.GetProperties(), p => p.PropertyType == typeof(Certainty) || p.Name.Contains("Certainty", StringComparison.Ordinal) || p.Name.Contains("Lie", StringComparison.Ordinal)
                || p.Name.Contains("Mode", StringComparison.Ordinal) || p.Name.Contains("Truth", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void The_truth_or_falsity_of_the_assertion_never_changes_the_certainty()
    {
        // The same authored level on a lie, a belief and an observation: equal statements of certainty, so nothing in the source depends on truth, falsity or the mode.
        foreach (var level in new[] { Certainty.Low, Certainty.High })
        {
            var anna = new Anna(_ => level);
            Assert.Equal(level, AuthoredStatedCertainty.Instance.For(anna.Lie));
            Assert.Equal(level, AuthoredStatedCertainty.Instance.For(anna.Belief));
            Assert.Equal(level, AuthoredStatedCertainty.Instance.For(anna.Boated));
        }

        var unauthored = new Anna();
        Assert.Equal(AuthoredStatedCertainty.Instance.For(unauthored.Lie), AuthoredStatedCertainty.Instance.For(unauthored.Boated));
        Assert.Equal(AuthoredStatedCertainty.Instance.For(unauthored.Belief), AuthoredStatedCertainty.Instance.For(unauthored.Lie));
    }

    [Fact]
    public void An_undefined_authored_certainty_is_refused_by_the_entry()
    {
        var id = new PniEntryId(Info.Authored("test:pni/bad"));

        Assert.Throws<ArgumentOutOfRangeException>(() => new PniEntry(id, Info.Person("anna"), Boat, AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(Boat)], statedCertainty: (Certainty)99));
    }

    private sealed class CertaintyFromMode : IStatedCertaintySource
    {
        public Certainty For(PniEntry entry) => entry.Mode == AssertionMode.IntentionallyContraryToBelief ? Certainty.Certain : Certainty.Low;
    }

    private sealed class CertaintyFromTruth : IStatedCertaintySource
    {
        // a lie is false, so a source that reads falsity gives it the top level and everything else the default
        public Certainty For(PniEntry entry) => entry.IsLie ? Certainty.High : Certainty.Medium;
    }

    /// <summary>The first recorded statement whose stated certainty is not what its entry authored (or the provisional default), or null. Authored certainty is the only input that may decide it.</summary>
    private static string? CertaintyViolation(Session s) =>
        s.Log.Entries
            .Select(statement => (statement, entry: s.Anna.Pni.Entries.Single(e => e.Id.Equals(statement.PermittedBy))))
            .Where(p => p.statement.StatedCertainty != (p.entry.StatedCertainty ?? MeaningIndependentCertainty.Default))
            .Select(p => $"{p.entry.Id}: {p.statement.StatedCertainty} instead of {p.entry.StatedCertainty ?? MeaningIndependentCertainty.Default}")
            .FirstOrDefault();

    [Fact]
    public void Teeth_a_source_that_derives_the_certainty_from_the_mode_or_from_truth_is_detected()
    {
        var levels = new Func<AssertionMode, Certainty?>(_ => Certainty.Medium);
        foreach (IStatedCertaintySource wrong in new IStatedCertaintySource[] { new CertaintyFromMode(), new CertaintyFromTruth() })
        {
            var broken = new Session(anna: new Anna(_ => Certainty.Medium), certainty: wrong);
            foreach (var topic in new[] { Boat, Home, Key })
            {
                Assert.True(broken.Game.Execute(Commit(broken, topic, turn: "b-" + topic)).IsAccepted);
            }

            Assert.NotNull(CertaintyViolation(broken));
        }

        var real = new Session(anna: new Anna(levels));
        foreach (var topic in new[] { Boat, Home, Key })
        {
            Assert.True(real.Game.Execute(Commit(real, topic, turn: "r-" + topic)).IsAccepted);
        }

        Assert.Null(CertaintyViolation(real));
    }

    [Fact]
    public void A_player_claim_is_recorded_only_as_the_Player_having_made_it_and_grants_nothing()
    {
        var s = new Session();
        var interpretation = Asked("Du var vid bryggan", UnitIntent.Assertion);

        var result = s.Game.Execute(Commit(s, null, turn: "claim", interpretation: interpretation));

        Assert.True(result.IsAccepted);
        Assert.Equal(1, s.Interviews.Claims.Count);
        Assert.Equal(ClaimOrigin.PlayerInInterview, Assert.Single(s.Interviews.Claims.For(s.Anna.Reference)).Origin);
        Assert.Empty(s.Log.Entries);
        Assert.Equal(0, s.Interviews.Heard.Count);
        Assert.Single(s.Anna.Knowledge.For(Boat));
    }

    [Fact]
    public void An_uncertain_classification_changes_no_state_and_a_clarification_is_an_accepted_turn_without_a_step()
    {
        var s = new Session();
        var clarify = Asked("Han", clarification: new ClarificationMeaning(0, ClarificationReason.UnresolvedReference, "han"));

        var result = s.Game.Execute(Commit(s, null, turn: "c", interpretation: clarify, actions: []));

        Assert.True(result.IsAccepted);
        Assert.Equal(InterpersonalScale.Neutral, s.Cooperation);
        Assert.Equal("Han", s.Interviews.SessionFor(s.Anna.Reference).Pending!.UnitSpan);
        Assert.Empty(s.Log.Entries);
    }

    [Fact]
    public void Cooperation_steps_once_per_accepted_turn_and_never_leaves_the_scale()
    {
        var s = new Session();
        for (var i = 0; i < 6; i++)
        {
            Assert.True(s.Game.Execute(Commit(s, Boat, turn: "acc-" + i, actions: [PlayerAction.Accused])).IsAccepted);
            Assert.InRange(s.Cooperation, 0, 4);
        }

        Assert.Equal(0, s.Cooperation);
        Assert.Equal(0, s.Interviews.Interpersonal.For(s.Anna.Reference)!.Mood.Value);
    }

    [Fact]
    public void The_transcript_keeps_the_answer_exactly_as_delivered_with_its_internal_references_and_shows_none_of_them()
    {
        var s = new Session();
        Assert.True(s.Game.Execute(Commit(s, Boat, interpretation: Asked("Såg du båten vid bryggan?"))).IsAccepted);

        var stored = Assert.Single(s.Interviews.Transcripts.Turns);
        Assert.Equal("Såg du båten vid bryggan?", stored.PlayerText);
        Assert.Equal(BoatText, Assert.Single(stored.Units).DeliveredText);
        Assert.Equal(s.Anna.Boated.Id, Assert.Single(Assert.Single(stored.Units).PermittedBy));
        Assert.Equal(Boat, Assert.Single(stored.Units).Topic);

        var view = s.Game.Transcript(new ViewerContext.Player(), s.Anna.Reference);
        var turn = Assert.Single(view.Turns);
        Assert.Equal([new TranscriptLine(true, "Såg du båten vid bryggan?"), new TranscriptLine(false, BoatText)], turn.Lines.ToArray());
        Assert.Empty(s.Game.Transcript(new ViewerContext.Colleague(s.Anna.Reference), s.Anna.Reference).Turns);
        Assert.DoesNotContain("test:", string.Join("\n", view.Turns.SelectMany(t => t.Lines).Select(l => l.Text)), StringComparison.Ordinal);
    }

    [Fact]
    public void A_restored_transcript_is_the_same_record_and_nothing_is_regenerated()
    {
        var s = new Session();
        Assert.True(s.Game.Execute(Commit(s, Boat, turn: "a")).IsAccepted);
        Assert.True(s.Game.Execute(Commit(s, Secret, turn: "b")).IsAccepted);
        var snapshot = s.Interviews.Transcripts.Snapshot();
        var provider = new QueueProvider(Says("Ett helt annat svar."));

        var restored = InterviewTranscripts.Restore(snapshot);

        Assert.Equal(s.Interviews.Transcripts.Turns, restored.Turns);
        Assert.Empty(provider.Requests);
        Assert.Equal(BoatText, restored.Turns[0].Units[0].DeliveredText);
    }

    [Fact]
    public void Context_summaries_never_replace_source_records_because_no_operation_replaces_a_turn()
    {
        var members = typeof(InterviewTranscripts).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly).Select(m => m.Name).ToList();

        Assert.DoesNotContain(members, n => n.Contains("Replace", StringComparison.Ordinal) || n.Contains("Summar", StringComparison.Ordinal) || n.Contains("Remove", StringComparison.Ordinal) || n.Contains("Clear", StringComparison.Ordinal));
    }

    [Fact]
    public void The_delivered_units_must_be_exactly_the_units_of_the_plan()
    {
        var s = new Session();
        var command = Commit(s, Boat);
        var before = Fingerprint(s);

        var none = s.Game.Execute(command with { Delivered = [] });
        var twice = s.Game.Execute(command with { Delivered = [command.Delivered[0], command.Delivered[0]] });
        var wrongKind = s.Game.Execute(command with { Delivered = [new DeliveredUnit(0, DeliveryKind.NeutralResponse, BoatText)] });

        Assert.Equal(RejectionReason.InvalidRequest, none.Reason);
        Assert.Equal(RejectionReason.InvalidRequest, twice.Reason);
        Assert.Equal(RejectionReason.InvalidRequest, wrongKind.Reason);
        Assert.Equal(before, Fingerprint(s));
    }

    // ==== teeth: a weaker validator or a leaking committer is detected =============================================================================

    private sealed class AcceptEverything : IAnswerValidator
    {
        public AnswerValidation Validate(ShapedUnit unit, string candidate, ValidationContext context) => new([]);
    }

    [Fact]
    public void Teeth_a_session_with_a_validator_that_accepts_everything_records_an_over_disclosing_answer_and_the_invariant_check_detects_it()
    {
        static string? Violation(Session s) =>
            s.Interviews.Transcripts.Turns.SelectMany(t => t.Units).FirstOrDefault(u => !SemanticValidator.Default.Validate(new ShapedUnit(u.UnitIndex, PlanOf(s.Anna, Asked(), u.Topic).Units[0].Meaning, [], ToneHints.Neutral), u.DeliveredText, new ValidationContext(["Fråga"], ["Anna"])).IsValid)?.DeliveredText;

        var real = new Session();
        Assert.False(real.Game.Execute(Commit(real, Boat, BoatText + " Det var Karin.", kind: DeliveryKind.ProviderWording)).IsAccepted);
        Assert.Null(Violation(real));

        var broken = new Session(new AcceptEverything());
        Assert.True(broken.Game.Execute(Commit(broken, Boat, BoatText + " Det var Karin.", kind: DeliveryKind.ProviderWording)).IsAccepted);
        Assert.NotNull(Violation(broken));
    }

    // ==== OD-09: the typed item origin `statement` ========================================================================================================

    [Fact]
    public void A_committed_statement_supports_nothing_unless_an_authored_item_names_it_and_a_lie_never_supports_what_it_asserts()
    {
        var s = new Session();
        Assert.True(s.Game.Execute(Commit(s, Home, turn: "h")).IsAccepted);
        Assert.True(s.Game.Execute(Commit(s, Boat, turn: "b")).IsAccepted);
        var lie = s.Log.Entries.Single(e => e.AssertionMode == AssertionMode.IntentionallyContraryToBelief);
        var sincere = s.Log.Entries.Single(e => e.AssertionMode == AssertionMode.Observation);
        var suspect = EntityId.Authored(EntityKind.Person, Info.Authored("test:person/suspect"));

        var combination = new EvidenceCombination("c", [new Requirement("r", Boat, EvidenceStrength.Indication)], [suspect]);
        var noItems = new ScenarioRules(suspect, [], [], [combination], [], [], []);
        Assert.Empty(noItems.ItemsOfStatements(s.Log.Entries));
        Assert.Empty(new InformationRelations().ForProposition(Home));

        // only an authored item that names the statement establishes anything, exactly what that item says
        var item = new EvidenceItem(new EvidenceItemId(Info.Authored("test:item/sincere")), new StatementOrigin(sincere.Id), null, [], [new EvidenceRelation(Boat, RelationKind.Supports, EvidenceStrength.Indication)]);
        var rules = new ScenarioRules(suspect, [item], [], [combination], [], [], []);
        Assert.Equal(item, Assert.Single(rules.ItemsOfStatements(s.Log.Entries)));
        Assert.Empty(rules.ItemsOfStatements([lie]));
        Assert.Equal(new StatementOrigin(sincere.Id), item.Origin);
        Assert.NotEqual<ItemOrigin>(new StatementOrigin(sincere.Id), new StatementOrigin(lie.Id));
    }
}
