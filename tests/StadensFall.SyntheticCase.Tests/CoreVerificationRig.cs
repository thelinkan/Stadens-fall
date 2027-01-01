using System.Collections;
using System.Reflection;
using System.Text;
using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// The harness actions that play each role in the core verification (task 2.32), per synthetic definition. They are only player actions (the same verbs as the scripts). Which of
/// them is enough to solve the case is a property of the authored content, so every role is checked by outcome and never assumed. Roles:
/// <list type="bullet">
/// <item><b>Key</b>: the means (a securable item). Alone it gives supplementation (an authored combination that also applies to an incorrect suspect).</item>
/// <item><b>Presence</b>: the opportunity (one source). Alone it establishes nothing, and with the key it is sufficient.</item>
/// <item><b>Motive</b>: strong motive. <b>Interview</b>: a transcript that supports presence. <b>Independent</b>: a presence item from another origin than the interview.</item>
/// <item><b>AreaSource</b> with <b>Area1</b> and <b>Area2</b>: one source with two capture areas that hold distinct evidence items.</item>
/// </list>
/// </summary>
internal sealed record Plan(
    string Right,
    string Wrong,
    string KeySource,
    string Key,
    string PresenceSource,
    string Presence,
    string Motive,
    string Interview,
    string Independent,
    string AreaSource,
    string Area1,
    string Area2)
{
    public static Plan Of(string name) => name switch
    {
        "hamn" => new(
            "ragnar", "siv", "nyckel", "secure nyckel", "besoksbok", "photo besoksbok sida-1", "copy skuldbrev", "copy forhor-gunnel", "photo besoksbok sida-2",
            "besoksbok", "sida-1", "sida-2"),
        "skog" => new(
            "bo", "lena", "stugnyckel", "secure stugnyckel", "vagbomslogg", "copy vagbomslogg", "photo kassabok kvartal-1", "copy forhor-britt", "copy vagbomslogg",
            "kassabok", "kvartal-1", "kvartal-2"),
        _ => throw new ArgumentException($"There is no plan for '{name}'.", nameof(name)),
    };
}

/// <summary>
/// One synthetic investigation for a verification test: the real world (<see cref="SyntheticWorld"/>), the text harness that drives it, and helpers that submit through the real
/// <see cref="GameSession"/> command boundary. Nothing here changes state behind the boundary.
/// </summary>
internal sealed class Rig
{
    private const string CareerHex = "0123456789abcdef0123456789abcdef";
    private long _command = 10_000;

    public Rig(string name)
    {
        Spec = SyntheticSpecs.All.Single(s => s.Name == name);
        Plan = Plan.Of(name);
        World = SyntheticWorld.Build(Spec);
        Harness = new TextHarness(World);
    }

    public SyntheticSpec Spec { get; }

    public Plan Plan { get; }

    public SyntheticWorld World { get; }

    public TextHarness Harness { get; }

    public GameSession Session => World.Session;

    public CommandId NextId() => new(++_command);

    private long _turn;

    /// <summary>
    /// One interview turn through the real commit (task 3.10): the question is one unit with the given topic, Game_Core plans the meaning from the holdings of the person, the answer is the
    /// deterministic fallback of the meaning (authored fragments or the fixed neutral phrase, no model) and the session command records it. <paramref name="turn"/> repeats an identity to test
    /// idempotence. A person without state, an unknown topic or a withholding entry are planned like any other and leave the meaning the planner chooses.
    /// </summary>
    public CommandResult Commit(EntityId person, string topic, string? turn = null)
    {
        var interviewee = new Reference<PersonKind>(person);
        var topicId = new PropositionId(AuthoredId.Parse(topic).Value);
        var interpretation = new ValidatedInterpretation("Fråga", [new QuestionUnit(0, "Fråga", UnitIntent.Question, [], null, null, null)]);
        var plan = ResponsePlanner.Plan(World.HoldingsOf(person), interpretation, [new TopicSelection(0, topicId)]);
        var shaped = CooperationShaping.Shape(plan, World.Interviews.Interpersonal.For(interviewee));
        var unit = shaped.Units[0];
        var text = DeterministicWording.FallbackText(unit) ?? throw new InvalidOperationException("The plan has no deterministic wording.");
        var kind = unit.Meaning switch
        {
            ResponseMeaning.Assert => DeliveryKind.AuthoredFragments,
            ResponseMeaning.Clarify => DeliveryKind.Clarification,
            _ => DeliveryKind.NeutralResponse,
        };
        return Session.Execute(new CommitInterviewTurn(
            NextId(),
            World.Token,
            new TurnCommitId(turn ?? "rig-turn-" + ++_turn),
            interviewee,
            interpretation,
            plan,
            [new DeliveredUnit(0, kind, text)],
            new ValidationContext(["Fråga"])));
    }

    /// <summary>Runs harness lines. Records are named r1, r2, ... in the order they are acquired.</summary>
    public string Do(params string[] lines) => Harness.Run(string.Join("\n", lines));

    public RecordId Id(string alias) => Harness.Record(alias) ?? throw new InvalidOperationException($"No record is named {alias}.");

    public AcquiredRecord Record(string alias) => World.Investigation.FindRecord(Id(alias))!;

    public EntityId Person(string alias) => World.People[alias];

    public EntityId SourceId(string alias)
    {
        var source = Spec.Sources.Single(s => s.Alias == alias);
        return EntityId.Authored(source.Kind == SourceKind.Document ? EntityKind.Record : EntityKind.Object, AuthoredId.Parse(source.Id).Value);
    }

    public string Namespace => Spec.MysteryId[..Spec.MysteryId.IndexOf(':', StringComparison.Ordinal)];

    public CommandResult Submit(string suspect, params string[] records) => SubmitIds([Person(suspect)], records.Select(Id));

    public CommandResult SubmitIds(IReadOnlyList<EntityId> suspects, IEnumerable<RecordId> records) =>
        Session.Execute(new SubmitCase(NextId(), World.Token, new Submission(suspects, [.. records])));

    /// <summary>The closed feedback category of an accepted submission.</summary>
    public static FeedbackCategory Category(CommandResult result) => Meaning(result).Category;

    public static FeedbackMeaning Meaning(CommandResult result)
    {
        Assert.True(result.IsAccepted, "The submission was rejected as invalid.");
        return Assert.IsType<CommandOutput.CaseFeedback>(result.Output).Meaning;
    }

    /// <summary>The evaluator called directly on records that the session holds. It changes nothing (the solution store is not touched).</summary>
    public EvaluationOutcome Evaluate(EntityId suspect, IEnumerable<AcquiredRecord> records)
    {
        var list = records.ToList();
        return new CaseEvaluator().Evaluate(new Submission([suspect], [.. list.Select(r => r.Id)]), list, World.Rules);
    }

    /// <summary>A record identifier that no acquisition ever made.</summary>
    public static RecordId NeverAcquired() =>
        new(EntityIdentity.From(new GeneratedId(CareerId.Parse(CareerHex).Value, 9_999)));

    /// <summary>Everything that a player-facing value exposes, as text: every string and every identifier it holds, recursively. Used to check what is absent from it.</summary>
    public static string Exposed(params object?[] values)
    {
        var builder = new StringBuilder();
        foreach (var value in values)
        {
            Flatten(value, builder, 0);
        }

        return builder.ToString();
    }

    private static void Flatten(object? value, StringBuilder builder, int depth)
    {
        if (value is null || depth > 8)
        {
            return;
        }

        if (value is string text)
        {
            builder.Append(text).Append('\n');
            return;
        }

        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum)
        {
            builder.Append(value).Append('\n');
            return;
        }

        if (value is IEnumerable sequence)
        {
            foreach (var item in sequence)
            {
                Flatten(item, builder, depth + 1);
            }

            return;
        }

        builder.Append(value).Append('\n');
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0))
        {
            Flatten(property.GetValue(value), builder, depth + 1);
        }
    }

    /// <summary>
    /// Test-only direct call that makes a source unreachable, because no approved production operation moves, locks away or removes a source before the scheduler (6.x). It uses the
    /// same technique as task 2.24 (<c>ReadingVersusAcquiringPropertyTests.SourceMutation</c>): reflection on the private source table, so no production API exists for a test.
    /// </summary>
    public void MakeInaccessible(EntityId source)
    {
        var field = typeof(InvestigationState).GetField("_sources", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("The private source table of InvestigationState was not found. This test-only mechanism must follow a rename.");
        var table = (Dictionary<EntityId, Source>)field.GetValue(World.Investigation)!;
        var s = table[source];
        table[source] = new Source(s.Id, s.Kind, s.LocatedAt, SourceState.Inaccessible, s.Custody, s.Permitted, s.Content, s.CaptureAreas, s.AllowsWholeCapture, s.ContextText);
    }
}
