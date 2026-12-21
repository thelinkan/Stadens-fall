using StadensFall.Traceability;
using Xunit;

namespace StadensFall.Traceability.Tests;

internal static class Check
{
    /// <summary>Asserts that a finding with the rule code and a message containing the text exists.</summary>
    public static void Has(IReadOnlyList<Finding> findings, string rule, string messageContains)
    {
        if (!findings.Any(f => f.Rule == rule && f.Message.Contains(messageContains, StringComparison.Ordinal)))
        {
            Assert.Fail($"Expected finding [{rule}] containing '{messageContains}'. Actual findings ({findings.Count}):{Environment.NewLine}{Dump(findings)}");
        }
    }

    /// <summary>Asserts that the rule fires with the text and that no other rule fires.</summary>
    public static void Only(IReadOnlyList<Finding> findings, string rule, string messageContains)
    {
        Has(findings, rule, messageContains);
        var others = findings.Where(f => f.Rule != rule).ToList();
        if (others.Count > 0)
        {
            Assert.Fail($"Expected only rule [{rule}] but also got:{Environment.NewLine}{Dump(others)}");
        }
    }

    public static void None(IReadOnlyList<Finding> findings)
    {
        if (findings.Count > 0)
        {
            Assert.Fail($"Expected no findings but got {findings.Count}:{Environment.NewLine}{Dump(findings)}");
        }
    }

    public static string Dump(IEnumerable<Finding> findings) => string.Join(Environment.NewLine, findings.Select(f => "  " + f));

    /// <summary>Replaces the first occurrence and fails if the text is not present, so a stale fixture cannot hide a test.</summary>
    public static string ReplaceFirst(string text, string old, string replacement)
    {
        var index = text.IndexOf(old, StringComparison.Ordinal);
        Assert.True(index >= 0, $"Test fixture text not found: {old}");
        return string.Concat(text.AsSpan(0, index), replacement, text.AsSpan(index + old.Length));
    }

    /// <summary>Removes the first line that starts (after trimming) with the prefix.</summary>
    public static string RemoveLine(string text, string trimmedPrefix)
    {
        var lines = text.Split('\n').ToList();
        var index = lines.FindIndex(l => l.TrimStart().StartsWith(trimmedPrefix, StringComparison.Ordinal));
        Assert.True(index >= 0, $"Test fixture line not found: {trimmedPrefix}");
        lines.RemoveAt(index);
        return string.Join('\n', lines);
    }
}
