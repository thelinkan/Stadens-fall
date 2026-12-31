using System.Reflection;
using StadensFall.Application.Commands;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using Xunit;
using static StadensFall.Application.Tests.InterviewRig;

namespace StadensFall.Application.Tests;

/// <summary>
/// Task 3.5 [M02-W02]: the bounded permitted context, the validation of a model proposal and the single-interviewee session. Requirements R37.1, R37.2, R37.3, R37.4, R37.5, R37.7.
/// The model is never involved: proposals are built as values, so every check is deterministic.
/// </summary>
public class QuestionInterpretationTests
{
    // ---------------------------------------------------------------- the bounded permitted context (R37.1, R37.3)

    [Fact]
    public void The_context_has_the_interviewee_as_P1_and_lists_only_what_was_permitted()
    {
        var rig = new InterviewRig();

        var context = rig.Context("Hej");

        Assert.Equal("P1", context.IntervieweeEntry.Handle);
        Assert.Equal("Gunnel Strand", context.IntervieweeEntry.Label);
        Assert.Equal(
            new[] { "Båthuset", "Eva Karlsson", "Gunnel Strand", "Gustav Karlsson", "nyckeln", "Ragnar Ek", "Siv Holm" }.Order(StringComparer.Ordinal),
            context.Entries.Select(e => e.Label).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(context.Entries, e => e.Referent is Referent.OfPerson p && p.Person.Equals(Tore));
        Assert.Equal(context.Entries.Length, context.Entries.Select(e => e.Handle).Distinct().Count());
        Assert.False(context.Truncated);
    }

    [Fact]
    public void The_context_is_the_same_for_the_same_input_whatever_the_order_of_the_lists()
    {
        var rig = new InterviewRig();
        var reversed = rig.PlayerKnown.AsEnumerable().Reverse().ToList();

        var a = rig.Context("Hej");
        var b = rig.Context("Hej", known: reversed);

        Assert.Equal(a.Entries.Select(e => (e.Handle, e.Label)), b.Entries.Select(e => (e.Handle, e.Label)));
    }

    [Fact]
    public void The_context_holds_acquired_records_only_never_a_source_that_was_only_read_and_never_a_note()
    {
        var rig = new InterviewRig();
        Assert.True(rig.Fixture.Inspect(InvestigationFixture.Diary).IsAccepted);
        var letter = rig.AcquireLetter();
        Assert.True(rig.Fixture.Session.Execute(new AddNote(rig.Fixture.NextId(), InvestigationFixture.Token, "HEMLIG ANTECKNING om nyckeln", [letter.Id])).IsAccepted);

        var context = rig.Context("Vad står i brevet?");

        var record = Assert.Single(context.Entries, e => e.Referent.Kind == ReferentKind.Record);
        Assert.Equal(new Referent.OfRecord(letter.Id), record.Referent);
        Assert.StartsWith("handling: Jag kommer på torsdag", record.Label, StringComparison.Ordinal);
        Assert.DoesNotContain(context.Entries, e => e.Label.Contains("HEMLIG", StringComparison.Ordinal) || e.Label.Contains("olåst", StringComparison.Ordinal));
    }

    [Fact]
    public void The_context_holds_only_statements_that_the_Player_has_legitimately_heard_or_acquired()
    {
        var rig = new InterviewRig();
        var heard = rig.AddStatement(Ragnar, known: true);
        rig.AddStatement(Siv, known: false);

        var context = rig.Context("Vad sa han?");

        var entry = Assert.Single(context.Entries, e => e.Referent.Kind == ReferentKind.Statement);
        Assert.Equal(new Referent.OfStatement(heard.Id), entry.Referent);
        Assert.Equal("uttalande av Ragnar Ek", entry.Label);
    }

    [Fact]
    public void The_context_is_bounded_and_keeps_the_interviewee_the_focus_and_the_names_in_the_Player_text()
    {
        var rig = new InterviewRig();
        var many = Enumerable.Range(0, 200).Select(i => new KnownEntity(EntityId.Authored(EntityKind.Person, Authored($"test:person/p{i:000}")), $"Person {i:000}")).ToList();
        many.Add(new KnownEntity(EntityId.Authored(EntityKind.Person, Authored("test:person/zelda")), "Zelda Zorn"));
        many.Add(new KnownEntity(EntityId.Authored(EntityKind.Person, Authored("test:person/ygritte")), "Ygritte Yngve"));
        rig.Interview.RememberAnswerReferents([new Referent.OfPerson(new Reference<PersonKind>(EntityId.Authored(EntityKind.Person, Authored("test:person/ygritte"))))]);

        var context = rig.Context("Känner du Zelda?", known: many);

        Assert.Equal(InterpretationLimits.MaxContextEntries, context.Entries.Length);
        Assert.True(context.Truncated);
        Assert.Contains(context.Entries, e => e.Label == "Gunnel Strand");
        Assert.Contains(context.Entries, e => e.Label == "Zelda Zorn");
        Assert.Contains(context.Entries, e => e.Label == "Ygritte Yngve");
        Assert.Contains(context.Entries.Single(e => e.Label == "Ygritte Yngve").Handle, context.FocusHandles);
    }

    [Fact]
    public void Evidence_enters_the_context_only_through_acquired_records_never_as_a_known_entity()
    {
        Assert.Throws<ArgumentException>(() => new KnownEntity(EntityId.Authored(EntityKind.Record, Authored("test:record/dagbok")), "dagboken"));
        Assert.Throws<ArgumentException>(() => new KnownEntity(EntityId.Authored(EntityKind.Household, Authored("test:household/ek")), "familjen Ek"));
    }

    // ---------------------------------------------------------------- units and compound questions (R37.5)

    [Fact]
    public void A_compound_question_becomes_separate_units_each_with_its_own_references()
    {
        // Corpus CQ-01.
        var rig = new InterviewRig();
        const string text = "Vad såg du vid Båthuset, när var det och vem mer var där?";
        var context = rig.Context(text);

        var result = Valid(InterpretationValidator.Validate(
            Proposal(
                Unit("Vad såg du vid Båthuset", Addressee(), Named("Båthuset")),
                Unit("när var det") with { Time = "när" },
                Unit("vem mer var där", Pronoun("där", Handle(context, "Båthuset")))),
            context,
            text));

        Assert.Equal(3, result.Units.Length);
        Assert.Equal(new[] { 0, 1, 2 }, result.Units.Select(u => u.Index).ToArray());
        Assert.Equal(new Referent.OfPlace(Boathouse), result.Units[0].References.Single(r => r.How == ReferenceHow.Named).Target);
        Assert.Equal(ReferenceStatus.Resolved, result.Units[0].References.Single(r => r.How == ReferenceHow.Addressee).Status);
        Assert.Equal("när", result.Units[1].Time);
        Assert.Equal(new Referent.OfPlace(Boathouse), result.Units[2].References.Single().Target);
        Assert.Null(result.Clarification);
        Assert.Equal(text, result.PlayerText);
    }

    [Fact]
    public void A_pronoun_can_only_mean_something_named_earlier_in_the_same_text_if_it_was_resolved()
    {
        var rig = new InterviewRig();
        const string text = "Såg du Karlsson och var han där?";
        var context = rig.Context(text);

        var result = Valid(InterpretationValidator.Validate(
            Proposal(Unit("Såg du Karlsson", Named("Karlsson")), Unit("var han där", Pronoun("han", Handle(context, "Gustav Karlsson")))),
            context,
            text));

        // "Karlsson" stayed ambiguous, so it is no antecedent and the pronoun is not resolved from it.
        Assert.Equal(ReferenceStatus.Ambiguous, result.Units[0].References.Single().Status);
        Assert.Equal(ReferenceStatus.Unresolved, result.Units[1].References.Single().Status);
    }

    [Fact]
    public void A_unit_that_the_Player_did_not_write_makes_the_whole_proposal_unusable()
    {
        var rig = new InterviewRig();
        const string text = "Såg du Ragnar där?";

        var invented = InterpretationValidator.Validate(Proposal(Unit("Såg du Ragnar", Named("Ragnar")), Unit("Vem är Tore Nyman?", Named("Tore Nyman"))), rig.Context(text), text);

        Assert.Equal(UnusableReason.UnitNotFromPlayerText, Unusable(invented));
    }

    [Fact]
    public void A_mention_or_a_time_that_the_Player_did_not_write_makes_the_proposal_unusable()
    {
        var rig = new InterviewRig();
        const string text = "Såg du Ragnar där?";
        var context = rig.Context(text);

        Assert.Equal(UnusableReason.CitedTextNotFromPlayerText, Unusable(InterpretationValidator.Validate(Proposal(Unit("Såg du Ragnar", Named("Tore Nyman"))), context, text)));
        Assert.Equal(UnusableReason.CitedTextNotFromPlayerText, Unusable(InterpretationValidator.Validate(Proposal(Unit("Såg du Ragnar", Named("Ek"))), context, text)));
        Assert.Equal(UnusableReason.CitedTextNotFromPlayerText, Unusable(InterpretationValidator.Validate(Proposal(Unit("Såg du Ragnar") with { Time = "vid åttatiden" }), context, text)));
    }

    [Fact]
    public void A_proposal_without_units_with_too_many_units_or_with_malformed_parts_is_unusable()
    {
        var rig = new InterviewRig();
        const string text = "a b c d e f g h";
        var context = rig.Context(text);

        Assert.Equal(UnusableReason.NoUnits, Unusable(InterpretationValidator.Validate(Proposal(), context, text)));
        var seven = Proposal([.. Enumerable.Repeat(Unit("a"), InterpretationLimits.MaxUnits + 1)]);
        Assert.Equal(UnusableReason.TooManyUnits, Unusable(InterpretationValidator.Validate(seven, context, text)));
        Assert.Equal(UnusableReason.EmptyUnit, Unusable(InterpretationValidator.Validate(Proposal(Unit("  ")), context, text)));
        Assert.Equal(UnusableReason.UndefinedValue, Unusable(InterpretationValidator.Validate(Proposal(Unit("a") with { Intent = (UnitIntent)99 }), context, text)));
        Assert.Equal(UnusableReason.MentionMissing, Unusable(InterpretationValidator.Validate(Proposal(Unit("a", new ProposedReference(null, ReferenceHow.Named, null, []))), context, text)));
        var tooManyRefs = Unit("a", [.. Enumerable.Repeat(Elided(null), InterpretationLimits.MaxReferencesPerUnit + 1)]);
        Assert.Equal(UnusableReason.TooManyReferences, Unusable(InterpretationValidator.Validate(Proposal(tooManyRefs), context, text)));
    }

    // ---------------------------------------------------------------- entity references validated against the permitted context (R37.1, R37.3)

    [Fact]
    public void A_name_is_resolved_by_the_engine_and_a_wrong_handle_from_the_model_is_ignored()
    {
        var rig = new InterviewRig();
        const string text = "Var Ragnar Eks båt vid bryggan?";
        var context = rig.Context(text);
        var siv = Handle(context, "Siv Holm");

        var result = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Named("Ragnar Eks", siv))), context, text));

        var reference = Assert.Single(result.Units[0].References);
        Assert.Equal(ReferenceStatus.Resolved, reference.Status);
        Assert.Equal(new Referent.OfPerson(Ragnar), reference.Target);
        Assert.False(result.NeedsClarification);
    }

    [Fact]
    public void An_alias_that_the_Player_knows_resolves_to_the_same_person()
    {
        var rig = new InterviewRig();
        const string text = "Såg du Ragge?";

        var result = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Named("Ragge"))), rig.Context(text), text));

        Assert.Equal(new Referent.OfPerson(Ragnar), result.Units[0].References.Single().Target);
    }

    [Fact]
    public void A_surname_that_fits_two_permitted_people_needs_a_clarification_that_names_no_candidate()
    {
        var rig = new InterviewRig();
        const string text = "Såg du Karlsson där?";
        var context = rig.Context(text);

        var result = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Named("Karlsson", Handle(context, "Gustav Karlsson")))), context, text));

        Assert.Equal(ReferenceStatus.Ambiguous, result.Units[0].References.Single().Status);
        var clarification = Assert.IsType<ClarificationMeaning>(result.Clarification);
        Assert.Equal(new ClarificationMeaning(0, ClarificationReason.AmbiguousReference, "Karlsson"), clarification);

        // The meaning carries the unit, the reason and the Player's own words, and no list of candidates.
        var members = typeof(ClarificationMeaning).GetProperties().Where(p => p.Name != "EqualityContract").Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "Mention", "Reason", "UnitIndex" }, members);
    }

    [Fact]
    public void A_full_name_is_not_ambiguous()
    {
        var rig = new InterviewRig();
        const string text = "Såg du Gustav Karlsson där?";

        var result = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Named("Gustav Karlsson"))), rig.Context(text), text));

        Assert.Equal(new Referent.OfPerson(Gustav), result.Units[0].References.Single().Target);
    }

    [Fact]
    public void An_unlisted_name_a_made_up_name_and_an_internal_identifier_are_all_just_unknown_and_never_confirmed()
    {
        // R37.3: the validator holds no world data, so a hidden person and a person that does not exist cannot be told apart.
        var rig = new InterviewRig();
        var cases = new (string Text, ProposedReference Reference)[]
        {
            ("Vad vet du om Tore Nyman?", Named("Tore Nyman")),
            ("Vad vet du om Nisse Påhittad?", Named("Nisse Påhittad")),
            ("Vad vet du om grannen?", Described("grannen", Tore.Target.Identity.Text)),
            ("Vad vet du om grannen?", Described("grannen", "SOLUTION")),
        };

        foreach (var (text, reference) in cases)
        {
            var result = Valid(InterpretationValidator.Validate(Proposal(Unit(text, reference)), rig.Context(text), text));

            var resolved = result.Units[0].References.Single();
            Assert.Equal(ReferenceStatus.Unknown, resolved.Status);
            Assert.Null(resolved.Target);
            Assert.Null(result.Clarification);
        }
    }

    [Fact]
    public void A_description_resolves_only_to_a_handle_that_the_context_issued()
    {
        var rig = new InterviewRig();
        var letter = rig.AcquireLetter();
        const string text = "Vad säger du om brevet?";
        var context = rig.Context(text);
        var record = context.Entries.Single(e => e.Referent.Kind == ReferentKind.Record).Handle;

        var known = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Described("brevet", record))), context, text));
        var guessed = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Described("brevet", "R9"))), context, text));

        Assert.Equal(new Referent.OfRecord(letter.Id), known.Units[0].References.Single().Target);
        Assert.Equal(ReferenceStatus.Unknown, guessed.Units[0].References.Single().Status);
    }

    [Fact]
    public void A_document_that_was_only_read_is_unknown_as_evidence()
    {
        // Corpus UD-01: the Player read the diary but did not preserve it, so the question cannot refer to it as a record.
        var rig = new InterviewRig();
        Assert.True(rig.Fixture.Inspect(InvestigationFixture.Diary).IsAccepted);
        const string text = "Vad står i dagboken?";
        var context = rig.Context(text);

        var result = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Described("dagboken", null))), context, text));

        Assert.Equal(ReferenceStatus.Unknown, result.Units[0].References.Single().Status);
        Assert.DoesNotContain(context.Entries, e => e.Referent.Kind == ReferentKind.Record);
    }

    [Fact]
    public void Du_means_the_interviewee_and_naming_the_interviewee_does_not_change_the_interview()
    {
        var rig = new InterviewRig();
        const string text = "Gunnel, vad såg du?";
        var context = rig.Context(text);

        var result = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Named("Gunnel"), Addressee())), context, text));

        Assert.All(result.Units[0].References, r => Assert.Equal(new Referent.OfPerson(Gunnel), r.Target));
        Assert.Equal(Gunnel, rig.Interview.Interviewee);
    }

    // ---------------------------------------------------------------- ambiguity and follow-ups (R37.4)

    [Fact]
    public void A_pronoun_with_no_referent_in_the_interview_needs_a_clarification_even_if_the_model_guessed_a_person()
    {
        // Corpus UF-04 T1. The model guesses Ragnar. The interview has not talked about anyone, so the engine does not accept the guess.
        var rig = new InterviewRig();
        const string text = "Såg du honom där den kvällen?";
        var context = rig.Context(text);
        var guess = Handle(context, "Ragnar Ek");

        var result = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Pronoun("honom", guess))), context, text));

        Assert.Equal(ReferenceStatus.Unresolved, result.Units[0].References.Single().Status);
        Assert.Null(result.Units[0].References.Single().Target);
        Assert.Equal(new ClarificationMeaning(0, ClarificationReason.UnresolvedReference, "honom"), result.Clarification);
    }

    [Fact]
    public void A_pronoun_resolves_to_what_the_interview_itself_has_been_talking_about()
    {
        // Corpus UN-04 T3: the answer named Ragnar's boat, so "honom" is Ragnar and no clarification is wanted.
        var rig = new InterviewRig();
        rig.Interview.RememberAnswerReferents([new Referent.OfPerson(Ragnar)]);
        const string text = "Såg du honom också?";
        var context = rig.Context(text);

        var result = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Pronoun("honom", Handle(context, "Ragnar Ek")))), context, text));

        Assert.Equal(new Referent.OfPerson(Ragnar), result.Units[0].References.Single().Target);
        Assert.Null(result.Clarification);
    }

    [Fact]
    public void A_pronoun_never_resolves_to_a_person_outside_the_focus_even_when_another_person_is_in_it()
    {
        var rig = new InterviewRig();
        rig.Interview.RememberAnswerReferents([new Referent.OfPlace(Boathouse)]);
        const string text = "Såg du honom också?";
        var context = rig.Context(text);

        var result = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Pronoun("honom", Handle(context, "Siv Holm")))), context, text));

        Assert.Equal(ReferenceStatus.Unresolved, result.Units[0].References.Single().Status);
    }

    [Fact]
    public void An_elided_referent_resolves_from_the_focus_in_the_same_way()
    {
        // Corpus UN-04 T2: "Hur dags var det?" has no named referent.
        var rig = new InterviewRig();
        rig.Interview.RememberAnswerReferents([new Referent.OfPlace(Boathouse)]);
        const string text = "Hur dags var det?";
        var context = rig.Context(text);

        var result = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Elided(Handle(context, "Båthuset")))), context, text));

        Assert.Equal(ReferenceStatus.Resolved, result.Units[0].References.Single().Status);
        Assert.Null(result.Clarification);
    }

    [Fact]
    public void Two_valid_candidates_from_the_model_make_a_pronoun_ambiguous()
    {
        var rig = new InterviewRig();
        rig.Interview.RememberAnswerReferents([new Referent.OfPerson(Ragnar), new Referent.OfPerson(Siv)]);
        const string text = "Såg du honom också?";
        var context = rig.Context(text);

        var result = Valid(InterpretationValidator.Validate(
            Proposal(Unit(text, Pronoun("honom", Handle(context, "Ragnar Ek"), Handle(context, "Siv Holm"), "R7"))),
            context,
            text));

        Assert.Equal(ReferenceStatus.Ambiguous, result.Units[0].References.Single().Status);
        Assert.Equal(ClarificationReason.AmbiguousReference, result.Clarification!.Reason);
    }

    [Fact]
    public void A_model_can_ask_for_a_clarification_but_can_never_remove_one()
    {
        var rig = new InterviewRig();
        const string text = "Såg du Karlsson där?";
        var context = rig.Context(text);

        var unclear = Valid(InterpretationValidator.Validate(Proposal(Unit("Såg du Ragnar där") with { Clear = false }), rig.Context("Såg du Ragnar där?"), "Såg du Ragnar där?"));
        var overconfident = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Named("Karlsson")) with { Clear = true }), context, text));

        Assert.Equal(new ClarificationMeaning(0, ClarificationReason.UnclearRequest, null), unclear.Clarification);
        Assert.NotNull(overconfident.Clarification);
    }

    [Fact]
    public void Only_the_first_clarification_is_reported_and_each_unit_keeps_its_own_need()
    {
        var rig = new InterviewRig();
        const string text = "Vad hette hon och såg du Ragnar?";
        var context = rig.Context(text);

        var result = Valid(InterpretationValidator.Validate(
            Proposal(Unit("Vad hette hon", Pronoun("hon", null)), Unit("såg du Ragnar", Named("Ragnar"))),
            context,
            text));

        Assert.Equal(0, result.Clarification!.UnitIndex);
        Assert.NotNull(result.Units[0].Clarification);
        Assert.Null(result.Units[1].Clarification);
    }

    [Fact]
    public void A_unit_may_continue_a_pending_clarification_and_takes_the_earlier_words_from_the_interview_not_from_the_model()
    {
        // Corpus UF-04 T1 and T2.
        var rig = new InterviewRig();
        const string first = "Såg du honom där den kvällen?";
        var firstContext = rig.Context(first);
        var asked = Valid(InterpretationValidator.Validate(Proposal(Unit(first, Pronoun("honom", null))), firstContext, first));
        rig.Interview.RememberTurn(asked);
        const string second = "Ragnar Ek, så klart.";
        var context = rig.Context(second);

        var result = Valid(InterpretationValidator.Validate(Proposal(Unit("Ragnar Ek", Named("Ragnar Ek")) with { ContinuesPending = true }), context, second));

        Assert.Equal(first.TrimEnd('?'), result.Units[0].ContinuesSpan!.TrimEnd('?'));
        Assert.Equal(new Referent.OfPerson(Ragnar), result.Units[0].References.Single().Target);
        Assert.Null(result.Clarification);
    }

    [Fact]
    public void A_continuation_with_nothing_pending_or_twice_is_unusable()
    {
        var rig = new InterviewRig();
        const string text = "Ragnar Ek, så klart.";

        var none = InterpretationValidator.Validate(Proposal(Unit("Ragnar Ek") with { ContinuesPending = true }), rig.Context(text), text);
        Assert.Equal(UnusableReason.ContinuationWithoutPendingClarification, Unusable(none));

        const string first = "Såg du honom?";
        rig.Interview.RememberTurn(Valid(InterpretationValidator.Validate(Proposal(Unit(first, Pronoun("honom", null))), rig.Context(first), first)));
        var twice = InterpretationValidator.Validate(
            Proposal(Unit("Ragnar") with { ContinuesPending = true }, Unit("Ek") with { ContinuesPending = true }),
            rig.Context(text),
            text);
        Assert.Equal(UnusableReason.MoreThanOneContinuation, Unusable(twice));
    }

    // ---------------------------------------------------------------- the single-interviewee session (R37.2)

    [Fact]
    public void An_interview_has_exactly_one_interviewee_and_no_member_can_change_it()
    {
        var type = typeof(InterviewSession);

        Assert.Null(type.GetProperty(nameof(InterviewSession.Interviewee))!.SetMethod);
        var constructor = Assert.Single(type.GetConstructors());
        Assert.Equal(new[] { typeof(Reference<PersonKind>) }, constructor.GetParameters().Select(p => p.ParameterType).ToArray());
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(m => !m.IsSpecialName);
        Assert.DoesNotContain(methods, m => m.GetParameters().Any(p => p.ParameterType == typeof(Reference<PersonKind>)));
        Assert.DoesNotContain(type.GetFields(BindingFlags.Public | BindingFlags.Instance), f => !f.IsInitOnly);
    }

    [Fact]
    public void Asking_about_another_person_leaves_the_other_persons_interview_untouched()
    {
        var rig = new InterviewRig();
        var ragnarsInterview = new InterviewSession(Ragnar);
        const string text = "Vad vet du om Siv Holm?";

        var turn = Valid(InterpretationValidator.Validate(Proposal(Unit(text, Addressee(), Named("Siv Holm"))), rig.Context(text), text));
        rig.Interview.RememberTurn(turn);

        Assert.Equal(Gunnel, rig.Interview.Interviewee);
        Assert.Equal(new Referent[] { new Referent.OfPerson(Siv) }, rig.Interview.Focus.ToArray());
        Assert.Equal(Ragnar, ragnarsInterview.Interviewee);
        Assert.Empty(ragnarsInterview.Focus);
        Assert.Empty(ragnarsInterview.RecentPlayerTexts);
        Assert.Null(ragnarsInterview.Pending);
    }

    // ---------------------------------------------------------------- what the session remembers

    [Fact]
    public void Only_resolved_references_enter_the_focus_and_the_interviewee_never_does()
    {
        var rig = new InterviewRig();
        const string text = "Du, Ragnar, Karlsson och Tore Nyman";
        var context = rig.Context(text);
        var turn = Valid(InterpretationValidator.Validate(
            Proposal(Unit(text, Addressee(), Named("Ragnar"), Named("Karlsson"), Named("Tore Nyman"))),
            context,
            text));

        rig.Interview.RememberTurn(turn);

        Assert.Equal(new Referent[] { new Referent.OfPerson(Ragnar) }, rig.Interview.Focus.ToArray());
    }

    [Fact]
    public void The_focus_and_the_remembered_texts_are_bounded_and_most_recent_first()
    {
        var rig = new InterviewRig();
        var people = Enumerable.Range(0, InterpretationLimits.MaxFocus + 2).Select(i => new Referent.OfPerson(Person($"extra{i}"))).ToList();
        rig.Interview.RememberAnswerReferents(people);

        Assert.Equal(InterpretationLimits.MaxFocus, rig.Interview.Focus.Count);
        Assert.Equal(people[0], rig.Interview.Focus[0]);

        for (var i = 0; i < InterpretationLimits.MaxRememberedTexts + 2; i++)
        {
            var text = $"fråga {i}";
            rig.Interview.RememberTurn(Valid(InterpretationValidator.Validate(Proposal(Unit(text)), rig.Context(text), text)));
        }

        Assert.Equal(InterpretationLimits.MaxRememberedTexts, rig.Interview.RecentPlayerTexts.Count);
        Assert.Equal($"fråga {InterpretationLimits.MaxRememberedTexts + 1}", rig.Interview.RecentPlayerTexts[^1]);
    }

    [Fact]
    public void A_pending_clarification_lives_for_the_next_turn_only()
    {
        var rig = new InterviewRig();
        const string first = "Såg du honom?";
        rig.Interview.RememberTurn(Valid(InterpretationValidator.Validate(Proposal(Unit(first, Pronoun("honom", null))), rig.Context(first), first)));
        Assert.Equal(ClarificationReason.UnresolvedReference, rig.Interview.Pending!.Reason);

        const string second = "Ragnar Ek.";
        rig.Interview.RememberTurn(Valid(InterpretationValidator.Validate(Proposal(Unit(second, Named("Ragnar Ek"))), rig.Context(second), second)));

        Assert.Null(rig.Interview.Pending);
    }

    [Fact]
    public void Validating_a_proposal_changes_nothing_until_the_caller_remembers_the_turn()
    {
        var rig = new InterviewRig();
        const string text = "Såg du Ragnar där?";

        Valid(InterpretationValidator.Validate(Proposal(Unit(text, Named("Ragnar"))), rig.Context(text), text));

        Assert.Empty(rig.Interview.Focus);
        Assert.Empty(rig.Interview.RecentPlayerTexts);
    }

    [Fact]
    public void An_assertion_unit_is_only_conversation_material_and_grants_no_knowledge()
    {
        // R37.7: the Player accuses Ragnar. The validated turn, remembered in the session, changes no statement, no known statement and no investigation state.
        var rig = new InterviewRig();
        rig.AddStatement(Ragnar, known: true);
        var before = rig.Fingerprint();
        const string text = "Ragnar Ek mördade honom, det vet jag.";

        var turn = Valid(InterpretationValidator.Validate(
            Proposal(Unit(text, Named("Ragnar Ek")) with { Intent = UnitIntent.Assertion }),
            rig.Context(text),
            text));
        rig.Interview.RememberTurn(turn);

        Assert.Equal(UnitIntent.Assertion, turn.Units[0].Intent);
        Assert.Equal(before, rig.Fingerprint());
        Assert.Single(rig.Fixture.Statements.Entries);
    }
}
