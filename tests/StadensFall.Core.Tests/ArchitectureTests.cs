using System.Reflection;
using StadensFall.Application;
using StadensFall.Core;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Layering rules (R16.1): Core and Application must not reference the engine, SQLite or provider SDKs,
/// and Core must not reference Application.
/// </summary>
public class ArchitectureTests
{
    // Single source of truth for forbidden assembly-name prefixes (R16.1).
    private static readonly string[] ForbiddenPrefixes =
    [
        "Godot",
        "GodotSharp",
        "Microsoft.Data.Sqlite",
        "SQLitePCL",
        "System.Data.SQLite",
        "OllamaSharp",
        "OpenAI",
        "Azure.AI",
        "Anthropic",
        "LLamaSharp",
        // Task 2.4 (OD-15): only the infrastructure project StadensFall.Time references NodaTime.
        "NodaTime",
        // Task 2.8 (OD-05 Q7): the JSON Schema library is used only inside StadensFall.Content, behind ISchemaValidator.
        "Corvus",
    ];

    private static IEnumerable<string> Violations(Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(n => ForbiddenPrefixes.Any(p => n.StartsWith(p, StringComparison.OrdinalIgnoreCase)));

    [Fact]
    public void Core_has_no_forbidden_references() =>
        Assert.Empty(Violations(typeof(CoreMarker).Assembly));

    [Fact]
    public void Application_has_no_forbidden_references() =>
        Assert.Empty(Violations(typeof(ApplicationMarker).Assembly));

    [Fact]
    public void Core_does_not_reference_Application() =>
        Assert.DoesNotContain(
            typeof(CoreMarker).Assembly.GetReferencedAssemblies(),
            a => a.Name == typeof(ApplicationMarker).Assembly.GetName().Name);

    [Fact]
    public void Detector_flags_a_forbidden_name()
    {
        // Self-check: this test assembly's own references must not be silently ignored by the filter.
        Assert.Contains(ForbiddenPrefixes, p => "Godot.Bridge".StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }
}