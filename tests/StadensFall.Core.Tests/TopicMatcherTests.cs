using System.Reflection;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.6, Owner decision 2026-12-31: topic matching is deterministic and engine-side (authored Swedish terms and aliases, referent narrowing, suggested questions with an explicit topic),
/// is never disclosure authorisation, and reveals neither a hidden entity nor the existence of a topic when it fails or is ambiguous.
/// </summary>
public sealed class TopicMatcherTests
{
    private static readonly PropositionId Boat = Info.Prop("boat-at-jetty");
    private static readonly PropositionId Key = Info.Prop("who-had-the-key");
    private static readonly PropositionId Rumour = Info.Prop("elin-wanted-to-leave");
    private static readonly PropositionId Will = Info.Prop("the-will-was-changed");
    private static readonly PropositionId Hus = Info.Prop("the-yellow-house");

    private static readonly EntityId Boathouse = EntityId.Authored(EntityKind.Location, Info.Authored("test:location/boathouse"));
    private static readonly EntityId Pier = EntityId.Authored(EntityKind.Location, Info.Authored("test:location/pier"));

    private static TopicDefinition Topic(PropositionId topic, string[] terms, EntityId[]? referents = null, bool isProtected = false) => new(topic, terms, referents, isProtected);

    private static TopicVocabulary Vocabulary(params TopicDefinition[] definitions)
    {
        var vocabulary = new TopicVocabulary();
        foreach (var definition in definitions)
        {
            Assert.True(vocabulary.Add(definition));
        }

        return vocabulary;
    }

    private static IntervieweeHoldings Interviewee(string name = "gunnel", Action<PermittedNarrativeInformation, Reference<PersonKind>>? entries = null, Action<KnowledgeState>? knows = null)
    {
        var person = Info.Person(name);
        var knowledge = new KnowledgeState(person);
        knows?.Invoke(knowledge);
        var pni = new PermittedNarrativeInformation();
        entries?.Invoke(pni, person);
        return new IntervieweeHoldings(
            new PersonProfile(person.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced),
            knowledge,
            new BeliefState(person),
            [],
            new StatementLog(),
            pni);
    }

    private static void Discloses(PermittedNarrativeInformation pni, Reference<PersonKind> person, string id, PropositionId topic) =>
        Assert.True(pni.Add(new PniEntry(new PniEntryId(Info.Authored($"test:pni/{id}")), person, topic, AssertionMode.Report, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(topic)])));

    private static void Withholds(PermittedNarrativeInformation pni, Reference<PersonKind> person, string id, PropositionId topic) =>
        Assert.True(pni.Add(new PniEntry(new PniEntryId(Info.Authored($"test:pni/{id}")), person, topic, AssertionMode.Omission, DisclosurePermission.Withhold, PniAuthorship.AuthoredByMystery, [])));

    private static QuestionUnit Question(string words, params Referent[] referents) =>
        new(0, words, UnitIntent.Question, referents.Select(r => new ResolvedReference("x", ReferenceHow.Named, ReferenceStatus.Resolved, r)), null, null, null);

    private static ValidatedInterpretation Interpretation(QuestionUnit unit) => new("text", [unit]);

    private static TopicMatchResult Match(IntervieweeHoldings holdings, TopicVocabulary vocabulary, string words, params Referent[] referents) =>
        TopicMatcher.Match(holdings, vocabulary, Interpretation(Question(words, referents)));

    private static PropositionId? Selected(TopicMatchResult result) => result.Selections.SingleOrDefault()?.Topic;

    private static TopicMatchOutcome Outcome(TopicMatchResult result) => Assert.Single(result.Diagnostics).Outcome;

    // ---- normalisation and word matching ----

    [Theory]
    [InlineData("Båten!", "båten")]
    [InlineData("  FÅR   Far  ", "får far")]
    [InlineData("Café Å", "cafe å")]
    [InlineData("Ångest, ärr och öl", "ångest ärr och öl")]
    [InlineData("a\u030a", "å")]
    public void Normalisation_folds_case_and_diacritics_except_the_swedish_letters(string text, string expected)
    {
        Assert.Equal(expected, string.Join(' ', SwedishText.Words(text)));
    }

    [Theory]
    [InlineData("båten", "båt", true)]
    [InlineData("båtarna", "båt", true)]
    [InlineData("båtar", "båt", true)]
    [InlineData("båtens", "båt", true)]
    [InlineData("flickor", "flicka", true)]
    [InlineData("flickan", "flicka", true)]
    [InlineData("kvitton", "kvitto", true)]
    [InlineData("nyckeln", "nyckel", true)]
    [InlineData("båt", "båten", true)]
    [InlineData("far", "får", false)]
    [InlineData("hus", "båthus", false)]
    [InlineData("bok", "bo", false)]
    [InlineData("nycklar", "nyckel", false)]
    [InlineData("", "båt", false)]
    public void A_word_matches_a_term_word_by_equality_or_an_inflectional_ending_on_a_stem_of_three_letters(string word, string term, bool expected)
    {
        Assert.Equal(expected, SwedishText.WordMatches(word, term));
    }

    // ---- paraphrases ----

    [Theory]
    [InlineData("Vet du något om nyckeln?")]
    [InlineData("Hade någon en nyckel till stugan?")]
    [InlineData("NYCKEL")]
    [InlineData("Vem hade nyckeln till bryggan?")]
    public void Different_phrasings_of_one_question_select_the_same_topic(string words)
    {
        var vocabulary = Vocabulary(Topic(Key, ["nyckel"]), Topic(Boat, ["båt"]));

        var result = Match(Interviewee(), vocabulary, words);

        Assert.Equal(Key, Selected(result));
        Assert.Equal(TopicMatchOutcome.Selected, Outcome(result));
    }

    [Fact]
    public void An_alias_is_a_term_and_a_multi_word_term_needs_every_word_in_any_order()
    {
        var vocabulary = Vocabulary(Topic(Hus, ["gula huset", "villan"]));

        Assert.Equal(Hus, Selected(Match(Interviewee(), vocabulary, "Var du i huset, det gula?")));
        Assert.Equal(Hus, Selected(Match(Interviewee(), vocabulary, "Hur var det i villan?")));
        Assert.Null(Selected(Match(Interviewee(), vocabulary, "Var du i huset?")));
    }

    [Fact]
    public void A_topic_that_covers_more_of_the_question_beats_one_that_covers_less()
    {
        var vocabulary = Vocabulary(Topic(Boat, ["båt"]), Topic(Key, ["nyckel", "båt"]));

        Assert.Equal(Key, Selected(Match(Interviewee(), vocabulary, "Hade du nyckel till båten?")));
    }

    // ---- referent narrowing ----

    [Fact]
    public void Resolved_referents_narrow_candidates_that_already_matched_words()
    {
        var vocabulary = Vocabulary(Topic(Boat, ["båt"], [Boathouse]), Topic(Rumour, ["båt"], [Pier]));
        var holdings = Interviewee();

        Assert.Equal(Boat, Selected(Match(holdings, vocabulary, "Såg du båten vid båthuset?", new Referent.OfPlace(Boathouse))));
        Assert.Equal(Rumour, Selected(Match(holdings, vocabulary, "Såg du båten vid bryggan?", new Referent.OfPlace(Pier))));
        Assert.Equal(TopicMatchOutcome.Ambiguous, Outcome(Match(holdings, vocabulary, "Såg du båten?")));
    }

    [Fact]
    public void A_resolved_referent_alone_never_selects_a_topic()
    {
        var vocabulary = Vocabulary(Topic(Boat, ["båt"], [Boathouse]));

        var result = Match(Interviewee(), vocabulary, "Vad åt du vid båthuset?", new Referent.OfPlace(Boathouse));

        Assert.Empty(result.Selections);
        Assert.Equal(TopicMatchOutcome.NotMatched, Outcome(result));
    }

    [Fact]
    public void A_referent_of_another_place_does_not_remove_a_topic_that_names_no_referent()
    {
        var vocabulary = Vocabulary(Topic(Key, ["nyckel"]), Topic(Boat, ["båt"], [Boathouse]));

        Assert.Equal(Key, Selected(Match(Interviewee(), vocabulary, "Hade du nyckeln?", new Referent.OfPlace(Pier))));
    }

    // ---- ambiguity and failed matches reveal nothing ----

    [Fact]
    public void An_ambiguous_question_and_an_unmatched_question_are_planned_identically_and_assert_nothing()
    {
        var holdings = Interviewee(entries: (pni, person) =>
        {
            Discloses(pni, person, "gunnel-1", Boat);
            Discloses(pni, person, "gunnel-2", Key);
        });
        var vocabulary = Vocabulary(Topic(Boat, ["båt"]), Topic(Key, ["båt"]));

        string Plan(string words)
        {
            var interpretation = Interpretation(Question(words));
            var selections = TopicMatcher.Match(holdings, vocabulary, interpretation).Selections;
            return Assert.Single(ResponsePlanner.Plan(holdings, interpretation, selections).Units).Meaning.ToString()!;
        }

        var ambiguous = Plan("Såg du båten?");
        var unmatched = Plan("Vad heter din hund?");

        Assert.Equal(ambiguous, unmatched);
        Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.TopicNotIdentified).ToString(), unmatched);
    }

    [Fact]
    public void The_developer_diagnostic_names_candidates_but_the_plan_and_the_selection_never_do()
    {
        var holdings = Interviewee(entries: (pni, person) => Discloses(pni, person, "gunnel-1", Boat));
        var vocabulary = Vocabulary(Topic(Boat, ["båt"]), Topic(Key, ["båt"]));

        var result = Match(holdings, vocabulary, "Såg du båten?");

        Assert.Empty(result.Selections);
        Assert.Equal(2, Assert.Single(result.Diagnostics).Remaining.Length);
        Assert.True(Attribute.IsDefined(typeof(TopicMatchDiagnostic), typeof(NotForPlayerProjectionAttribute)));
        Assert.DoesNotContain(typeof(ResponseMeaning.NoContent).GetProperties(), p => p.PropertyType == typeof(PropositionId));
    }

    [Fact]
    public void A_question_that_is_not_a_plain_question_is_not_matched()
    {
        var vocabulary = Vocabulary(Topic(Key, ["nyckel"]));
        var claim = new QuestionUnit(0, "Bo hade nyckeln", UnitIntent.Assertion, [], null, null, null);
        var unclear = new QuestionUnit(0, "nyckeln?", UnitIntent.Question, [], null, null, new ClarificationMeaning(0, ClarificationReason.UnclearRequest, null));

        Assert.Equal(TopicMatchOutcome.NotApplicable, Outcome(TopicMatcher.Match(Interviewee(), vocabulary, Interpretation(claim))));
        Assert.Equal(TopicMatchOutcome.NotApplicable, Outcome(TopicMatcher.Match(Interviewee(), vocabulary, Interpretation(unclear))));
    }

    // ---- protected topics ----

    [Fact]
    public void A_protected_topic_that_the_interviewee_has_nothing_for_is_not_a_candidate_and_behaves_like_an_unknown_question()
    {
        var vocabulary = Vocabulary(Topic(Will, ["testamente"], isProtected: true), Topic(Key, ["nyckel"]));
        var uninvolved = Interviewee();

        var protectedAsk = Match(uninvolved, vocabulary, "Vad vet du om testamentet?");
        var unknownAsk = Match(uninvolved, vocabulary, "Vad heter din hund?");

        Assert.Empty(protectedAsk.Selections);
        Assert.Equal(Outcome(unknownAsk), Outcome(protectedAsk));
        Assert.DoesNotContain(Will, TopicMatcher.Candidates(uninvolved, vocabulary));
        Assert.Null(TopicMatcher.FromSuggestedQuestion(uninvolved, vocabulary, 0, Will));
    }

    [Fact]
    public void A_protected_topic_is_a_candidate_for_an_interviewee_with_an_entry_or_a_holding_for_it()
    {
        var vocabulary = Vocabulary(Topic(Will, ["testamente"], isProtected: true));
        var withEntry = Interviewee("ulla", (pni, person) => Withholds(pni, person, "ulla-1", Will));
        var withHolding = Interviewee("tore", knows: k => k.Grant(Info.Entry(Info.Yes(Will)), Info.Assigned()));

        Assert.Equal(Will, Selected(Match(withEntry, vocabulary, "Vad vet du om testamentet?")));
        Assert.Equal(Will, Selected(Match(withHolding, vocabulary, "Vad vet du om testamentet?")));
        Assert.NotNull(TopicMatcher.FromSuggestedQuestion(withEntry, vocabulary, 0, Will));
    }

    [Fact]
    public void A_topic_that_is_protected_for_the_holdings_is_not_a_public_candidate_even_if_the_vocabulary_says_public()
    {
        var vocabulary = Vocabulary(Topic(Key, ["nyckel"]));
        var holdings = new IntervieweeHoldings(
            new PersonProfile(Info.Person("bo").Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced),
            new KnowledgeState(Info.Person("bo")),
            new BeliefState(Info.Person("bo")),
            [],
            new StatementLog(),
            new PermittedNarrativeInformation(),
            isProtected: p => p.Equals(Key));

        Assert.DoesNotContain(Key, TopicMatcher.Candidates(holdings, vocabulary));
    }

    // ---- suggested questions ----

    [Fact]
    public void A_suggested_question_that_carries_its_topic_selects_it_without_matching_words()
    {
        var vocabulary = Vocabulary(Topic(Key, ["nyckel"]));

        var selection = TopicMatcher.FromSuggestedQuestion(Interviewee(), vocabulary, 3, Key);

        Assert.Equal(new TopicSelection(3, Key), selection);
        Assert.Null(TopicMatcher.FromSuggestedQuestion(Interviewee(), vocabulary, 0, Info.Prop("not-in-the-vocabulary")));
    }

    // ---- matching is not disclosure authorisation ----

    [Fact]
    public void A_matched_topic_is_decided_by_the_entries_exactly_as_before()
    {
        var vocabulary = Vocabulary(Topic(Key, ["nyckel"]));
        var withheld = Interviewee("siv", (pni, person) => Withholds(pni, person, "siv-1", Key));
        var holds = Interviewee("bo", knows: k => k.Grant(Info.Entry(Info.Yes(Key)), Info.Assigned()));
        var nothing = Interviewee("maj");

        ResponseMeaning Plan(IntervieweeHoldings holdings)
        {
            var interpretation = Interpretation(Question("Vem hade nyckeln?"));
            return Assert.Single(ResponsePlanner.Plan(holdings, interpretation, TopicMatcher.Match(holdings, vocabulary, interpretation).Selections).Units).Meaning;
        }

        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), Plan(withheld));
        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.HoldsWithoutPermission), Plan(holds));
        Assert.IsType<ResponseMeaning.HasNothingToTell>(Plan(nothing));
    }

    [Fact]
    public void Matching_is_deterministic_and_does_not_depend_on_the_order_of_the_vocabulary()
    {
        var a = Topic(Boat, ["båt"]);
        var b = Topic(Key, ["nyckel"]);
        var c = Topic(Rumour, ["rykte"]);

        var first = Match(Interviewee(), Vocabulary(a, b, c), "Hörde du ett rykte om båten?");
        var second = Match(Interviewee(), Vocabulary(c, b, a), "Hörde du ett rykte om båten?");

        Assert.Equal(first.Diagnostics.Select(d => (d.Outcome, string.Join(',', d.Remaining))), second.Diagnostics.Select(d => (d.Outcome, string.Join(',', d.Remaining))));
        Assert.Equal(TopicMatchOutcome.Ambiguous, Outcome(first));
    }

    [Fact]
    public void A_topic_term_without_a_word_is_refused()
    {
        Assert.Throws<ArgumentException>(() => Topic(Key, ["?!"]));
    }

    // ---- nothing of the topic vocabulary reaches the interpretation model ----

    private static IEnumerable<Type> MemberTypes(Type type)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var property in type.GetProperties(all))
        {
            yield return property.PropertyType;
        }

        foreach (var field in type.GetFields(all))
        {
            yield return field.FieldType;
        }

        foreach (var method in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)))
        {
            foreach (var parameter in method.GetParameters())
            {
                yield return parameter.ParameterType;
            }

            if (method is MethodInfo info)
            {
                yield return info.ReturnType;
            }
        }
    }

    private static bool IsTopicType(Type type) =>
        new[] { typeof(TopicVocabulary), typeof(TopicDefinition), typeof(TopicSelection), typeof(TopicMatchResult), typeof(TopicMatchDiagnostic), typeof(TopicMatcher) }
            .Any(t => type == t || (type.IsGenericType && type.GetGenericArguments().Any(IsTopicType)) || (type.HasElementType && type.GetElementType() == t));

    [Fact]
    public void No_interpretation_type_has_a_topic_a_term_a_vocabulary_or_a_candidate_menu()
    {
        Type[] interpretation = [typeof(InterpretationContext), typeof(InterpretationValidator), typeof(ProposedInterpretation), typeof(ProposedUnit), typeof(ProposedReference), typeof(ContextEntry), typeof(KnownEntity)];

        Assert.DoesNotContain(interpretation.SelectMany(MemberTypes), IsTopicType);
    }

    [Fact]
    public void No_type_of_the_application_or_dialogue_assemblies_that_builds_or_sends_a_prompt_refers_to_the_topic_vocabulary()
    {
        // The Application assembly builds the provider requests (the interpretation and realisation inputs). StadensFall.Dialogue (the provider) takes text and never references Core.
        var assembly = typeof(StadensFall.Application.Dialogue.IDialogueProvider).Assembly;
        var offenders = assembly.GetTypes().Where(t => MemberTypes(t).Any(IsTopicType)).Select(t => t.FullName).ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void The_matcher_reads_only_the_validated_unit_and_never_the_raw_model_proposal()
    {
        var parameters = typeof(TopicMatcher).GetMethods(BindingFlags.Public | BindingFlags.Static).SelectMany(m => m.GetParameters()).Select(p => p.ParameterType);

        Assert.DoesNotContain(parameters, t => t == typeof(ProposedInterpretation) || t == typeof(ProposedUnit) || t == typeof(string));
        Assert.Contains(parameters, t => t == typeof(ValidatedInterpretation));
    }
}
