using System.Text;
using StadensFall.Content.Json;

namespace StadensFall.Content.Packaging;

/// <summary>
/// Validation of package-relative resource paths (content contracts section 1, rule 7, requirement R21.7). A path is a location inside a package and
/// never a domain key (section 3.6). The same rules apply on every platform, so a package behaves identically on Windows and Linux.
/// </summary>
public static class PackagePath
{
    /// <summary>Extensions allowed at M01 (contracts rule 7): definitions are <c>.json</c>, plain Swedish text is <c>.txt</c>.</summary>
    public static IReadOnlyList<string> AllowedExtensions { get; } = [".json", ".txt"];

    // Characters that are invalid in Windows file names. Rejecting them everywhere keeps the two platforms identical
    // (clarification of rule 7 recorded in docs/milestone-tracker.md, task 2.8). ':' also covers drive letters and alternate data streams.
    private const string WindowsInvalid = "<>:\"|?*";

    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>
    /// Returns null when the path is valid, otherwise a short English reason. <paramref name="allowTrailingSlash"/> accepts one trailing
    /// <c>/</c> for a directory entry point such as <c>definitions/</c>.
    /// </summary>
    public static string? Validate(string? path, ContentJsonLimits? limits = null, bool allowTrailingSlash = false)
    {
        limits ??= ContentJsonLimits.Default;
        if (string.IsNullOrEmpty(path))
        {
            return "the path is empty";
        }

        if (path.Length > limits.MaxPathLength)
        {
            return $"the path is longer than {limits.MaxPathLength} characters";
        }

        if (path[0] == '/')
        {
            return "the path must be package-relative (no leading '/')";
        }

        if (path.Contains('\\', StringComparison.Ordinal))
        {
            return "the path must use '/' as separator (no '\\')";
        }

        if (!ContentJsonReader.IsValidUnicode(path))
        {
            return "the path is not valid Unicode text";
        }

        if (!path.IsNormalized(NormalizationForm.FormC))
        {
            return "the path is not NFC-normalised";
        }

        var text = allowTrailingSlash && path.EndsWith('/') ? path[..^1] : path;
        if (text.Length == 0)
        {
            return "the path has an empty segment";
        }

        foreach (var segment in text.Split('/'))
        {
            var problem = ValidateSegment(segment, limits);
            if (problem is not null)
            {
                return problem;
            }
        }

        return null;
    }

    /// <summary>The extension (with the dot, lower case) of the last segment, or an empty string.</summary>
    public static string ExtensionOf(string path)
    {
        var name = path[(path.LastIndexOf('/') + 1)..];
        var dot = name.LastIndexOf('.');
        return dot <= 0 ? string.Empty : name[dot..].ToLowerInvariant();
    }

    /// <summary>True when the extension is allowed at M01 (<see cref="AllowedExtensions"/>).</summary>
    public static bool HasAllowedExtension(string path) => AllowedExtensions.Contains(ExtensionOf(path));

    /// <summary>The directory prefixes of a file path, outermost first (<c>a/b/c.json</c> gives <c>a</c> and <c>a/b</c>).</summary>
    public static IEnumerable<string> DirectoriesOf(string path)
    {
        for (var slash = path.IndexOf('/', StringComparison.Ordinal); slash >= 0; slash = path.IndexOf('/', slash + 1))
        {
            yield return path[..slash];
        }
    }

    /// <summary>The case-folded form that is used to detect two paths that differ only by case (contracts rule 7).</summary>
    public static string CaseFold(string path) => path.ToUpperInvariant();

    private static string? ValidateSegment(string segment, ContentJsonLimits limits)
    {
        if (segment.Length == 0)
        {
            return "the path has an empty segment";
        }

        if (segment is "." or "..")
        {
            return "the path has a '.' or '..' segment";
        }

        if (segment.Length > limits.MaxPathSegmentLength)
        {
            return $"a path segment is longer than {limits.MaxPathSegmentLength} characters";
        }

        if (segment[^1] is '.' or ' ')
        {
            return "a path segment must not end in '.' or a space";
        }

        foreach (var c in segment)
        {
            if (char.IsControl(c))
            {
                return "the path contains a control character";
            }

            if (WindowsInvalid.Contains(c, StringComparison.Ordinal))
            {
                return $"the path contains '{c}', which is not valid in Windows file names";
            }
        }

        var stem = segment.Contains('.', StringComparison.Ordinal) ? segment[..segment.IndexOf('.', StringComparison.Ordinal)] : segment;
        return ReservedDeviceNames.Contains(stem) ? $"'{stem}' is a reserved Windows device name" : null;
    }
}
