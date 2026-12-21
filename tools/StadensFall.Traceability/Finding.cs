namespace StadensFall.Traceability;

/// <summary>One violated rule. <see cref="Rule"/> is a stable code, <see cref="Message"/> is the precise diagnostic.</summary>
public sealed record Finding(string Rule, string Message)
{
    public override string ToString() => $"[{Rule}] {Message}";
}

/// <summary>The three documents the validator reads. <see cref="TrackerMarkdown"/> may be null to skip the tracker file checks.</summary>
public sealed record PlanInputs(string TasksMarkdown, string RoadmapMarkdown, string? TrackerMarkdown);

public sealed record ValidatorOptions
{
    /// <summary>Number of work-package IDs the roadmap must define (M00-W01 to M16-W03). Null disables the count check.</summary>
    public int? ExpectedWorkPackageCount { get; init; } = 98;

    /// <summary>Properties 1 to N must each be the subject of a property-test task.</summary>
    public int ExpectedPropertyCount { get; init; } = 48;

    /// <summary>The M09 task that consumes pulled-forward M14 tasks (named in task 8.7).</summary>
    public string RequiredFlowTask { get; init; } = "10.3";

    public static ValidatorOptions Default { get; } = new();
}
