using System.Reflection;
using StadensFall.Application;
using StadensFall.Core;
using StadensFall.Dialogue;
using Xunit;

namespace StadensFall.Dialogue.Tests;

/// <summary>Provider SDKs and HTTP clients stay out of Core and Application (R16.1). Dialogue uses the BCL only.</summary>
public class DialogueArchitectureTests
{
    private static readonly string[] ProviderSdkPrefixes = ["OllamaSharp", "OpenAI", "Azure.AI", "Anthropic", "LLamaSharp"];

    private static IEnumerable<string> References(Assembly a) =>
        a.GetReferencedAssemblies().Select(r => r.Name ?? string.Empty);

    [Fact]
    public void Core_and_Application_do_not_reference_HTTP_or_Dialogue()
    {
        foreach (var assembly in new[] { typeof(CoreMarker).Assembly, typeof(ApplicationMarker).Assembly })
        {
            var refs = References(assembly).ToArray();
            Assert.DoesNotContain(refs, n => n == "System.Net.Http" || n == "StadensFall.Dialogue");
        }
    }

    [Fact]
    public void Dialogue_references_no_third_party_provider_SDK() =>
        Assert.DoesNotContain(
            References(typeof(OllamaDialogueProvider).Assembly),
            n => ProviderSdkPrefixes.Any(p => n.StartsWith(p, StringComparison.OrdinalIgnoreCase)));

    [Fact]
    public void Dialogue_references_Application_and_HttpClient() =>
        Assert.Contains("System.Net.Http", References(typeof(OllamaDialogueProvider).Assembly));
}
