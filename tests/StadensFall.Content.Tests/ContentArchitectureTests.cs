using System.Reflection;
using System.Text.RegularExpressions;
using StadensFall.Application;
using StadensFall.Content.Schema;
using StadensFall.Core;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// Layering and safety rules of the content layer: the schema library stays behind <see cref="ISchemaValidator"/> and inside this project,
/// Core and Application never reference it, content has no way to run code, and no case-specific executable code exists (R16.1, R21.1, R21.2, R21.7).
/// </summary>
public class ContentArchitectureTests
{
    private static readonly Assembly ContentAssembly = typeof(ISchemaValidator).Assembly;

    private static IEnumerable<string> SourceFiles(string project) =>
        Directory.EnumerateFiles(Path.Combine(TestSupport.RepositoryRoot(), "src", project), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    [Fact]
    public void Core_and_Application_do_not_reference_the_schema_library_or_the_content_project()
    {
        foreach (var assembly in new[] { typeof(CoreMarker).Assembly, typeof(ApplicationMarker).Assembly })
        {
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), a => a.Name!.StartsWith("Corvus", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), a => a.Name == "StadensFall.Content");
        }
    }

    [Fact]
    public void The_content_project_has_no_engine_database_provider_or_time_zone_library_reference()
    {
        string[] forbidden = ["Godot", "Microsoft.Data.Sqlite", "SQLitePCL", "OllamaSharp", "OpenAI", "Anthropic", "LLamaSharp", "NodaTime", "StadensFall.Application", "StadensFall.Time", "StadensFall.Dialogue", "StadensFall.Persistence"];
        Assert.DoesNotContain(
            ContentAssembly.GetReferencedAssemblies(),
            a => forbidden.Any(p => a.Name!.StartsWith(p, StringComparison.OrdinalIgnoreCase)));
        Assert.Contains(ContentAssembly.GetReferencedAssemblies(), a => a.Name == "StadensFall.Core");
    }

    [Fact]
    public void The_content_project_references_no_scripting_compiler_or_process_assembly()
    {
        string[] forbidden = ["Microsoft.CodeAnalysis", "System.Diagnostics.Process", "System.Reflection.Emit", "System.Net.Http", "System.Net.Sockets", "System.Linq.Expressions", "IronPython", "NLua", "Jint", "ClearScript"];
        Assert.DoesNotContain(
            ContentAssembly.GetReferencedAssemblies(),
            a => forbidden.Any(p => a.Name!.StartsWith(p, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Only_the_content_project_has_a_schema_library_package_reference_and_it_is_pinned_exactly()
    {
        var root = TestSupport.RepositoryRoot();
        var projects = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}exports{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
        var referencing = projects
            .Where(p => Regex.IsMatch(File.ReadAllText(p), @"PackageReference\s+Include=""Corvus", RegexOptions.CultureInvariant))
            .Select(Path.GetFileName)
            .ToList();
        Assert.Equal(["StadensFall.Content.csproj"], referencing);

        var props = File.ReadAllText(Path.Combine(root, "Directory.Packages.props"));
        // Exact pin: the bracket notation [5.8.18] means "exactly 5.8.18" (no minimum range). An upgrade is a deliberate, manual, verified change.
        Assert.Matches(@"PackageVersion\s+Include=""Corvus\.Text\.Json\.Validator""\s+Version=""\[5\.8\.18\]""", props);
        Assert.DoesNotMatch(@"Include=""JsonSchema\.Net""|Include=""JsonPointer\.Net""|Include=""Json\.More\.Net""", props);
    }

    [Fact]
    public void NodaTime_is_pinned_centrally_including_transitive_use_and_every_lock_file_resolves_3_3_7()
    {
        var root = TestSupport.RepositoryRoot();
        var props = File.ReadAllText(Path.Combine(root, "Directory.Packages.props"));
        Assert.Matches(@"<CentralPackageTransitivePinningEnabled>\s*true\s*</CentralPackageTransitivePinningEnabled>", props);
        Assert.Matches(@"PackageVersion\s+Include=""NodaTime""\s+Version=""3\.3\.7""", props);

        var resolved = new List<string>();
        foreach (var lockFile in Directory.EnumerateFiles(root, "packages.lock.json", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                              && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                              && !f.Contains($"{Path.DirectorySeparatorChar}exports{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(lockFile));
            foreach (var framework in document.RootElement.GetProperty("dependencies"u8).EnumerateObject())
            {
                if (framework.Value.TryGetProperty("NodaTime"u8, out var noda))
                {
                    resolved.Add($"{Path.GetRelativePath(root, lockFile)}: {noda.GetProperty("resolved"u8).GetString()}");
                }
            }
        }

        // The Content projects reach NodaTime only through Corvus.Text.Json, the Time projects directly. All must agree.
        Assert.True(resolved.Count >= 4, "Expected NodaTime in the lock files of the Time, Content and their test projects.");
        Assert.All(resolved, entry => Assert.EndsWith(": 3.3.7", entry, StringComparison.Ordinal));
    }
    [Fact]
    public void No_library_type_appears_in_the_public_api_of_the_content_project()
    {
        var offenders = ContentAssembly.GetExportedTypes()
            .SelectMany(t => t.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(m => m.ToString()!.Contains("Corvus.Text", StringComparison.Ordinal) || m.ToString()!.Contains("NodaTime", StringComparison.Ordinal))
            .Select(m => $"{m.DeclaringType}.{m}")
            .ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public void Only_the_validator_class_uses_the_schema_library_namespaces()
    {
        var users = SourceFiles("StadensFall.Content")
            .Where(f => File.ReadAllLines(f).Any(l => l.TrimStart().StartsWith("using Corvus", StringComparison.Ordinal)))
            .Select(Path.GetFileName)
            .ToList();
        Assert.Equal(["CorvusSchemaValidator.cs"], users);
    }

    [Fact]
    public void Content_source_has_no_process_execution_dynamic_loading_network_or_scripting()
    {
        string[] forbidden =
        [
            "Process.Start", "ProcessStartInfo", "Assembly.Load", "Assembly.LoadFrom", "Activator.CreateInstance", "Type.GetType(", "DynamicInvoke",
            "CSharpScript", "Reflection.Emit", "HttpClient", "WebClient", "Socket", "Environment.GetEnvironmentVariable", "Expression.Compile", "NativeLibrary",
        ];
        var violations = new List<string>();
        foreach (var file in SourceFiles("StadensFall.Content"))
        {
            var lineNumber = 0;
            foreach (var line in File.ReadLines(file))
            {
                lineNumber++;
                var trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith('*') || trimmed.StartsWith("/*", StringComparison.Ordinal))
                {
                    continue;
                }

                violations.AddRange(forbidden.Where(t => line.Contains(t, StringComparison.Ordinal)).Select(t => $"{Path.GetFileName(file)}:{lineNumber}: {t}"));
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void File_system_access_exists_only_in_the_directory_package_source()
    {
        // The loader, discovery and path rules work on IPackageSource only (R21.1, R21.2: no file access outside the data scope).
        var pattern = new Regex(@"(?<![\w.])(File|Directory|FileInfo|DirectoryInfo|FileStream|StreamReader|StreamWriter)\.|new\s+(FileInfo|DirectoryInfo|FileStream|StreamReader|StreamWriter)\b", RegexOptions.CultureInvariant);
        var users = SourceFiles("StadensFall.Content")
            .Where(f => File.ReadLines(f).Any(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal) && !l.TrimStart().StartsWith('*') && pattern.IsMatch(l)))
            .Select(Path.GetFileName)
            .ToList();
        Assert.Equal(["PackageSources.cs"], users);
    }

    [Fact]
    public void No_case_specific_identifier_or_story_is_hardcoded_in_engine_code()
    {
        // Identifiers of official content (stadensfall:...) belong in content packages, never in executable code (R17.1, R21.1).
        // The schema URN prefix urn:stadensfall:content is the only permitted use of the word followed by a colon.
        var violations = new List<string>();
        foreach (var project in new[] { "StadensFall.Content", "StadensFall.Core" })
        {
            foreach (var file in SourceFiles(project))
            {
                var lineNumber = 0;
                foreach (var line in File.ReadLines(file))
                {
                    lineNumber++;
                    if (Regex.IsMatch(line.Replace("urn:stadensfall:", string.Empty, StringComparison.Ordinal), @"""[^""]*stadensfall[:.][a-z]", RegexOptions.CultureInvariant)
                        && !line.TrimStart().StartsWith("//", StringComparison.Ordinal) && !line.TrimStart().StartsWith('*'))
                    {
                        violations.Add($"{project}/{Path.GetFileName(file)}:{lineNumber}");
                    }
                }
            }
        }

        Assert.Empty(violations);
    }
}
