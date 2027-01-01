using StadensFall.Application.Commands;
using StadensFall.Application.Dialogue;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 3.11, Property 18 on the loaded synthetic packages (both definitions, through the real content pipeline and the real <see cref="GameSession"/>): **Validates: Requirements R40.2, R40.3, R40.6,
/// R40.7, R40.9.** A seed picks an authored narrative entry of the package (a disclosing one, a withholding one or a topic nobody has an entry for), a retry bound and a script of provider answers
/// that are each built to be either exactly the authorised wording of the selected meaning, the authorised wording with one added violation, a violation alone or a provider failure. The oracle is
/// the construction: only an answer that equals the authorised wording is permitted. The real delivery must equal the first permitted answer within the bound (or the deterministic fallback by meaning
/// kind, or a technical state), a rejected or discarded answer must change nothing when it is sent to the commit, and the delivered turn is committed once however often it is sent.
/// The generated property test with the full oracle and the teeth is <c>DialogueAnswerPropertyTests</c> in the Core tests.
/// </summary>
public sealed class DialogueAnswerLoadedPackageTests
{
    private const int Seeds = 60;

    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    private static readonly ProviderFailureKind?[] HardFailures = [ProviderFailureKind.Unavailable, ProviderFailureKind.Timeout, ProviderFailureKind.Cancelled, ProviderFailureKind.Rejected];

    private static readonly string[] Violations = ["Det var Karin.", "Nej.", "Det var igår.", "Jag tror det.", "Jag minns inte.", "Det stämmer.", "Det var två.", "Båten var röd."];

    private sealed class Scripted(IReadOnlyList<(ProviderFailureKind? Failure, string? Text)> script) : IDialogueProvider
    {
        private int _next;

        public int Calls => _next;

        public ProviderInfo Info { get; } = new(new Uri("http://localhost/script"), "script", "test");

        public Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(ProviderResult<InterpretedQuestion>.Fail(ProviderFailureKind.Rejected, "none"));

        public Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken)
        {
            var (failure, text) = script[Math.Min(_next++, script.Count - 1)];
            return Task.FromResult(failure is { } kind ? ProviderResult<RealisedText>.Fail(kind, "scripted") : ProviderResult<RealisedText>.Success(new RealisedText(text!)));
        }
    }

    private static string Fingerprint(Rig rig) =>
        string.Join(
            '|',
            rig.World.Statements.Count,
            rig.World.Statements.Entries.Count(e => rig.World.KnownStatements.Knows(e.Id)),
            rig.World.Interviews.Transcripts.Turns.Count,
            rig.World.Interviews.Claims.Count,
            string.Join(',', rig.World.Narratives.Select(n => rig.World.Interviews.Interpersonal.For(new Reference<PersonKind>(n.Person))?.Cooperation.Value.ToString() ?? "-")));

    private static int Cooperation(Rig rig, Reference<PersonKind> person) => rig.World.Interviews.Interpersonal.For(person)?.Cooperation.Value ?? -1;

    private static CommandResult Commit(Rig rig, Reference<PersonKind> person, ValidatedInterpretation interpretation, ResponsePlan plan, string turn, DeliveryKind kind, string? text, ValidationContext context) =>
        rig.Session.Execute(new CommitInterviewTurn(rig.NextId(), rig.World.Token, new TurnCommitId(turn), person, interpretation, plan, [new DeliveredUnit(0, kind, text!)], context));

    [Theory]
    [MemberData(nameof(Names))]
    public void Seeded_scripted_provider_answers_are_validated_once_delivered_and_committed_once_on_the_loaded_package(string name)
    {
        var seen = new List<string>();
        for (var seed = 0; seed < Seeds; seed++)
        {
            var problem = Check(name, seed, seen);
            Assert.True(problem is null, $"{name}, seed {seed}: {problem}");
        }

        // the seeds reach the shapes that matter: a recorded statement, a technical state, a fallback, a provider answer accepted on a retry, a refused generation
        foreach (var shape in new[] { "statement", "technical", "fallback", "provider wording", "refused generation" })
        {
            Assert.True(seen.Count(s => s == shape) >= 5, $"{shape} is rare on {name}: {string.Join(", ", seen.GroupBy(s => s).Select(g => g.Key + "=" + g.Count()))}");
        }
    }

    private static string? Check(string name, int seed, List<string> seen)
    {
        var r = new Random(seed);
        var rig = new Rig(name);
        var narrative = rig.World.Narratives[r.Next(rig.World.Narratives.Count)];
        var topic = r.Next(10) == 0 ? $"{rig.Namespace}:prop/ingen" : narrative.Topic;
        var person = new Reference<PersonKind>(narrative.Person);
        var interpretation = new ValidatedInterpretation("Fråga", [new QuestionUnit(0, "Fråga", UnitIntent.Question, [], null, null, null)]);
        var plan = ResponsePlanner.Plan(rig.World.HoldingsOf(narrative.Person), interpretation, [new TopicSelection(0, new PropositionId(AuthoredId.Parse(topic).Value))]);
        var shaped = CooperationShaping.Shape(plan, rig.World.Interviews.Interpersonal.For(person));
        var unit = shaped.Units[0];
        var authorised = DeterministicWording.FallbackText(unit);
        var context = InterviewTurnService.ContextFor(interpretation, plan, "Person");
        var bound = r.Next(1, 4);

        // the script: each answer is built so that the oracle knows whether it is permitted
        var script = Enumerable.Range(0, 4).Select<int, (ProviderFailureKind? Failure, string? Text)>(_ =>
        {
            var roll = r.Next(100);
            var violation = Violations[r.Next(Violations.Length)];
            return roll switch
            {
                < 35 => (null, authorised ?? "Det är så."),
                < 60 => (null, (authorised ?? "Det är så.") + " " + violation),
                < 75 => (null, violation),
                < 85 => (null, r.Next(2) == 0 ? string.Empty : "   "),
                < 93 => (ProviderFailureKind.Malformed, null),
                _ => (HardFailures[r.Next(HardFailures.Length)], null),
            };
        }).ToList();

        var before = Fingerprint(rig);
        var provider = new Scripted(script);
        var delivered = new InterviewTurnService(provider, SemanticValidator.Default, new DeliveryPolicy(bound)).DeliverAsync(shaped, plan, interpretation, "Person", CancellationToken.None).GetAwaiter().GetResult();
        if (Fingerprint(rig) != before)
        {
            return "delivering changed the session";
        }

        // the contract's delivery, by construction
        TechnicalState? technical = null;
        string? expectedText = null;
        var expectedKind = DeliveryKind.ProviderWording;
        var refused = new List<string>();
        var calls = 0;
        if (authorised is null)
        {
            technical = TechnicalState.ContentLimitation;
        }
        else
        {
            for (var attempt = 0; attempt < bound && expectedText is null && technical is null; attempt++)
            {
                var (failure, text) = script[attempt];
                calls++;
                if (failure is { } kind)
                {
                    technical = kind == ProviderFailureKind.Malformed ? null : TechnicalState.ProviderUnavailable;
                    continue;
                }

                if ((text ?? string.Empty).Trim() == authorised)
                {
                    expectedText = authorised;
                }
                else
                {
                    refused.Add(text ?? string.Empty);
                }
            }

            if (technical is null && expectedText is null)
            {
                expectedText = authorised;
                expectedKind = unit.Meaning switch { ResponseMeaning.Assert => DeliveryKind.AuthoredFragments, ResponseMeaning.Clarify => DeliveryKind.Clarification, _ => DeliveryKind.NeutralResponse };
            }
        }

        if (delivered.Technical != technical || delivered.ProviderCalls != calls)
        {
            return $"technical {delivered.Technical?.ToString() ?? "none"} with {delivered.ProviderCalls} calls where the contract gives {technical?.ToString() ?? "none"} with {calls}";
        }

        if (technical is null && (delivered.Units.Length != 1 || delivered.Units[0].Text != expectedText || delivered.Units[0].Kind != expectedKind))
        {
            return $"delivered {string.Join(" / ", delivered.Units.Select(u => u.Kind + " " + u.Text))} where the contract gives {expectedKind} {expectedText}";
        }

        // a rejected or discarded generation sent to the commit records nothing and changes nothing
        foreach (var candidate in refused.Append("Det var Karin."))
        {
            var result = Commit(rig, person, interpretation, plan, $"discarded-{seed}-{candidate.Length}", DeliveryKind.ProviderWording, candidate, context);
            if (result.IsAccepted || Fingerprint(rig) != before)
            {
                return $"the rejected generation '{candidate}' was accepted by the commit or changed the session";
            }
        }

        seen.AddRange(refused.Select(_ => "refused generation"));
        if (technical is not null)
        {
            seen.Add("technical");
            return Fingerprint(rig) == before ? null : "a technical state changed the session";
        }

        seen.Add(delivered.Units[0].Kind == DeliveryKind.ProviderWording ? "provider wording" : "fallback");

        // the delivered turn is committed once, however often it is sent
        var cooperation = Cooperation(rig, person);
        var statements = rig.World.Statements.Count;
        var turn = $"turn-{seed}";
        var first = Commit(rig, person, interpretation, plan, turn, delivered.Units[0].Kind, delivered.Units[0].Text, delivered.Context);
        if (!first.IsAccepted)
        {
            return "the commit refused an answer that the delivery had validated";
        }

        var after = Fingerprint(rig);
        var disclosed = unit.Meaning is ResponseMeaning.Assert assertion && rig.World.Narratives.Any(n => n.Discloses && assertion.Entries.Any(e => e.ToString() == n.EntryId));
        if (rig.World.Statements.Count - statements != (disclosed && unit.Meaning is ResponseMeaning.Assert ? 1 : 0))
        {
            return $"{rig.World.Statements.Count - statements} statements for a turn that said {(disclosed ? "one disclosing entry" : "nothing")}";
        }

        if (rig.World.Interviews.Transcripts.Turns.Count != 1 || rig.World.Interviews.Transcripts.Turns[0].Units[0].DeliveredText != delivered.Units[0].Text || Math.Abs(Cooperation(rig, person) - cooperation) > 1)
        {
            return "the transcript is not the delivered turn once, or cooperation moved more than one step";
        }

        seen.AddRange(rig.World.Statements.Entries.Select(_ => "statement"));
        foreach (var statement in rig.World.Statements.Entries)
        {
            if (statement.PermittedBy is null || !rig.World.Narratives.Any(n => n.EntryId == statement.PermittedBy.ToString()) || !rig.World.KnownStatements.Knows(statement.Id))
            {
                return "a statement is not from an authored entry or the Player did not learn it";
            }
        }

        for (var again = 0; again < r.Next(1, 5); again++)
        {
            var repeated = Commit(rig, person, interpretation, plan, turn, delivered.Units[0].Kind, delivered.Units[0].Text, delivered.Context);
            if (!repeated.IsAccepted || Fingerprint(rig) != after)
            {
                return "committing the same turn again changed the session";
            }
        }

        return null;
    }
}
