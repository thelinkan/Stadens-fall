using System.Text.RegularExpressions;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.ContentTool;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// The provisional engine version 0.2.0 has one authoritative definition (<see cref="EngineProfile.DevelopmentVersion"/>, Owner decision, task 2.9), and the
/// engine and its vocabularies are separate: no colour, hairstyle or size value is code (contracts 3.7).
/// </summary>
public sealed class EngineProfileTests
{
    private static IEnumerable<string> ProductionSources()
    {
        var root = TestSupport.RepositoryRoot();
        return new[] { "src", "tools" }
            .SelectMany(directory => Directory.EnumerateFiles(Path.Combine(root, directory), "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    [Fact]
    public void The_development_version_is_defined_once_and_the_tool_and_the_tests_take_it_from_there()
    {
        Assert.Equal(new EngineVersion(0, 2, 0), EngineProfile.DevelopmentVersion);
        Assert.Equal(EngineProfile.DevelopmentVersion, ContentToolCli.ToolEngineVersion);
        Assert.Equal(EngineProfile.DevelopmentVersion, TestSupport.Engine().Version);
        Assert.Equal(EngineProfile.DevelopmentVersion, EngineProfile.CreateDevelopment().Version);

        var literal = new Regex(@"EngineVersion\s*\(\s*0\s*,\s*2\s*,\s*0\s*\)|new\s*\(\s*0\s*,\s*2\s*,\s*0\s*\)", RegexOptions.CultureInvariant);
        var offenders = ProductionSources()
            .Where(f => Path.GetFileName(f) != "EngineProfile.cs" && literal.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(TestSupport.RepositoryRoot(), f)).ToList();
        Assert.True(offenders.Count == 0, "The engine version is hard-coded in: " + string.Join(", ", offenders));
    }

    [Fact]
    public void The_development_profile_registers_no_capability_so_a_package_that_requires_one_is_rejected()
    {
        var profile = EngineProfile.CreateDevelopment();
        Assert.False(profile.Capabilities.Supports("investigation.interview", 1));
        Assert.True(EngineProfile.CreateDevelopment(c => c.Register("investigation.interview", 1)).Capabilities.Supports("investigation.interview", 1));
        Assert.False(EngineProfile.CreateDevelopment(c => c.Register("investigation.interview", 1)).Capabilities.Supports("investigation.interview", 2));

        var package = new TestPackage("test:pkg/needs", PackageType.TownBase).Requires("investigation.interview", 1).Defines("object", "test:object/x");
        var result = TestSupport.Loader(profile).Load(package.Build().Source);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.DepUnsupportedCapability);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public void No_attribute_vocabulary_is_hard_coded_in_production_code()
    {
        // The words and ranges of the fixture vocabulary (and the common Swedish colour words) occur in content files and tests only.
        var words = new Regex("\"(blå|blond|brun|grön|grå|svart|kort|kal|långt|blue|brown|green|grey|black|blonde)\"", RegexOptions.CultureInvariant);
        var offenders = ProductionSources().Where(f => words.IsMatch(File.ReadAllText(f))).Select(f => Path.GetRelativePath(TestSupport.RepositoryRoot(), f)).ToList();
        Assert.True(offenders.Count == 0, "A vocabulary value is hard-coded in: " + string.Join(", ", offenders));
    }
}
