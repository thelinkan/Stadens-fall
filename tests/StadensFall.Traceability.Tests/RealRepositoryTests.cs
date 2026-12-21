using StadensFall.Traceability;
using Xunit;

namespace StadensFall.Traceability.Tests;

/// <summary>
/// Runs the validator against the real tasks.md, development-roadmap.md and milestone-tracker.md (task 1.10).
/// This test is the authority; <c>tools/verify.ps1</c> and CI run it as part of the test suite.
/// </summary>
public class RealRepositoryTests
{
    private static string Root()
    {
        var root = RepositoryLocator.FindRoot(AppContext.BaseDirectory);
        Assert.NotNull(root);
        return root;
    }

    [Fact]
    public void Real_plan_roadmap_and_tracker_have_no_findings()
    {
        var root = Root();
        var findings = TraceabilityValidator.ValidateFiles(
            Path.Combine(root, Cli.TasksRelativePath),
            Path.Combine(root, Cli.RoadmapRelativePath),
            Path.Combine(root, Cli.TrackerRelativePath));
        Check.None(findings);
    }

    [Fact]
    public void Default_options_expect_98_work_packages_and_48_properties()
    {
        // A different roadmap work-package count is reported as wp.count by the real-repository test above.
        Assert.Equal(98, ValidatorOptions.Default.ExpectedWorkPackageCount);
        Assert.Equal(48, ValidatorOptions.Default.ExpectedPropertyCount);
    }

    [Fact]
    public void Real_files_are_utf8_and_readable_with_either_line_ending()
    {
        var root = Root();
        var tasks = File.ReadAllText(Path.Combine(root, Cli.TasksRelativePath));
        var roadmap = File.ReadAllText(Path.Combine(root, Cli.RoadmapRelativePath));
        var tracker = File.ReadAllText(Path.Combine(root, Cli.TrackerRelativePath));
        foreach (var variant in new Func<string, string>[] { s => s.Replace("\r\n", "\n"), s => s.Replace("\r\n", "\n").Replace("\n", "\r\n") })
        {
            var findings = TraceabilityValidator.Validate(new PlanInputs(variant(tasks), variant(roadmap), variant(tracker)));
            Check.None(findings);
        }
    }
}
