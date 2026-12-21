using System.Text;

namespace StadensFall.Traceability;

/// <summary>Small line-based Markdown helpers. Accept CRLF, LF and a leading byte order mark.</summary>
internal static class MarkdownText
{
    public static string[] Lines(string text)
    {
        var normalised = text.TrimStart('\uFEFF').Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        return normalised.Split('\n');
    }

    /// <summary>
    /// Finds the first level-2 heading accepted by <paramref name="heading"/> and returns the lines after it
    /// up to (excluding) the next level-2 heading.
    /// </summary>
    public static (int Start, int End)? Section(string[] lines, Func<string, bool> heading)
    {
        for (var i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith("## ", StringComparison.Ordinal) || !heading(lines[i].TrimEnd()))
            {
                continue;
            }

            var end = i + 1;
            while (end < lines.Length && !lines[end].StartsWith("## ", StringComparison.Ordinal))
            {
                end++;
            }

            return (i + 1, end);
        }

        return null;
    }

    /// <summary>Returns the text of the first ```json fenced block in the range, or null.</summary>
    public static string? JsonBlock(string[] lines, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (!lines[i].TrimEnd().Equals("```json", StringComparison.Ordinal))
            {
                continue;
            }

            var sb = new StringBuilder();
            for (var j = i + 1; j < end; j++)
            {
                if (lines[j].TrimEnd().Equals("```", StringComparison.Ordinal))
                {
                    return sb.ToString();
                }

                sb.Append(lines[j]).Append('\n');
            }

            return null;
        }

        return null;
    }

    /// <summary>Splits pipe-table rows in the range into trimmed cells. Separator rows are skipped.</summary>
    public static List<string[]> TableRows(string[] lines, int start, int end)
    {
        var rows = new List<string[]>();
        for (var i = start; i < end; i++)
        {
            var line = lines[i].Trim();
            if (!line.StartsWith('|'))
            {
                continue;
            }

            var cells = line.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
            if (cells.All(c => c.Length > 0 && c.All(ch => ch is '-' or ':')))
            {
                continue;
            }

            rows.Add(cells);
        }

        return rows;
    }
}
