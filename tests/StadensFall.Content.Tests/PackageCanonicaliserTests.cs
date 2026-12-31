using StadensFall.ContentTool;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>The packaging and formatting step: canonical rewrite, recomputed integrity, idempotence, and no silent repair of invalid content (contracts 4.5, 5.2, 5.3).</summary>
public class PackageCanonicaliserTests
{
    private static PackageCanonicaliser Canonicaliser() => new(TestSupport.EmbeddedValidator(), NodaTimeCivilTimeRules.Instance);

    [Fact]
    public void An_untidy_package_is_rewritten_to_a_package_the_loader_accepts_in_the_release_profile_and_a_second_run_changes_nothing()
    {
        var source = TestSupport.CopyDirectory(TestSupport.FixtureDirectory("valid-mystery"));
        var untidy = """{ "definitions": [ {"kind":"mystery","id":"test:mystery/fixture", "start": "2031-03-01T08:00:00+01:00", "deadline":"2031-03-02T08:00:00+01:00"} ] }""";
        source.Add("definitions/mystery.json", TestSupport.Bytes(untidy));
        source.Add("resources/intro.txt", TestSupport.Bytes("Rad ett\r\nRad tvÃ¥\r\n"));

        var first = Canonicaliser().Canonicalise(source);
        Assert.True(first.Succeeded, string.Join("; ", first.Diagnostics.Select(d => d.Message)));
        Assert.Contains("definitions/mystery.json", first.ChangedPaths);
        Assert.Contains("manifest.json", first.ChangedPaths);

        var packed = new InMemoryPackageSource();
        foreach (var (path, bytes) in first.Files)
        {
            packed.Add(path, bytes);
        }

        var loaded = TestSupport.Loader(profile: ValidationProfile.Release).Load(packed);
        Assert.DoesNotContain(loaded.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);

        var second = Canonicaliser().Canonicalise(packed);
        Assert.True(second.Succeeded);
        Assert.Empty(second.ChangedPaths);
    }

    [Fact]
    public void A_definition_file_with_a_fraction_in_an_integer_field_is_reported_and_nothing_is_produced()
    {
        var source = TestSupport.CopyDirectory(TestSupport.FixtureDirectory("valid-mystery"));
        source.Add("definitions/mystery.json", TestSupport.Bytes("""{"definitions":[{"id":"test:mystery/fixture","kind":"mystery","count":1.0}]}"""));

        var result = Canonicaliser().Canonicalise(source);
        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.SchemaNumberForm);
        Assert.Empty(result.Files);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_text_resource_with_malformed_utf8_is_never_repaired_with_replacement_characters_and_the_loader_reports_it(bool withCrlf)
    {
        // M01 post-gate review (2026-12-30): a CRLF text resource was decoded with replacement and re-encoded, which silently turned invalid bytes into U+FFFD and
        // produced a package that the loader accepted. Encoding problems are reported by the loader (SFC-FILE-001), so the bytes must stay as they are.
        var source = TestSupport.CopyDirectory(TestSupport.FixtureDirectory("valid-mystery"));
        byte[] malformed = withCrlf ? [(byte)'a', 0xFF, 0xFE, (byte)'\r', (byte)'\n', (byte)'b'] : [(byte)'a', 0xFF, 0xFE, (byte)'\n', (byte)'b'];
        source.Add("resources/intro.txt", malformed);

        var result = Canonicaliser().Canonicalise(source);

        Assert.Equal(malformed, result.Files["resources/intro.txt"]);
        var packed = new InMemoryPackageSource();
        foreach (var (path, bytes) in result.Files)
        {
            packed.Add(path, bytes);
        }

        var loaded = TestSupport.Loader().Load(packed);
        Assert.Contains(loaded.Diagnostics, d => d.Code == DiagnosticCodes.FileBadEncoding && d.Subject.File == "resources/intro.txt");
        Assert.Null(loaded.Package);
    }

    // ----- Idempotence and meaning preservation (task 2.8, follow-up B). Generated documents belong to task 2.11 (Property 4). -----

    private static PackageCanonicaliser KindCanonicaliser() =>
        new(new CorvusSchemaValidator(TestSupport.CatalogueWithTestKinds()), NodaTimeCivilTimeRules.Instance, TestSupport.CatalogueWithTestKinds());

    private const string UntidyDefinitions = """
        { "definitions": [
          {"kind":"object","id":"test:person/b","weight":70.50,"precise":0.123456789,"count":3,
           "tags":["c","a","b"],"links":[{"id":"z","amount":1.0},{"id":"m","amount":2.5}],
           "steps":["third","first","second"],"unmarked":["c","a","b"]},
          {"kind":"object","id":"test:person/a","weight":0.5,"links":[{"amount":1.5,"id":"q"}]},
          {"kind":"mystery","id":"test:mystery/fixture"}
        ] }
        """;

    private static InMemoryPackageSource UntidyPackage()
    {
        var source = TestSupport.CopyDirectory(TestSupport.FixtureDirectory("valid-mystery"));
        // 70.50 and 1.0 are decimal fields within their scale, written with trailing zeros: valid, but not canonical.
        source.Add("definitions/mystery.json", TestSupport.Bytes(UntidyDefinitions));
        source.Add("resources/intro.txt", TestSupport.Bytes("Rad ett\r\nRad tvÃ¥\r\n"));
        return source;
    }

    private static InMemoryPackageSource Pack(CanonicalisationResult result)
    {
        var packed = new InMemoryPackageSource();
        foreach (var (path, bytes) in result.Files)
        {
            packed.Add(path, bytes);
        }

        return packed;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Canonicalising_twice_gives_byte_identical_files_including_manifest_integrity_and_digest(bool withKinds)
    {
        var canonicaliser = withKinds ? KindCanonicaliser() : Canonicaliser();
        var input = withKinds ? UntidyPackage() : TestSupport.CopyDirectory(TestSupport.FixtureDirectory("valid-mystery"));
        var first = canonicaliser.Canonicalise(input);
        Assert.True(first.Succeeded, string.Join("; ", first.Diagnostics.Select(d => d.Message)));

        var second = canonicaliser.Canonicalise(Pack(first));
        Assert.True(second.Succeeded);
        Assert.Empty(second.ChangedPaths);
        Assert.Equal(first.Files.Keys, second.Files.Keys);
        foreach (var (path, bytes) in first.Files)
        {
            Assert.True(bytes.AsSpan().SequenceEqual(second.Files[path]), $"{path} differs between the first and second canonicalisation.");
        }

        var manifest = TestSupport.Parse(System.Text.Encoding.UTF8.GetString(first.Files["manifest.json"]));
        var rebuilt = TestSupport.Parse(System.Text.Encoding.UTF8.GetString(second.Files["manifest.json"]));
        Assert.Equal(((ContentJsonString)manifest.GetObject("integrity")!.Get("package_digest")!).Value, ((ContentJsonString)rebuilt.GetObject("integrity")!.Get("package_digest")!).Value);
    }

    [Fact]
    public void The_canonical_output_has_the_same_meaning_as_the_input()
    {
        var input = UntidyPackage();
        var canonicaliser = KindCanonicaliser();
        var result = canonicaliser.Canonicalise(input);
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(d => d.Message)));

        var order = new SchemaOrder(TestSupport.CatalogueWithTestKinds());
        var before = TestSupport.Parse(System.Text.Encoding.UTF8.GetString(input.ReadFile("definitions/mystery.json", long.MaxValue)));
        var after = TestSupport.Parse(System.Text.Encoding.UTF8.GetString(result.Files["definitions/mystery.json"]));
        AssertSameMeaning(before, after, order.ForDefinitionFile(SchemaIds.Definitions), []);

        // The manifest keeps every member except the recomputed integrity data.
        var manifestBefore = TestSupport.Parse(System.Text.Encoding.UTF8.GetString(input.ReadFile("manifest.json", long.MaxValue)));
        var manifestAfter = TestSupport.Parse(System.Text.Encoding.UTF8.GetString(result.Files["manifest.json"]));
        Assert.Equal(manifestBefore.Members.Select(m => m.Key).Order(StringComparer.Ordinal), manifestAfter.Members.Select(m => m.Key).Order(StringComparer.Ordinal));
        foreach (var (name, value) in manifestBefore.Members.Where(m => m.Key != "integrity"))
        {
            AssertSameMeaning(value, manifestAfter.Get(name)!, order.ForSchema(SchemaIds.Manifest), [PathSegment.Member(name, value)]);
        }

        // Text resources: only CRLF becomes LF. Other files and bytes are untouched.
        Assert.Equal("Rad ett\nRad tvÃ¥\n", System.Text.Encoding.UTF8.GetString(result.Files["resources/intro.txt"]));
        Assert.Equal(input.ListFiles().Select(e => e.Path).Order(StringComparer.Ordinal), result.Files.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Decimals_stay_exact_and_ordered_arrays_keep_their_order_in_the_canonical_output()
    {
        var result = KindCanonicaliser().Canonicalise(UntidyPackage());
        Assert.True(result.Succeeded);
        var text = System.Text.Encoding.UTF8.GetString(result.Files["definitions/mystery.json"]);
        Assert.Contains("0.123456789", text, StringComparison.Ordinal);
        Assert.Contains("70.5", text, StringComparison.Ordinal);
        Assert.True(text.IndexOf("\"third\"", StringComparison.Ordinal) < text.IndexOf("\"first\"", StringComparison.Ordinal));
        Assert.True(text.IndexOf("\"first\"", StringComparison.Ordinal) < text.IndexOf("\"second\"", StringComparison.Ordinal));
    }

    private static void AssertSameMeaning(ContentJsonValue expected, ContentJsonValue actual, ArrayOrderLocator locator, List<PathSegment> path)
    {
        Assert.Equal(expected.Kind, actual.Kind);
        switch (expected)
        {
            case ContentJsonObject e:
                var a = (ContentJsonObject)actual;
                Assert.Equal(e.Members.Select(m => m.Key).Order(StringComparer.Ordinal), a.Members.Select(m => m.Key).Order(StringComparer.Ordinal));
                foreach (var (name, value) in e.Members)
                {
                    path.Add(PathSegment.Member(name, value));
                    AssertSameMeaning(value, a.Get(name)!, locator, path);
                    path.RemoveAt(path.Count - 1);
                }

                break;
            case ContentJsonArray e:
                var items = ((ContentJsonArray)actual).Items;
                Assert.Equal(e.Items.Count, items.Count);
                var order = locator(path);
                var expectedItems = order.IsSet ? e.Items.OrderBy(i => SetKey(i, order), StringComparer.Ordinal).ToList() : e.Items.ToList();
                var actualItems = order.IsSet ? items.OrderBy(i => SetKey(i, order), StringComparer.Ordinal).ToList() : items.ToList();
                for (var i = 0; i < expectedItems.Count; i++)
                {
                    path.Add(PathSegment.At(i, expectedItems[i]));
                    AssertSameMeaning(expectedItems[i], actualItems[i], locator, path);
                    path.RemoveAt(path.Count - 1);
                }

                break;
            case ContentJsonString e:
                Assert.Equal(e.Value, ((ContentJsonString)actual).Value);
                break;
            case ContentJsonBoolean e:
                Assert.Equal(e.Value, ((ContentJsonBoolean)actual).Value);
                break;
            case ContentJsonNumber e:
                Assert.Equal(e.AsDecimal(), ((ContentJsonNumber)actual).AsDecimal());
                break;
        }
    }

    private static string SetKey(ContentJsonValue item, ArrayOrder order) =>
        order.Key is null ? ((ContentJsonString)item).Value : ((ContentJsonObject)item).GetString(order.Key)!;

    // ----- The check command never changes anything (task 2.8, follow-up A). -----

    private sealed record FileState(byte[] Bytes, DateTime LastWriteUtc);

    private static SortedDictionary<string, FileState> Snapshot(string root)
    {
        var state = new SortedDictionary<string, FileState>(StringComparer.Ordinal);
        foreach (var entry in new DirectoryInfo(root).EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, entry.FullName).Replace('\\', '/');
            state[relative] = new FileState(entry is FileInfo ? File.ReadAllBytes(entry.FullName) : [], entry.LastWriteTimeUtc);
        }

        return state;
    }

    private static string WritePackageToTemp(InMemoryPackageSource source)
    {
        var root = Path.Combine(Path.GetTempPath(), "sf-contenttool-" + Guid.NewGuid().ToString("N"));
        var past = new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc);
        foreach (var entry in source.ListFiles())
        {
            var full = Path.Combine(root, entry.Path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, source.ReadFile(entry.Path, long.MaxValue));
        }

        foreach (var entry in new DirectoryInfo(root).EnumerateFileSystemInfos("*", SearchOption.AllDirectories).ToList())
        {
            entry.LastWriteTimeUtc = past;
        }

        Directory.SetLastWriteTimeUtc(root, past);
        return root;
    }

    private static (int Code, string Out, string Err) RunTool(string command, string root)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = ContentToolCli.Run([command, root], output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void Check_reports_a_non_canonical_package_with_a_non_zero_result_and_changes_nothing_on_disk()
    {
        var root = WritePackageToTemp(TestSupport.CopyDirectory(TestSupport.FixtureDirectory("valid-mystery")).Also(s =>
        {
            s.Add("definitions/mystery.json", TestSupport.Bytes("""{ "definitions": [ {"kind":"mystery", "id":"test:mystery/fixture"} ] }"""));
            s.Add("resources/intro.txt", TestSupport.Bytes("Rad ett\r\n"));
        }));
        try
        {
            var before = Snapshot(root);
            var (code, output, _) = RunTool("check", root);
            var after = Snapshot(root);

            Assert.NotEqual(0, code);
            Assert.Contains("not canonical: definitions/mystery.json", output, StringComparison.Ordinal);
            Assert.Equal(before.Keys, after.Keys);
            foreach (var (path, state) in before)
            {
                Assert.True(state.Bytes.AsSpan().SequenceEqual(after[path].Bytes), $"{path} bytes changed by check.");
                Assert.Equal(state.LastWriteUtc, after[path].LastWriteUtc);
            }

            Assert.Equal(new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc), Directory.GetLastWriteTimeUtc(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Check_of_a_canonical_package_succeeds_and_changes_nothing_on_disk_and_pack_makes_a_non_canonical_package_pass_check()
    {
        // The tool uses the embedded schemas only, so the canonical package is produced with the same schemas.
        var canonicalSource = Pack(Canonicaliser().Canonicalise(TestSupport.CopyDirectory(TestSupport.FixtureDirectory("valid-mystery")).Also(s =>
            s.Add("resources/intro.txt", TestSupport.Bytes("Rad ett\r\nRad tvÃ¥\r\n")))));
        var canonical = WritePackageToTemp(canonicalSource);
        try
        {
            var before = Snapshot(canonical);
            var (code, _, _) = RunTool("check", canonical);
            var after = Snapshot(canonical);
            Assert.Equal(0, code);
            Assert.Equal(before.Keys, after.Keys);
            foreach (var (path, state) in before)
            {
                Assert.True(state.Bytes.AsSpan().SequenceEqual(after[path].Bytes));
                Assert.Equal(state.LastWriteUtc, after[path].LastWriteUtc);
            }

            // pack writes, and afterwards check passes.
            var plain = WritePackageToTemp(TestSupport.CopyDirectory(TestSupport.FixtureDirectory("valid-mystery")).Also(s =>
                s.Add("resources/intro.txt", TestSupport.Bytes("Rad ett\r\nRad tvÃ¥\r\n"))));
            try
            {
                Assert.NotEqual(0, RunTool("check", plain).Code);
                Assert.Equal(0, RunTool("pack", plain).Code);
                Assert.Equal(0, RunTool("check", plain).Code);
            }
            finally
            {
                Directory.Delete(plain, recursive: true);
            }
        }
        finally
        {
            Directory.Delete(canonical, recursive: true);
        }
    }
}

internal static class InMemoryPackageSourceExtensions
{
    public static InMemoryPackageSource Also(this InMemoryPackageSource source, Action<InMemoryPackageSource> change)
    {
        change(source);
        return source;
    }
}