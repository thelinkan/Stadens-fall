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
        var provider = OllamaDialogueProvider.Create(new OllamaOptions(endpoint, model, TimeSpan.FromSeconds(120))).Value!;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(150));
        var watch = Stopwatch.StartNew();
        var result = await provider.GenerateAsync(new GenerateRequest("Say hello in one short sentence.", MaxTokens: 32), cts.Token);
        watch.Stop();

        var report = result.IsSuccess
            ? $"model={model} latency_ms={watch.ElapsedMilliseconds} (indicative, one machine) text={result.Value!.Text}"
            : $"model={model} latency_ms={watch.ElapsedMilliseconds} failure={result.Failure}";
        var path = Path.Combine(AppContext.BaseDirectory, "local-inference-result.txt");
        await File.WriteAllTextAsync(path, report, cts.Token);
        TestContext.Current.SendDiagnosticMessage(report);

        Assert.True(result.IsSuccess, report);
        Assert.False(string.IsNullOrWhiteSpace(result.Value!.Text), report);
    }
}
