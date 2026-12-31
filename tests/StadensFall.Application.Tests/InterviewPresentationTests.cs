using System.Reflection;
using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using Xunit;
using static StadensFall.Application.Tests.InterviewRig;

namespace StadensFall.Application.Tests;

/// <summary>
/// Task 3.5 [M02-W02]: evidence is shown only if it is an acquired record or a legitimately known statement, and only to the interviewee (R37.2, R37.8, R9.2, R9.4), and a
/// personal note is conversation material that is never evidence (R24.5, R24.6, OD-32, corpus UD-02). The act of presenting stays with the existing <c>PresentRecord</c> and
/// <c>PresentStatement</c> commands, whose rules these checks mirror.
/// </summary>
public class InterviewPresentationTests
{
    // ---------------------------------------------------------------- records (R37.8)

    [Fact]
    public void An_acquired_record_may_be_shown_to_the_interviewee_and_the_command_records_the_act()
    {
        var rig = new InterviewRig();
        var letter = rig.AcquireLetter();

        var check = EvidencePresentationRules.CheckRecord(rig.Interview, Gunnel, letter.Id, rig.Fixture.State);
        var result = rig.Fixture.Session.Execute(new PresentRecord(rig.Fixture.NextId(), InvestigationFixture.Token, letter.Id, Gunnel));

        Assert.Equal(PresentationCheck.Allowed, check);
        Assert.True(result.IsAccepted);
        Assert.Single(rig.Fixture.State.Presentations);
    }

    [Fact]
    public void A_document_that_was_only_read_or_does_not_exist_is_not_an_acquired_record()
    {
        // Reading is not acquiring (R24.1). The source identity is not a record identity, and an invented one is no record either.
        var rig = new InterviewRig();
        Assert.True(rig.Fixture.Inspect(InvestigationFixture.Diary).IsAccepted);
        var read = new RecordId(InvestigationFixture.Diary.Identity);
        var invented = new RecordId(EntityIdentity.From(Authored("test:record/finns-inte")));

        foreach (var id in new[] { read, invented })
        {
            Assert.Equal(PresentationCheck.RecordNotAcquired, EvidencePresentationRules.CheckRecord(rig.Interview, Gunnel, id, rig.Fixture.State));
            var result = rig.Fixture.Session.Execute(new PresentRecord(rig.Fixture.NextId(), InvestigationFixture.Token, id, Gunnel));
            Assert.False(result.IsAccepted);
        }

        Assert.Empty(rig.Fixture.State.Presentations);
    }

    [Fact]
    public void Evidence_is_shown_only_to_the_interviewee_of_the_interview()
    {
        var rig = new InterviewRig();
        var letter = rig.AcquireLetter();

        Assert.Equal(PresentationCheck.NotTheInterviewee, EvidencePresentationRules.CheckRecord(rig.Interview, Ragnar, letter.Id, rig.Fixture.State));
        var statement = rig.AddStatement(Ragnar, known: true);
        Assert.Equal(PresentationCheck.NotTheInterviewee, EvidencePresentationRules.CheckStatement(rig.Interview, Ragnar, statement.Id, rig.Fixture.KnownStatements, rig.Fixture.Statements));
    }

    // ---------------------------------------------------------------- statements (R9.2, R9.4)

    [Fact]
    public void A_statement_may_be_shown_only_if_the_Player_has_legitimately_heard_or_acquired_it()
    {
        var rig = new InterviewRig();
        var heard = rig.AddStatement(Siv, known: true);
        var unheard = rig.AddStatement(Siv, known: false);
        var missing = new StatementId(EntityIdentity.From(new GeneratedId(CareerId.Parse(InvestigationFixture.CareerHex).Value, 9_999)));

        Assert.Equal(PresentationCheck.Allowed, EvidencePresentationRules.CheckStatement(rig.Interview, Gunnel, heard.Id, rig.Fixture.KnownStatements, rig.Fixture.Statements));
        Assert.Equal(PresentationCheck.StatementNotKnown, EvidencePresentationRules.CheckStatement(rig.Interview, Gunnel, unheard.Id, rig.Fixture.KnownStatements, rig.Fixture.Statements));
        Assert.Equal(PresentationCheck.StatementNotKnown, EvidencePresentationRules.CheckStatement(rig.Interview, Gunnel, missing, rig.Fixture.KnownStatements, rig.Fixture.Statements));
        Assert.False(rig.Fixture.Session.Execute(new PresentStatement(rig.Fixture.NextId(), InvestigationFixture.Token, unheard.Id, Gunnel)).IsAccepted);
        Assert.True(rig.Fixture.Session.Execute(new PresentStatement(rig.Fixture.NextId(), InvestigationFixture.Token, heard.Id, Gunnel)).IsAccepted);
    }

    // ---------------------------------------------------------------- personal notes (R24.5, R24.6, OD-32, UD-02)

    [Fact]
    public void A_personal_note_is_never_an_acquired_record_and_can_never_be_shown_as_one()
    {
        // Corpus UD-02. The note is the Player's own text. Its identity is not a record identity, so no check and no command accepts it as evidence.
        var rig = new InterviewRig();
        var letter = rig.AcquireLetter();
        Assert.True(rig.Fixture.Session.Execute(new AddNote(rig.Fixture.NextId(), InvestigationFixture.Token, "Ragnar Ek tog sig in i Båthuset med sin nyckel", [letter.Id])).IsAccepted);
        var note = Assert.Single(rig.Fixture.State.Notes);
        var asRecord = new RecordId(note.Id.Identity);

        Assert.DoesNotContain(rig.Fixture.State.Records, r => r.Id.Equals(asRecord));
        Assert.Equal(PresentationCheck.RecordNotAcquired, EvidencePresentationRules.CheckRecord(rig.Interview, Gunnel, asRecord, rig.Fixture.State));
        Assert.False(rig.Fixture.Session.Execute(new PresentRecord(rig.Fixture.NextId(), InvestigationFixture.Token, asRecord, Gunnel)).IsAccepted);
        Assert.Empty(rig.Fixture.State.Presentations);
        Assert.Single(rig.Fixture.Session.Journal(new ViewerContext.Player()).Notes);
        Assert.Single(rig.Fixture.Session.Journal(new ViewerContext.Player()).Records);
    }

    [Fact]
    public void A_note_read_aloud_is_an_assertion_that_the_Player_makes_and_creates_no_evidence_and_no_presentation()
    {
        // Corpus UD-02 T1: "Här är mina anteckningar: ..." The interviewee treats it as something the Player says (R37.7).
        var rig = new InterviewRig();
        const string noteText = "Ragnar Ek tog sig in i Båthuset med sin nyckel";
        Assert.True(rig.Fixture.Session.Execute(new AddNote(rig.Fixture.NextId(), InvestigationFixture.Token, noteText, [])).IsAccepted);
        var before = rig.Fingerprint();
        var text = $"Här är mina anteckningar: '{noteText}'. Vad säger du om det?";
        var context = rig.Context(text);

        var turn = Valid(InterpretationValidator.Validate(
            Proposal(
                Unit(noteText, Named("Ragnar Ek"), Named("Båthuset"), Described("sin nyckel", Handle(context, "nyckeln"))) with { Intent = UnitIntent.Assertion },
                Unit("Vad säger du om det", Addressee())),
            context,
            text));
        rig.Interview.RememberTurn(turn);

        Assert.DoesNotContain(context.Entries, e => e.Label.Contains("tog sig in", StringComparison.Ordinal));
        Assert.Equal(UnitIntent.Assertion, turn.Units[0].Intent);
        Assert.All(turn.Units[0].References, r => Assert.Equal(ReferenceStatus.Resolved, r.Status));
        Assert.Equal(before, rig.Fingerprint());
        Assert.Empty(rig.Fixture.State.Records);
        Assert.Empty(rig.Fixture.State.Presentations);
        Assert.Empty(rig.Fixture.Session.Journal(new ViewerContext.Player()).Records);
        Assert.Empty(rig.Fixture.Statements.Entries);
    }

    [Fact]
    public void No_dialogue_type_of_Core_can_refer_to_a_personal_note()
    {
        // OD-32 as a structural fact: nothing in the interpretation or presentation types has a form for a note.
        var forbidden = new[] { typeof(PlayerNote), typeof(NoteId) };
        var types = typeof(Referent).Assembly.GetTypes().Where(t => t.Namespace == "StadensFall.Core.Dialogue").ToList();
        Assert.NotEmpty(types);

        foreach (var type in types)
        {
            var used = type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).SelectMany(TypesUsedBy);
            Assert.DoesNotContain(used, t => forbidden.Contains(t));
        }

        Assert.DoesNotContain(Enum.GetNames<ReferentKind>(), n => n.Contains("Note", StringComparison.Ordinal));
    }

    private static IEnumerable<Type> TypesUsedBy(MemberInfo member)
    {
        switch (member)
        {
            case PropertyInfo property:
                yield return property.PropertyType;
                break;
            case FieldInfo field:
                yield return field.FieldType;
                break;
            case MethodBase method:
                foreach (var parameter in method.GetParameters())
                {
                    yield return parameter.ParameterType;
                }

                if (method is MethodInfo info)
                {
                    yield return info.ReturnType;
                }

                break;
        }
    }
}
