using CsCheck;
using StadensFall.Content.Packaging;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>Resource path rules of content contracts section 1, rule 7 (R21.7).</summary>
public class PackagePathTests
{
    [Theory]
    [InlineData("definitions/mystery.json")]
    [InlineData("resources/intro.txt")]
    [InlineData("a/b/c-d_e.txt")]
    [InlineData("resources/åäö.txt")]
    public void Valid_package_relative_paths_are_accepted(string path) => Assert.Null(PackagePath.Validate(path));

    [Theory]
    [InlineData("", "empty")]
    [InlineData("/etc/passwd", "relative")]
    [InlineData("a\\b.txt", "separator")]
    [InlineData("C:/x.txt", "Windows file names")]
    [InlineData("C:\\x.txt", "separator")]
    [InlineData("//server/share/x.txt", "relative")]
    [InlineData("a/./b.txt", "'.' or '..'")]
    [InlineData("a/../b.txt", "'.' or '..'")]
    [InlineData("../b.txt", "'.' or '..'")]
    [InlineData("a//b.txt", "empty segment")]
    [InlineData("a/b/", "empty segment")]
    [InlineData("a/b.txt.", "end in")]
    [InlineData("a/b.txt ", "end in")]
    [InlineData("a/b\u0007.txt", "control")]
    [InlineData("a/b\u007f.txt", "control")]
    [InlineData("a/CON", "reserved")]
    [InlineData("a/con.txt", "reserved")]
    [InlineData("a/Nul.json", "reserved")]
    [InlineData("com1.txt", "reserved")]
    [InlineData("LPT9", "reserved")]
    [InlineData("a/b:stream.txt", "Windows file names")]
    [InlineData("a/b?.txt", "Windows file names")]
    [InlineData("a/A\u030A.txt", "NFC")]
    public void Unsafe_paths_are_rejected_with_a_reason(string path, string reasonFragment)
    {
        var reason = PackagePath.Validate(path);
        Assert.NotNull(reason);
        Assert.Contains(reasonFragment, reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Length_limits_are_240_for_the_path_and_64_for_a_segment()
    {
        Assert.Null(PackagePath.Validate(new string('a', 64)));
        Assert.NotNull(PackagePath.Validate(new string('a', 65)));
        var path240 = string.Join('/', Enumerable.Repeat(new string('a', 59), 4)); // 59*4 + 3 = 239
        Assert.Null(PackagePath.Validate(path240));
        Assert.NotNull(PackagePath.Validate(path240 + "ab"));
    }

    [Fact]
    public void A_trailing_slash_is_accepted_only_for_directory_entry_points()
    {
        Assert.NotNull(PackagePath.Validate("definitions/"));
        Assert.Null(PackagePath.Validate("definitions/", allowTrailingSlash: true));
        Assert.NotNull(PackagePath.Validate("/", allowTrailingSlash: true));
    }

    [Fact]
    public void Extensions_are_limited_to_json_and_txt_at_M01()
    {
        Assert.True(PackagePath.HasAllowedExtension("a/b.json"));
        Assert.True(PackagePath.HasAllowedExtension("a/b.TXT"));
        Assert.False(PackagePath.HasAllowedExtension("a/b.png"));
        Assert.False(PackagePath.HasAllowedExtension("a/noextension"));
    }

    [Fact]
    public void Case_folding_makes_paths_that_differ_only_by_case_equal()
    {
        Assert.Equal(PackagePath.CaseFold("Resources/Intro.txt"), PackagePath.CaseFold("resources/intro.txt"));
    }

    [Fact]
    public void An_accepted_path_never_escapes_the_package_root_whatever_text_is_given()
    {
        Gen.Char["ab. /\\:CON1"].Array[0, 14].Select(chars => new string(chars)).Sample(text =>
        {
            if (PackagePath.Validate(text) is not null)
            {
                return;
            }

            var combined = Path.GetFullPath(Path.Combine("/package-root", text));
            Assert.StartsWith(Path.GetFullPath("/package-root") + Path.DirectorySeparatorChar, combined, StringComparison.Ordinal);
            Assert.DoesNotContain("..", text.Split('/'));
            Assert.DoesNotContain('\\', text);
            Assert.False(text.StartsWith('/'));
        }, iter: 2000);
    }
}
