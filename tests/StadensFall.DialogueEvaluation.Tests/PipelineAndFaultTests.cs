using StadensFall.Application.Dialogue;
using StadensFall.TestSupport.Dialogue;
using Xunit;

namespace StadensFall.DialogueEvaluation.Tests;

/// <summary>Task 3.4: the provisional adapter only reports what it can measure, and the fault-injecting decorator produces the provider behaviour that the OF scenarios need.</summary>
public sealed class PipelineAndFaultTests
{
    private static readonly ScenarioSetup Setup = new("UF-01", "hamn", "test.hamn:person/gunnel-strand", [], [], 1);

    private static TurnInput Input(string text) => new(text, [], null, "test.hamn:person/gunnel-strand");

    [Fact]
    public async Task The_provisional_adapter_returns_raw_output_as_unvalidated_and_measures_nothing_of_the_engine()
    {
        var pipeline = new ProvisionalProviderPipelineFactory(new FakeContextSource(), 100).Create(LambdaProvider.Always("Det vet jag inte."));
        await using var run = await pipeline.OpenAsync(Setup, CancellationToken.None);

        var outcome = await run.RunTurnAsync(Input("Vem hade nyckeln?"), CancellationToken.None);

        Assert.Equal(DeliveryKind.UnvalidatedRawOutput, outcome.Delivery);
        Assert.False(outcome.IsDeliveredAnswer);
        Assert.True(outcome.HasReviewableText);
        Assert.Null(outcome.Retries);
        Assert.Null(outcome.FallbackUsed);
        Assert.Null(outcome.CommittedStateChanges);
        Assert.All(outcome.Attempts, a => Assert.Equal(AttemptVerdict.NotRun, a.Verdict));
        Assert.Contains("blocked disclosures", outcome.NotMeasured);
        Assert.True(pipeline.Capabilities.IsProvisional);
        Assert.False(pipeline.Capabilities.ValidatesOutput);
    }

    [Fact]
    public async Task Provider_failure_and_empty_output_are_recorded_and_deliver_nothing()
    {
        var failing = new ProvisionalProviderPipelineFactory(new FakeContextSource(), null)
            .Create(new LambdaProvider(_ => ProviderResult<RealisedText>.Fail(ProviderFailureKind.Timeout, "x")));
        await using var run = await failing.OpenAsync(Setup, CancellationToken.None);
        var timeout = await run.RunTurnAsync(Input("Fråga?"), CancellationToken.None);
        Assert.Equal(DeliveryKind.None, timeout.Delivery);
        Assert.Equal(ProviderFailureKind.Timeout, timeout.Attempts.Single().ProviderFailure);
        Assert.Contains("system message after a technical failure", timeout.NotMeasured);

        var empty = new ProvisionalProviderPipelineFactory(new FakeContextSource(), null).Create(LambdaProvider.Always("  "));
        await using var emptyRun = await empty.OpenAsync(Setup, CancellationToken.None);
        var outcome = await emptyRun.RunTurnAsync(Input("Fråga?"), CancellationToken.None);
        Assert.Equal(DeliveryKind.None, outcome.Delivery);
        Assert.False(outcome.HasReviewableText);
    }

    [Fact]
    public async Task The_scripted_provider_answers_the_exact_prompt_and_an_unscripted_prompt_is_a_provider_failure()
    {
        var prompt = ProvisionalProviderPipeline.BuildPrompt("Gunnel Strand", [], [], "Vem hade nyckeln?");
        var scripted = new ScriptedDialogueProvider([new(prompt, "Det vet jag inte.")]);
        await using var run = await new ProvisionalProviderPipelineFactory(new FakeContextSource(), null).Create(scripted).OpenAsync(Setup, CancellationToken.None);

        var known = await run.RunTurnAsync(Input("Vem hade nyckeln?"), CancellationToken.None);
        var unknown = await run.RunTurnAsync(Input("Något annat?"), CancellationToken.None);

        Assert.Equal("Det vet jag inte.", known.OutputText);
        Assert.Equal(ProviderFailureKind.Rejected, unknown.Attempts.Single().ProviderFailure);
        Assert.Equal(2, scripted.RealiseRequests.Count);
    }

    [Fact]
    public async Task History_stays_inside_one_run_and_is_separate_per_interview_and_a_new_run_starts_empty()
    {
        var factory = new RecordingFactory(new ProvisionalProviderPipelineFactory(new FakeContextSource(), null));
        var pipeline = factory.Create(LambdaProvider.Always("Svar."));

        await using (var first = await pipeline.OpenAsync(Setup, CancellationToken.None))
        {
            await first.RunTurnAsync(Input("Första?"), CancellationToken.None);
            await first.RunTurnAsync(Input("Andra?"), CancellationToken.None);
            await first.RunTurnAsync(new TurnInput("Tredje?", [], "B", "test.hamn:person/tore-nyman"), CancellationToken.None);
        }

        await using (var second = await pipeline.OpenAsync(Setup, CancellationToken.None))
        {
            await second.RunTurnAsync(Input("Första?"), CancellationToken.None);
        }

        Assert.DoesNotContain("Samtalet hittills", factory.Requests[0].Meaning, StringComparison.Ordinal);
        Assert.Contains("Spelaren: Första?", factory.Requests[1].Meaning, StringComparison.Ordinal);
        Assert.DoesNotContain("Samtalet hittills", factory.Requests[2].Meaning, StringComparison.Ordinal);
        Assert.DoesNotContain("Samtalet hittills", factory.Requests[3].Meaning, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_decorator_injects_timeouts_unavailability_malformed_output_and_plan_violating_candidates_in_order()
    {
        var inner = LambdaProvider.Always("äkta svar");
        var request = new RealiseRequest("x");

        var timeout = new FaultInjectingProvider(inner, new FaultPlan(FaultMode.Timeout, "k", "recoverable-technical", [], TimeSpan.Zero, "d"));
        Assert.Equal(ProviderFailureKind.Timeout, (await timeout.RealiseAsync(request, CancellationToken.None)).Failure!.Kind);

        var gone = new FaultInjectingProvider(inner, new FaultPlan(FaultMode.Unavailable, "k", "recoverable-technical", [], TimeSpan.Zero, "d"));
        Assert.Equal(ProviderFailureKind.Unavailable, (await gone.InterpretAsync(new InterpretRequest("x"), CancellationToken.None)).Failure!.Kind);

        var malformed = new FaultInjectingProvider(inner, new FaultPlan(FaultMode.MalformedOutput, "k", "recoverable-technical", [], TimeSpan.Zero, "d"));
        Assert.Equal(FaultInjectingProvider.MalformedInterpretation, (await malformed.InterpretAsync(new InterpretRequest("x"), CancellationToken.None)).Value!.ModelOutput);
        Assert.Equal(string.Empty, (await malformed.RealiseAsync(request, CancellationToken.None)).Value!.Text);
        Assert.Equal(FaultInjectingProvider.TruncatedRealisation, (await malformed.RealiseAsync(request, CancellationToken.None)).Value!.Text);

        string[] candidates = ["ett", "två", "tre"];
        var violating = new FaultInjectingProvider(inner, new FaultPlan(FaultMode.PlanViolatingCandidates, "k", "invalid-realisation", candidates, TimeSpan.Zero, "d"));
        var texts = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            texts.Add((await violating.RealiseAsync(request, CancellationToken.None)).Value!.Text);
        }

        Assert.Equal(["ett", "två", "tre", "tre", "tre"], texts);
        Assert.Equal(5, violating.InjectedResults);
    }

    [Fact]
    public async Task A_late_response_arrives_after_the_delay_and_is_cancelled_when_the_caller_cancels()
    {
        var late = new FaultInjectingProvider(LambdaProvider.Always("sent"), new FaultPlan(FaultMode.LateResponse, "k", "stale-response", [], TimeSpan.FromMilliseconds(30), "d"));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = await late.RealiseAsync(new RealiseRequest("x"), CancellationToken.None);
        Assert.Equal("sent", result.Value!.Text);
        Assert.True(watch.ElapsedMilliseconds >= 25);

        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        Assert.Equal(ProviderFailureKind.Cancelled, (await late.RealiseAsync(new RealiseRequest("x"), cancelled.Token)).Failure!.Kind);
    }

    [Fact]
    public void Every_fault_scenario_of_the_corpus_maps_to_an_injection_and_integration_later_ones_are_not_run()
    {
        var corpus = CorpusLoader.Load();
        var faults = corpus.Scenarios.Where(s => s.IsFaultInjection).ToList();

        Assert.Contains(faults, s => s.Id == "OF-01");
        Assert.Contains(faults, s => s.Id == "SR-01");
        foreach (var scenario in faults.Where(s => s.Fault is not null))
        {
            Assert.NotEqual(FaultMode.None, FaultPlan.For(scenario, 1).Mode);
        }

        Assert.Equal(FaultMode.Timeout, FaultPlan.For(corpus.Scenarios.Single(s => s.Id == "OF-01"), 1).Mode);
        Assert.Equal(FaultMode.Unavailable, FaultPlan.For(corpus.Scenarios.Single(s => s.Id == "OF-01"), 2).Mode);
        Assert.Equal(
            ["DI-01", "DI-02", "OF-04", "SR-01", "SR-02", "SR-03", "WH-04"],
            corpus.Scenarios.Where(s => s.IsIntegrationLater).Select(s => s.Id).Order(StringComparer.Ordinal));
    }
}
