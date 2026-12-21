using StadensFall.Traceability;
using Xunit;

namespace StadensFall.Traceability.Tests;

public class CliTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sf-traceability-" + Guid.NewGuid().ToString("N"));

    public CliTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string[] Write(PlanInputs inputs) =>
    [
        "--tasks", Save("tasks.md", inputs.TasksMarkdown),
        "--roadmap", Save("roadmap.md", inputs.RoadmapMarkdown),
        "--tracker", Save("tracker.md", inputs.TrackerMarkdown!),
    ];

    private string Save(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void Findings_give_exit_code_1_and_are_printed()
    {
        var inputs = new PlanFixture().Build();
        inputs = inputs with { TasksMarkdown = Check.ReplaceFirst(inputs.TasksMarkdown, "2.1 to 2.33", "2.1 to 2.32") };
        var output = new StringWriter();
        var code = Cli.Run(Write(inputs), output, new StringWriter(), PlanFixture.Options);
        Assert.Equal(1, code);
        Assert.Contains("[tracker.task-range]", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("FAILED, 1 finding(s)", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_argument_gives_exit_code_2()
    {
        var error = new StringWriter();
        Assert.Equal(2, Cli.Run(["--bogus"], new StringWriter(), error));
        Assert.Contains("Unknown or incomplete argument", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_input_file_gives_exit_code_2()
    {
        var error = new StringWriter();
        var args = new[] { "--tasks", Path.Combine(_dir, "nope.md"), "--roadmap", Path.Combine(_dir, "nope2.md") };
        Assert.Equal(2, Cli.Run(args, new StringWriter(), error));
    }

    [Fact]
    public void Real_repository_gives_exit_code_0()
    {
        var output = new StringWriter();
        var code = Cli.Run(["--repo", RepositoryLocator.FindRoot(AppContext.BaseDirectory)!], output, new StringWriter());
        Assert.True(code == 0, output.ToString());
    }
}
