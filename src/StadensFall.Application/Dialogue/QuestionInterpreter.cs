using StadensFall.Core.Dialogue;

namespace StadensFall.Application.Dialogue;

/// <summary>Why a Player text was refused before it reached the model.</summary>
public enum PlayerTextProblem
{
    Empty,

    /// <summary>Longer than <see cref="InterpretationLimits.MaxPlayerTextLength"/>. It is refused for the Player to shorten and never cut.</summary>
    TooLong,
}

/// <summary>The outcome of interpreting one Player text. Exactly one of the four forms. None of them changes any game state.</summary>
public abstract record InterpretationResult
{
    private protected InterpretationResult()
    {
    }

    /// <summary>The proposal was usable and validated. The turn may still need a clarification (<see cref="ValidatedInterpretation.Clarification"/>).</summary>
    public sealed record Interpreted(ValidatedInterpretation Turn) : InterpretationResult;

    /// <summary>The Player text was refused before any model call.</summary>
    public sealed record TextRejected(PlayerTextProblem Problem) : InterpretationResult;

    /// <summary>The provider failed, was unavailable or was cancelled. A recoverable error: nothing is guessed in its place and there is no other provider (R36.3). The message is a developer diagnostic.</summary>
    public sealed record ProviderFailed(ProviderFailureKind Kind, string Message) : InterpretationResult;

    /// <summary>The model answered, but its output could not be used. Whether to retry, ask for a clarification or use a neutral reply is task 3.10.</summary>
    public sealed record Unusable(UnusableReason Reason) : InterpretationResult;
}

/// <summary>Technical settings of one interpretation call. Never gameplay data.</summary>
/// <param name="MaxTokens">Upper bound on generated tokens. The structured answer for six units fits comfortably.</param>
/// <param name="Seed">Optional sampling seed (see <see cref="InterpretRequest.Seed"/>).</param>
public sealed record InterpretationOptions(int? MaxTokens = 700, int? Seed = null);

/// <summary>
/// Interprets one Player text for one interview (task 3.5, R37.1 to R37.7, design.md section 9). It asks the provider for a proposal, reads it, and lets
/// <see cref="InterpretationValidator"/> accept it against the bounded permitted context. It is model independent: with the <c>ScriptedDialogueProvider</c> it is deterministic.
/// <para>
/// <b>What it does not do.</b> It changes no state: not the session, not knowledge, not statements, not the investigation. The caller remembers an accepted turn
/// (<see cref="InterviewSession.RememberTurn"/>) when the turn is committed (task 3.10), and a stale or discarded result (task 3.13) therefore leaves no trace. It chooses no response
/// meaning (task 3.6), writes no clarification wording (task 3.10), retries nothing and has no queue.
/// </para>
/// </summary>
public sealed class QuestionInterpreter(IDialogueProvider provider, InterpretationOptions? options = null)
{
    private readonly IDialogueProvider _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    private readonly InterpretationOptions _options = options ?? new InterpretationOptions();

    /// <param name="session">The interview. Its interviewee is the only interviewee.</param>
    /// <param name="context">The permitted context built for this session and this Player text. A context built for another interviewee is refused.</param>
    /// <param name="playerText">The Player's text, exactly as typed.</param>
    public async Task<InterpretationResult> InterpretAsync(InterviewSession session, InterpretationContext context, string playerText, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Interviewee.Equals(session.Interviewee))
        {
            throw new ArgumentException("The context was built for another interviewee. An interview has exactly one interviewee.", nameof(context));
        }

        if (string.IsNullOrWhiteSpace(playerText))
        {
            return new InterpretationResult.TextRejected(PlayerTextProblem.Empty);
        }

        if (playerText.Length > InterpretationLimits.MaxPlayerTextLength)
        {
            return new InterpretationResult.TextRejected(PlayerTextProblem.TooLong);
        }

        var request = new InterpretRequest(
            InterpretationPrompt.BuildPlayerData(context, playerText),
            InterpretationPrompt.BuildSystemText(context),
            _options.MaxTokens,
            _options.Seed);
        var answer = await _provider.InterpretAsync(request, cancellationToken).ConfigureAwait(false);
        if (!answer.IsSuccess)
        {
            return new InterpretationResult.ProviderFailed(answer.Failure!.Kind, answer.Failure.Message);
        }

        var parsed = InterpretationProposalParser.Parse(answer.Value!.ModelOutput);
        if (!parsed.IsSuccess)
        {
            return new InterpretationResult.Unusable(UnusableReason.MalformedProposal);
        }

        return InterpretationValidator.Validate(parsed.Proposal!, context, playerText) switch
        {
            InterpretationValidation.Valid valid => new InterpretationResult.Interpreted(valid.Interpretation),
            InterpretationValidation.Unusable unusable => new InterpretationResult.Unusable(unusable.Reason),
            _ => throw new InvalidOperationException("Unknown validation outcome."),
        };
    }
}
