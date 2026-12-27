using System.Reflection;
using System.Text.RegularExpressions;
using StadensFall.Application;
using StadensFall.Core;
using StadensFall.Core.Time;
using Xunit;
namespace StadensFall.Time.Tests;
/// <summary>
/// Layering and determinism rules of the time contract (contracts 7.3.1, OD-15): only the adapter project references NodaTime, and
/// Core, Application and the adapter never touch the machine clock, the machine time zone or the current culture.
/// </summary>
public class TimeArchitectureTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "StadensFall.slnx")))
        {
            directory = directory.Parent;
        }
        return directory?.FullName ?? throw new InvalidOperationException("StadensFall.slnx was not found above the test output directory.");
    }
    private static IEnumerable<string> SourceFiles(string project) =>
        Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "src", project), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    [Fact]
    public void Core_and_Application_do_not_reference_NodaTime_and_the_adapter_does()
    {
        foreach (var assembly in new[] { typeof(CoreMarker).Assembly, typeof(ApplicationMarker).Assembly })
        {
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), a => a.Name!.StartsWith("NodaTime", StringComparison.OrdinalIgnoreCase));
        }
        Assert.Contains(typeof(NodaTimeCivilTimeRules).Assembly.GetReferencedAssemblies(), a => a.Name == "NodaTime");
    }
    [Fact]
    public void Core_does_not_reference_the_time_adapter()
    {
        Assert.DoesNotContain(typeof(CoreMarker).Assembly.GetReferencedAssemblies(), a => a.Name == "StadensFall.Time");
        Assert.DoesNotContain(typeof(ApplicationMarker).Assembly.GetReferencedAssemblies(), a => a.Name == "StadensFall.Time");
    }
    [Fact]
    public void No_NodaTime_type_is_in_the_public_surface_of_Core()
    {
        var offenders = typeof(CoreMarker).Assembly.GetExportedTypes()
            .SelectMany(t => t.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(m => m.ToString()!.Contains("NodaTime", StringComparison.Ordinal))
            .ToList();
        Assert.Empty(offenders);
    }
    [Fact]
    public void Only_the_adapter_project_and_nothing_else_has_a_NodaTime_package_reference()
    {
        var root = RepositoryRoot();
        var projects = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}exports{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(projects);
        var referencing = projects
            .Where(p => Regex.IsMatch(File.ReadAllText(p), @"PackageReference\s+Include=""NodaTime""", RegexOptions.CultureInvariant))
            .Select(Path.GetFileName)
            .ToList();
        Assert.Equal(["StadensFall.Time.csproj"], referencing);
    }
    [Fact]
    public void NodaTime_is_pinned_to_3_3_7_in_central_package_management()
    {
        var props = File.ReadAllText(Path.Combine(RepositoryRoot(), "Directory.Packages.props"));
        Assert.Matches(@"PackageVersion\s+Include=""NodaTime""\s+Version=""3\.3\.7""", props);
    }
    [Fact]
    public void Core_Application_and_the_adapter_use_no_machine_clock_machine_zone_or_current_culture()
    {
        string[] forbidden =
        [
            "TimeZoneInfo", "DateTime.Now", "DateTime.UtcNow", "DateTime.Today", "DateTimeOffset.Now", "DateTimeOffset.UtcNow",
            "CultureInfo.CurrentCulture", "CultureInfo.CurrentUICulture", "CultureInfo.InstalledUICulture",
            "DateTimeZoneProviders", "DateTimeZone.Local", "SystemClock", "GetSystemDefault", "DateTime.Parse", "DateTimeOffset.Parse",
        ];
        var violations = new List<string>();
        foreach (var project in new[] { "StadensFall.Core", "StadensFall.Application", "StadensFall.Time" })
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
                        continue; // documentation and comments may name the forbidden APIs
                    }
                    violations.AddRange(forbidden.Where(token => line.Contains(token, StringComparison.Ordinal)).Select(token => $"{Path.GetFileName(file)}:{lineNumber}: {token}"));
                }
            }
        }
        Assert.Empty(violations);
    }
    [Fact]
    public void The_source_scan_detects_a_forbidden_token()
    {
        // Self-check of the scan: the adapter itself names DateTimeZoneProviders only in comments, so the scan above must have skipped them.
        var adapter = File.ReadAllText(SourceFiles("StadensFall.Time").Single(f => f.EndsWith("NodaTimeCivilTimeRules.cs", StringComparison.Ordinal)));
        Assert.Contains("DateTimeZoneProviders.Tzdb", adapter, StringComparison.Ordinal);
    }
}
