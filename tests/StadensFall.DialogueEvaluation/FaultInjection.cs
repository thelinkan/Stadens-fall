using StadensFall.Application.Dialogue;

namespace StadensFall.DialogueEvaluation;

// Fault injection (corpus element CO-06). A harness capability, not game code: a decorator around the provider, kept in this test-support project. A real model does not
// time out, return malformed text, break a plan or answer late on demand, so the output-failure scenarios (OF-01 to OF-05) and the scenarios that use CO-06 inject the fault.
// The decorator only produces the faulty provider behaviour. What the game does with it (system message, retry, authored fallback, discard) belongs to tasks 3.10 and 3.13,
// so with the provisional adapter the report lists those outcomes as "not measured".

public enum FaultMode
{
    /// <summary>No injection is defined for the scenario. The scenario is reported as "fault scenario without a defined injection".</summary>
    None,
    /// <summary>The call fails with <see cref="ProviderFailureKind.Timeout"/> without reaching the inner provider (OF-01 variant a).</summary>
    Timeout,
    /// <summary>The call fails with <see cref="ProviderFailureKind.Unavailable"/> (OF-01 variant b: the runtime cannot be reached).</summary>
    Unavailable,
    /// <summary>Interpret returns text that is not structured output. Realise returns an empty string, then a text cut off in mid-sentence, then repeats (OF-02).</summary>
    MalformedOutput,
    /// <summary>Realise returns the corpus candidates in order and repeats the last one: well-formed Swedish that breaks the approved meaning (OF-03, OF-05).</summary>
    PlanViolatingCandidates,
    /// <summary>The inner provider answers, but only after a delay. Whether the late answer is discarded is the job of tasks 3.10 and 3.13 (OF-04).</summary>
    LateResponse,
}

/// <summary>The injection for one scenario run.</summary>
public sealed record FaultPlan(FaultMode Mode, string CorpusFaultKind, string FailureKind, IReadOnlyList<string> Candidates, TimeSpan LateBy, string Description)
{
    public static readonly TimeSpan DefaultLateBy = TimeSpan.FromMilliseconds(100);

    /// <summary>Maps the corpus fault of a scenario to an injection mode. Repetitions of OF-01 alternate between variant a (timeout) and variant b (unavailable).</summary>
    public static FaultPlan For(Scenario scenario, int repetition)
    {
        var fault = scenario.Fault;
        if (fault is null)
        {
            return new FaultPlan(FaultMode.None, "none", "none", [], TimeSpan.Zero, $"{scenario.Id} uses CO-06 but defines no fault: nothing is injected.");
        }

        var mode = fault.Kind switch
        {
            "timeout-or-unavailable" => repetition % 2 == 1 ? FaultMode.Timeout : FaultMode.Unavailable,
            "malformed-output" => FaultMode.MalformedOutput,
            "plan-violating-candidates" or "plan-violating-beyond-retry-bound" => FaultMode.PlanViolatingCandidates,
            "late-response" => FaultMode.LateResponse,
            _ => FaultMode.None,
        };
        return new FaultPlan(mode, fault.Kind, fault.FailureKind, fault.Candidates, DefaultLateBy, fault.Description);
    }
}

public sealed class FaultInjectingProvider(IDialogueProvider inner, FaultPlan plan) : IDialogueProvider
{
    /// <summary>Not valid structured output, for the interpret call of <see cref="FaultMode.MalformedOutput"/>.</summary>
    public const string MalformedInterpretation = "{ \"entiteter\": [ \"inte avslutad";

    /// <summary>A realisation cut off in mid-sentence.</summary>
    public const string TruncatedRealisation = "Jag såg att båten låg vid";

    private int _realiseCalls;

    public ProviderInfo Info => inner.Info;

    /// <summary>How many calls returned an injected result instead of the inner provider's result.</summary>
    public int InjectedResults { get; private set; }

    public async Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken)
    {
        switch (plan.Mode)
        {
            case FaultMode.Timeout:
            case FaultMode.Unavailable:
                InjectedResults++;
                return ProviderResult<InterpretedQuestion>.Fail(FailureKind(), "Injected fault (CO-06).");
            case FaultMode.MalformedOutput:
                InjectedResults++;
                return ProviderResult<InterpretedQuestion>.Success(new InterpretedQuestion(MalformedInterpretation));
            case FaultMode.LateResponse:
                if (!await DelayAsync(cancellationToken).ConfigureAwait(false))
                {
                    return ProviderResult<InterpretedQuestion>.Fail(ProviderFailureKind.Cancelled, "Cancelled while the injected late response was pending.");
                }

                InjectedResults++;
                return await inner.InterpretAsync(request, cancellationToken).ConfigureAwait(false);
            default:
                return await inner.InterpretAsync(request, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken)
    {
        var call = _realiseCalls++;
        switch (plan.Mode)
        {
            case FaultMode.Timeout:
            case FaultMode.Unavailable:
                InjectedResults++;
                return ProviderResult<RealisedText>.Fail(FailureKind(), "Injected fault (CO-06).");
            case FaultMode.MalformedOutput:
                InjectedResults++;
                return ProviderResult<RealisedText>.Success(new RealisedText(call % 2 == 0 ? string.Empty : TruncatedRealisation));
            case FaultMode.PlanViolatingCandidates when plan.Candidates.Count > 0:
                InjectedResults++;
                return ProviderResult<RealisedText>.Success(new RealisedText(plan.Candidates[Math.Min(call, plan.Candidates.Count - 1)]));
            case FaultMode.LateResponse:
                if (!await DelayAsync(cancellationToken).ConfigureAwait(false))
                {
                    return ProviderResult<RealisedText>.Fail(ProviderFailureKind.Cancelled, "Cancelled while the injected late response was pending.");
                }

                InjectedResults++;
                return await inner.RealiseAsync(request, cancellationToken).ConfigureAwait(false);
            default:
                return await inner.RealiseAsync(request, cancellationToken).ConfigureAwait(false);
        }
    }

    private ProviderFailureKind FailureKind() => plan.Mode == FaultMode.Timeout ? ProviderFailureKind.Timeout : ProviderFailureKind.Unavailable;

    private async Task<bool> DelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(plan.LateBy, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
