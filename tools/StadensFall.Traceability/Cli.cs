namespace StadensFall.Traceability;

public static class Cli
{
    public const string TasksRelativePath = ".kiro/specs/stadens-fall/tasks.md";
    public const string RoadmapRelativePath = "docs/development-roadmap.md";
    public const string TrackerRelativePath = "docs/milestone-tracker.md";

    public static int Run(string[] args, TextWriter output, TextWriter error, ValidatorOptions? options = null)
    {
        string? repo = null, tasks = null, roadmap = null, tracker = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "--repo" or "--tasks" or "--roadmap" or "--tracker" && i + 1 < args.Length)
            {
                var value = args[++i];
                switch (args[i - 1])
                {
                    case "--repo": repo = value; break;
                    case "--tasks": tasks = value; break;
                    case "--roadmap": roadmap = value; break;
                    default: tracker = value; break;
                }
            }
            else
            {
                error.WriteLine($"Unknown or incomplete argument: {args[i]}");
                error.WriteLine("Usage: StadensFall.Traceability [--repo <root>] [--tasks <file>] [--roadmap <file>] [--tracker <file>]");
                return 2;
            }
        }

        repo ??= RepositoryLocator.FindRoot(Directory.GetCurrentDirectory()) ?? RepositoryLocator.FindRoot(AppContext.BaseDirectory);
        if (repo is null && (tasks is null || roadmap is null))
        {
            error.WriteLine("Cannot find the repository root (StadensFall.slnx). Pass --repo or explicit file paths.");
            return 2;
        }

        tasks ??= Path.Combine(repo!, TasksRelativePath);
        roadmap ??= Path.Combine(repo!, RoadmapRelativePath);
        tracker ??= repo is null ? null : Path.Combine(repo, TrackerRelativePath);

        try
        {
            var findings = TraceabilityValidator.ValidateFiles(tasks, roadmap, tracker, options);
            foreach (var f in findings)
            {
                output.WriteLine(f.ToString());
            }

            output.WriteLine(findings.Count == 0
                ? "Traceability: OK, no findings."
                : $"Traceability: FAILED, {findings.Count} finding(s).");
            return findings.Count == 0 ? 0 : 1;
        }
        catch (IOException ex)
        {
            error.WriteLine($"Cannot read an input file: {ex.Message}");
            return 2;
        }
    }
}

public static class RepositoryLocator
{
    /// <summary>Walks up from <paramref name="start"/> to the folder that contains StadensFall.slnx.</summary>
    public static string? FindRoot(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "StadensFall.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}

