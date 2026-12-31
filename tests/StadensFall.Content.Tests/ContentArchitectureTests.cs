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

    /// <summary>
    /// Test support must never ship in the game: no project under <c>src</c> or any other non-test project may reference a test-support project or assembly, and no production
    /// assembly may reference one. The forbidden list is <c>StadensFall.TestSupport</c> (scripted jobs, virtual time sources, recording sinks, Owner decision 2.21 follow-up),
    /// <c>StadensFall.SyntheticCase</c> (the synthetic investigation harness and its two synthetic definitions, Owner decision 2026-12-30, task 2.34) and
    /// <c>StadensFall.DialogueEvaluation</c> (the separate real-model evaluation harness, task 3.4). Add a future test-support
    /// project here and not in a second test.
    /// </summary>
    [Fact]
    public void No_production_project_references_the_test_support_project()
    {
        string[] forbidden = ["StadensFall.TestSupport", "StadensFall.SyntheticCase", "StadensFall.DialogueEvaluation"];
        var root = TestSupport.RepositoryRoot();
        var testsFolder = $"{Path.DirectorySeparatorChar}tests{Path.DirectorySeparatorChar}";
        var productionProjects = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}exports{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains(testsFolder, StringComparison.Ordinal))
            .ToList();
        var offenders = productionProjects
            .Where(f => forbidden.Any(name => File.ReadAllText(f).Contains(name, StringComparison.Ordinal)))
            .Select(Path.GetFileName)
            .ToList();
        Assert.Empty(offenders);
        Assert.True(Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories).Any(), "The src projects were not found.");

        // The forbidden projects exist where expected, so the list cannot silently go stale after a rename.
        foreach (var name in forbidden)
        {
            Assert.True(File.Exists(Path.Combine(root, "tests", name, name + ".csproj")), $"The test-support project {name} was not found, so the list of forbidden names is out of date.");
        }

        foreach (var assembly in new[] { typeof(CoreMarker).Assembly, typeof(ApplicationMarker).Assembly, ContentAssembly })
        {
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), a => forbidden.Contains(a.Name));
        }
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

    /// <summary>
    /// Task 2.15 (Property 29): the projects that read or hold content (Content, Core, Application, Time) have no code path that resolves a type or a method
    /// by name, loads an assembly or a native library, emits or compiles code, starts a process, or writes, moves or deletes files. The first test of this
    /// class covers the obvious tokens in Content only. These tokens add the by-name and write paths, and the other three projects.
    /// </summary>
    [Fact]
    public void Content_Core_Application_and_Time_have_no_by_name_resolution_code_generation_native_loading_process_or_file_write_path()
    {
        string[] forbidden =
        [
            "Process.Start", "ProcessStartInfo", "Process.GetCurrentProcess", "Assembly.Load", "Assembly.UnsafeLoad", "AssemblyLoadContext", "Activator.CreateInstance", "CreateInstanceFrom",
            "Type.GetType(", "GetTypeFromProgID", "Assembly.GetType(", ".GetMethod(", ".GetMethods(", ".GetProperty(", ".GetField(", ".InvokeMember(", "MethodInfo", "DynamicInvoke",
            "Delegate.CreateDelegate", "DynamicMethod", "ILGenerator", "AssemblyBuilder", "TypeBuilder", "Reflection.Emit", "CSharpScript", "CSharpCompilation", "ScriptOptions",
            "Expression.Compile", ".Compile()", "DllImport", "LibraryImport", "NativeLibrary", "Marshal.GetDelegateForFunctionPointer", "Marshal.Prelink",
            "File.WriteAll", "File.Create", "File.Delete", "File.Move", "File.Copy", "File.Replace", "File.Append", "File.Open(", "File.SetAttributes", "Directory.CreateDirectory",
            "Directory.Delete", "Directory.Move", "FileMode.Create", "FileMode.Append", "FileAccess.Write", "Environment.Exit", "Environment.SetEnvironmentVariable", "HttpClient", "WebClient", "TcpClient",
        ];
        var violations = new List<string>();
        foreach (var project in new[] { "StadensFall.Content", "StadensFall.Core", "StadensFall.Application", "StadensFall.Time" })
        {
            foreach (var file in SourceFiles(project))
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

                    violations.AddRange(forbidden.Where(t => line.Contains(t, StringComparison.Ordinal)).Select(t => $"{project}/{Path.GetFileName(file)}:{lineNumber}: {t}"));
                }
            }
        }

        Assert.Empty(violations);
    }

    /// <summary>
    /// Owner decision 1 of task 2.15 (Property 29, contracts 6): the validation result separates inert candidate data from usable content. The only public members that
    /// expose loaded packages are <c>Candidates</c> and <c>UsablePackages</c>, so no unnamed third path to loaded content exists, and nothing in the content
    /// project outside the validator reads <c>Candidates</c>.
    /// </summary>
    [Fact]
    public void Validation_result_exposes_candidates_and_usable_packages_and_only_the_validator_builds_them()
    {
        var members = typeof(Validation.ContentValidationResult).GetProperties().Where(p => typeof(IEnumerable<Loading.LoadedPackage>).IsAssignableFrom(p.PropertyType)).Select(p => p.Name).Order(StringComparer.Ordinal);
        Assert.Equal(["Candidates", "UsablePackages"], members);

        var readers = SourceFiles("StadensFall.Content")
            .Where(f => !f.EndsWith("ContentValidator.cs", StringComparison.Ordinal) && Regex.IsMatch(File.ReadAllText(f), @"\.Candidates\b"))
            .Select(Path.GetFileName)
            .ToList();
        Assert.Empty(readers);
    }

    [Fact]
    public void Core_Application_and_Time_reference_no_scripting_compiler_process_network_or_dynamic_code_assembly_and_no_project_allows_unsafe_code()
    {
        string[] forbidden = ["Microsoft.CodeAnalysis", "System.Diagnostics.Process", "System.Reflection.Emit", "System.Net.Http", "System.Net.Sockets", "System.Linq.Expressions", "IronPython", "NLua", "Jint", "ClearScript"];
        foreach (var assembly in new[] { typeof(CoreMarker).Assembly, typeof(ApplicationMarker).Assembly, typeof(StadensFall.Time.NodaTimeCivilTimeRules).Assembly })
        {
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), a => forbidden.Any(p => a.Name!.StartsWith(p, StringComparison.OrdinalIgnoreCase)));
        }

        var root = TestSupport.RepositoryRoot();
        foreach (var project in new[] { "StadensFall.Content", "StadensFall.Core", "StadensFall.Application", "StadensFall.Time" })
        {
            var text = File.ReadAllText(Path.Combine(root, "src", project, project + ".csproj")) + File.ReadAllText(Path.Combine(root, "Directory.Build.props"));
            Assert.DoesNotMatch(@"<AllowUnsafeBlocks>\s*true\s*</AllowUnsafeBlocks>", text);
        }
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
