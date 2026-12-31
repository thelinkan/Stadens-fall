using System.Diagnostics;
using StadensFall.Application.Dialogue;
using StadensFall.Dialogue;
using Xunit;

namespace StadensFall.Dialogue.Tests;

/// <summary>
/// Real local-endpoint check (task 1.5). Separate from the fast suite (R15.2): it runs only when
/// STADENSFALL_RUN_LOCAL_INFERENCE=1 and is otherwise reported as skipped. The model is the spike's connectivity
/// model only, not the game's dialogue model (OD-07). Overrides: STADENSFALL_OLLAMA_ENDPOINT, STADENSFALL_OLLAMA_MODEL.
/// </summary>
[Trait("Category", "LocalInference")]
public class LocalInferenceIntegrationTests
{
    [Fact]
    public async Task Real_local_ollama_returns_non_empty_text()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable("STADENSFALL_RUN_LOCAL_INFERENCE") == "1",
            "Set STADENSFALL_RUN_LOCAL_INFERENCE=1 to run against a local Ollama.");

        var endpoint = Environment.GetEnvironmentVariable("STADENSFALL_OLLAMA_ENDPOINT") ?? "http://localhost:11434";
        var model = Environment.GetEnvironmentVariable("STADENSFALL_OLLAMA_MODEL") ?? "qwen2.5:0.5b";
        using var provider = OllamaDialogueProvider.Create(new OllamaOptions(endpoint, model, TimeSpan.FromSeconds(120))).Value!;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(150));
        var watch = Stopwatch.StartNew();
        var realised = await provider.RealiseAsync(new RealiseRequest("Say hello in one short sentence.", MaxTokens: 32), cts.Token);
        watch.Stop();
        var realiseMs = watch.ElapsedMilliseconds;

        watch.Restart();
        var interpreted = await provider.InterpretAsync(new InterpretRequest("Say hello in one short sentence.", MaxTokens: 32), cts.Token);
        watch.Stop();

        // Plumbing check only (task 3.1): both operations reach the real local runtime and return text. No dialogue quality is assessed.
        var report = $"model={model} realise_ms={realiseMs} interpret_ms={watch.ElapsedMilliseconds} (indicative, one machine) "
            + (realised.IsSuccess ? $"realise_text={realised.Value!.Text} " : $"realise_failure={realised.Failure} ")
            + (interpreted.IsSuccess ? $"interpret_text={interpreted.Value!.ModelOutput}" : $"interpret_failure={interpreted.Failure}");
        var path = Path.Combine(AppContext.BaseDirectory, "local-inference-result.txt");
        await File.WriteAllTextAsync(path, report, cts.Token);
        TestContext.Current.SendDiagnosticMessage(report);

        Assert.True(realised.IsSuccess, report);
        Assert.False(string.IsNullOrWhiteSpace(realised.Value!.Text), report);
        Assert.True(interpreted.IsSuccess, report);
        Assert.False(string.IsNullOrWhiteSpace(interpreted.Value!.ModelOutput), report);
    }
}
