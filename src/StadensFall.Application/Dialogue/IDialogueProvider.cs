namespace StadensFall.Application.Dialogue;

// SPIKE-LEVEL CONTRACT (task 1.5, OD-07 direction). Minimal connectivity operation only. Task 3.1 replaces
// GenerateAsync with InterpretAsync and RealiseAsync and extends ProviderInfo (design.md section 9).

/// <summary>Values-only request. No game-state reference and no command execution (R36.4).</summary>
/// <param name="Prompt">User prompt text.</param>
/// <param name="System">Optional system instruction.</param>
/// <param name="MaxTokens">Optional upper bound on generated tokens.</param>
public sealed record GenerateRequest(string Prompt, string? System = null, int? MaxTokens = null);

/// <summary>Values-only response.</summary>
public sealed record GenerateResponse(string Text);

/// <summary>Replaceable adapter to a local model runtime. Implementations accept local endpoints only (R36.2).</summary>
public interface IDialogueProvider
{
    ProviderInfo Info { get; }

    Task<ProviderResult<GenerateResponse>> GenerateAsync(GenerateRequest request, CancellationToken cancellationToken);
}
