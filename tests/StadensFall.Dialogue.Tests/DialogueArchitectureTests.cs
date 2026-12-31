using System.Reflection;
using StadensFall.Application;
using StadensFall.Application.Dialogue;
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

    [Fact]
    public void The_provider_interface_has_exactly_interpret_realise_and_info_and_no_other_member()
    {
        var members = typeof(IDialogueProvider).GetMembers().Select(m => m.Name).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(["Info", "InterpretAsync", "RealiseAsync", "get_Info"], members);
    }

    [Fact]
    public void Provider_requests_and_responses_carry_values_only()
    {
        // R36.4: no mutable game-state reference and no executable member. Every public property is text or an optional number.
        var allowed = new[] { typeof(string), typeof(int?) };
        foreach (var type in new[] { typeof(InterpretRequest), typeof(InterpretedQuestion), typeof(RealiseRequest), typeof(RealisedText) })
        {
            Assert.True(type.IsSealed);
            Assert.Equal(typeof(ApplicationMarker).Assembly, type.Assembly);
            var properties = type.GetProperties().Where(p => p.Name != "EqualityContract");
            Assert.All(properties, p => Assert.Contains(p.PropertyType, allowed));
            Assert.All(properties, p => Assert.Contains(p.SetMethod!.ReturnParameter.GetRequiredCustomModifiers(), m => m.Name == "IsExternalInit"));
        }
    }

    [Fact]
    public void Question_interpretation_in_Core_and_Application_uses_no_network_type_and_reaches_a_model_only_through_the_provider_interface()
    {
        // Task 3.5: the interpretation step is model independent. Its types mention no System.Net type and no type of the Dialogue adapter project.
        var types = typeof(CoreMarker).Assembly.GetTypes().Concat(typeof(ApplicationMarker).Assembly.GetTypes())
            .Where(t => t.Namespace is "StadensFall.Core.Dialogue" or "StadensFall.Application.Dialogue")
            .ToList();
        Assert.Contains(typeof(QuestionInterpreter), types);
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        foreach (var type in types)
        {
            var used = type.GetMembers(all).SelectMany(m => m switch
            {
                PropertyInfo p => new[] { p.PropertyType },
                FieldInfo f => new[] { f.FieldType },
                MethodBase b => b.GetParameters().Select(x => x.ParameterType).Append(b is MethodInfo mi ? mi.ReturnType : typeof(void)).ToArray(),
                _ => Array.Empty<Type>(),
            });
            Assert.DoesNotContain(used, t => (t.Namespace ?? string.Empty).StartsWith("System.Net", StringComparison.Ordinal) || t.Assembly == typeof(OllamaDialogueProvider).Assembly);
        }

        var constructor = Assert.Single(typeof(QuestionInterpreter).GetConstructors());
        Assert.Equal(typeof(IDialogueProvider), constructor.GetParameters()[0].ParameterType);
    }

    [Fact]
    public void ProviderInfo_carries_text_values_only()
    {
        var allowed = new[] { typeof(Uri), typeof(string), typeof(IReadOnlyDictionary<string, string>) };
        Assert.All(typeof(ProviderInfo).GetProperties().Where(p => p.Name != "EqualityContract"), p => Assert.Contains(p.PropertyType, allowed));
    }
}
