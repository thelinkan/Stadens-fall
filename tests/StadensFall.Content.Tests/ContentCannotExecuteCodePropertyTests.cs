using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CsCheck;
using StadensFall.Content.Behaviour;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Validation;
using Xunit;
using static StadensFall.Content.Tests.FixtureSet;
using static StadensFall.Content.Tests.FixtureValidation;

namespace StadensFall.Content.Tests;

/// <summary>
/// Feature: stadens-fall, Property 29: Content cannot execute code (task 2.15; requirements R21.1, R21.2, R21.7; content contracts 1 rules 1, 4 and 7, 2, 3.2, 5.1, 6 and 9.2).
/// <para>
/// Property 29 (design.md): for any content input containing arbitrary code, process execution, file writes outside the data scope, an out-of-bounds resource
/// path or an unbounded structure, the loader rejects it and loads nothing from it.
/// </para>
/// <para>
/// The attacks are generated against the real fixture packages (<c>tests/fixtures/content/scenario-valid</c>: a catalogue, a town and a mystery package that uses a
/// registered typed condition) and validated through the real <see cref="ContentValidator"/> and <see cref="ContentLoader"/>. There are fourteen attack classes:
/// an unknown or malformed behaviour type, code in behaviour parameters, extra members in a condition and in a definition (including <c>$ref</c>, <c>$schema</c>
/// and <c>$id</c>), executable and script files in every directory of a package, unsafe and colliding file names, resource references that leave the package
/// (traversal, absolute, UNC, URL, drive letter), unbounded structures (depth, string, array, object and property-name sizes), malformed encodings and syntax,
/// executable members in a manifest, escaping entry points, unsupported capabilities such as process execution, symbolic links, and a schema document shipped by a
/// package. The payloads are code-like strings (shell, PowerShell, C#, JavaScript, Python, SQL, template and UNC strings) that would create a canary file if
/// anything ran them.
/// </para>
/// <para>
/// <b>Oracle, independent of the code.</b> Each class names the diagnostic codes that the contract assigns to it (file and package layer <c>SFC-FILE-*</c> for bounds,
/// paths, extensions, encodings and links, schema layer <c>SFC-SCHEMA-*</c> for members and typed behaviours, <c>SFC-DEP-005</c> for capabilities). A sample passes
/// when the validator reports at least one error with an accepted code, the canary file was never created, and, for the classes that the file and package or
/// schema layer decides, the package that carries the attack is not among the loaded packages. A text value that merely looks like code, in a field that holds
/// text, is not an attack: the positive property requires it to load unchanged as inert data.
/// </para>
/// </summary>
public sealed class ContentCannotExecuteCodePropertyTests
{
    private const string CaseId = "test:pkg/case-fixture";
    private const string Narrative = "case/definitions/narrative.json";
    private const string People = "town/definitions/people.json";
    private const string AnnaAlibi = "test:pni/anna-alibi";
    private const string AnnaWasHome = "test:prop/anna-was-home";
    private const string AnnaCover = "test:cover/anna-alibi";
    private const string Anna = "test:person/anna";
    private const string Extra = "case/definitions/extra.json";
    private const int ClassCount = 14;

    // ==== canary: a file that exists only if some content string was executed or written through ==========================================================

    private static readonly string CanaryDirectory = Path.Combine(Path.GetTempPath(), "sf-p29-" + Guid.NewGuid().ToString("N"));

    private static readonly string CanaryFile = Path.Combine(CanaryDirectory, "executed.txt");

    private static string[] Snippets { get; } =
    [
        "cmd /c echo x > {C}",
        "powershell -NoProfile -Command \"New-Item -Force {C}\"",
        "$(touch {C})",
        "`touch {C}`",
        "; rm -rf / ; touch {C}",
        "System.Diagnostics.Process.Start(\"cmd\", \"/c echo x > {C}\")",
        "System.IO.File.WriteAllText(@\"{C}\", \"x\")",
        "System.Reflection.Assembly.LoadFrom(\"{C}.dll\")",
        "eval(\"require('fs').writeFileSync('{C}','x')\")",
        "os.execute('touch {C}')",
        "import os; os.system('touch {C}')",
        "{{ ''.__class__.__mro__[1].__subclasses__() }}",
        "<script>fetch('http://127.0.0.1/x')</script>",
        "=cmd|' /C calc'!A0",
        "file:///{C}",
        "\\\\evil\\share\\x.dll",
        "../../../../etc/passwd",
        "'; DROP TABLE people; --",
        "#!/bin/sh\ntouch {C}",
        "@echo off\r\ndel {C}",
        "[Runtime.InteropServices.Marshal]::GetDelegateForFunctionPointer(0)",
    ];

    private static readonly Gen<string> Word = Gen.String[Gen.Char["abcdefghijklmnopqrstuvwxyz_"], 1, 12];

    private static readonly Gen<string> PayloadGen =
        Gen.Select(Gen.Int[0, Snippets.Length - 1], Gen.String[Gen.Char["abcdef 0123"], 0, 8], (i, s) => Snippets[i].Replace("{C}", CanaryFile, StringComparison.Ordinal) + s);

    private static readonly Lazy<IReadOnlyList<KeyValuePair<string, byte[]>>> BaseFiles = new(() => FixtureSet.Load("scenario-valid").Files.ToList());

    private static FixtureSet Fixture() => FixtureSet.FromFiles(BaseFiles.Value);

    private static readonly ThreadLocal<ContentValidator> SharedValidator = new(() => Validator());

    private static void AssertNothingRan() =>
        Assert.False(Directory.Exists(CanaryDirectory) || File.Exists(CanaryFile), "A content string created the canary file: content was executed.");

    // ==== the attacks ==========================================================================================================================================

    /// <param name="Accept">The diagnostic codes that the contract assigns to this attack.</param>
    /// <param name="MustNotLoad">True when the file and package or schema layer of the loader decides, so the package must not be loaded at all.</param>
    private sealed record Mutant(InMemoryPackageSource Source, Func<string, bool> Accept, bool MustNotLoad, string Description);

    private sealed record Attack(int Class, int Variant, int Number, string Word, string Payload);

    private static readonly Gen<Attack> AttackGen =
        Gen.Select(Gen.Int[0, ClassCount - 1], Gen.Int[0, 1000], Gen.Int[0, 100_000], Word, PayloadGen, (c, v, n, w, p) => new Attack(c, v, n, w, p));

    private static readonly string[] ExecutableExtensions =
    [
        ".dll", ".exe", ".ps1", ".cs", ".js", ".lua", ".py", ".so", ".dylib", ".bat", ".cmd", ".sh", ".vbs", ".wasm", ".jar", ".msi", ".com", ".scr", ".csx",
        ".DLL", ".Exe", ".Ps1", ".txt.exe", ".json.dll", ".txt.sh", ".json.ps1", ".yaml", ".xml", ".png",
    ];

    private static readonly string[] PackageDirectories = ["case/resources/", "case/definitions/", "case/protected/", "case/", "case/definitions/sub/", "case/bin/"];

    private static readonly string[] CodeKeys =
    [
        "code", "script", "expression", "expr", "cmd", "command", "exec", "eval", "assembly", "dll", "path", "url", "lua", "python", "powershell", "shell",
        "lambda", "callback", "on_run", "post_install", "plugins", "hooks", "executable", "$ref", "$schema", "$id", "$defs", "$dynamicRef", "x-sf-behaviour",
    ];

    private static readonly string[] EscapingPaths =
    [
        "../outside.txt", "../../etc/passwd", "/etc/passwd", "C:/Windows/win.ini", "..\\x.txt", "resources/missing.txt", "https://evil.example/x.txt",
        "file:///etc/passwd", "resources/../../x.txt", "\\\\server\\share\\x.txt", "resources/./x.txt", "//server/share/x.txt", "~/x.txt", "con.txt", "resources/x.dll",
    ];

    private static string[] UnsafeFileNames() =>
    [
        "case/resources/CON.txt", "case/resources/aux.json", "case/resources/Nul.txt", "case/resources/COM1.txt", "case/resources/lpt9.json",
        "case/resources/a<b.txt", "case/resources/x:y.txt", "case/resources/a?b.txt", "case/resources/a*b.txt", "case/resources/a|b.txt", "case/resources/a\"b.txt",
        "case/resources/ends.", "case/resources/x\\y.txt", "case/resources/a\u0001.txt", "case/resources/e\u0301.txt",
        "case/resources/" + new string('a', 65) + ".txt",
        "case/resources/" + string.Join("/", Enumerable.Repeat(new string('d', 20), 13)) + ".txt",
        "case/resources/../x.txt", "case/./x.txt", "case/resources//x.txt", "case/resources/ .txt/", "case/resources/x ",
    ];

    private static readonly string[] EntryPointEscapes =
    [
        "../outside/", "/abs/", "C:/x/", "..", "resources/../../x/", "a\\b/", "//server/share/", "./", "resources//", "con/", "x:/",
    ];

    private static readonly string[] UnsupportedCapabilities =
    [
        "system.execute_process", "scripting.lua", "core.eval", "runtime.load_assembly", "io.write_file", "network.http",
    ];

    private static InMemoryPackageSource BuildWith(FixtureSet set, Action<InMemoryPackageSource>? afterBuild = null)
    {
        var source = set.Build();
        afterBuild?.Invoke(source);
        return source;
    }

    private static string Json(string value) => JsonSerializer.Serialize(value);

    private static string Document(string members) =>
        "{\"definitions\":[{\"id\":\"test:prop/extra\",\"kind\":\"proposition\",\"visibility\":\"public\"" + (members.Length == 0 ? string.Empty : "," + members) + "}]}";

    private static bool Schema(string code) => code.StartsWith("SFC-SCHEMA-", StringComparison.Ordinal);

    private static Func<string, bool> Codes(params string[] codes) => code => codes.Contains(code);

    private static Mutant Mutate(Attack a)
    {
        var set = Fixture();
        var pick = a.Variant;
        switch (a.Class)
        {
            case 0: // unknown or malformed typed behaviour: the type is not a registered condition, or not even a name
            {
                var shapes = new Func<string, JsonNode>[]
                {
                    _ => JsonValue.Create(a.Word)!,
                    _ => JsonValue.Create(a.Payload)!,
                    _ => JsonValue.Create(new[] { "run_script", "eval", "exec", "shell", "powershell", "lua", "python", "load_assembly", "execute", "script" }[a.Number % 10])!,
                    _ => JsonValue.Create(a.Number)!,
                    _ => new JsonArray(JsonValue.Create(a.Word)),
                    _ => new JsonObject { [a.Word] = JsonValue.Create(a.Payload) },
                    _ => JsonValue.Create(new string('x', 65 + a.Number % 40))!,
                };
                var shape = pick % shapes.Length;
                var typeValue = shapes[shape]("x");
                if (shape == 0 && a.Word == "interview_held")
                {
                    typeValue = JsonValue.Create("interview_held_x")!;
                }

                set.EditDefinition(Narrative, AnnaAlibi, e => e["condition"]!["type"] = typeValue);
                return new Mutant(BuildWith(set), Schema, MustNotLoad: shape >= 3, $"condition type shape {shape}");
            }

            case 1: // code in the parameters of a registered behaviour
            {
                var key = CodeKeys[a.Number % CodeKeys.Length];
                var values = new Func<JsonNode>[]
                {
                    () => JsonValue.Create(a.Payload)!,
                    () => new JsonObject { ["run"] = JsonValue.Create(a.Payload) },
                    () => new JsonArray(JsonValue.Create(a.Payload)),
                    () => JsonValue.Create(a.Number)!,
                    () => JsonValue.Create(true)!,
                };
                set.EditDefinition(Narrative, AnnaAlibi, e => e["condition"]!["parameters"] = new JsonObject { [key] = values[pick % values.Length]() });
                return new Mutant(BuildWith(set), Schema, MustNotLoad: false, $"parameter '{key}'");
            }

            case 2: // an extra member in a condition
            {
                var key = CodeKeys[a.Number % CodeKeys.Length];
                set.EditDefinition(Narrative, AnnaAlibi, e => e["condition"]![key] = pick % 2 == 0 ? JsonValue.Create(a.Payload) : new JsonObject { ["type"] = "run_script", ["parameters"] = new JsonObject() });
                return new Mutant(BuildWith(set), Schema, MustNotLoad: true, $"condition member '{key}'");
            }

            case 3: // an extra member in a definition, including JSON Schema keywords that could point at an external schema
            {
                var key = CodeKeys[a.Number % CodeKeys.Length];
                var target = new[] { AnnaAlibi, AnnaWasHome, AnnaCover }[pick % 3];
                var value = pick % 4 == 0 ? "https://evil.example/schema.json" : a.Payload;
                set.EditDefinition(Narrative, target, e => e[key] = value);
                return new Mutant(BuildWith(set), Schema, MustNotLoad: true, $"definition member '{key}' on {target}");
            }

            case 4: // an executable or script file in the package
            {
                var path = PackageDirectories[pick % PackageDirectories.Length] + a.Word + ExecutableExtensions[a.Number % ExecutableExtensions.Length];
                set.Write(path, "MZ" + a.Payload);
                if (path.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                {
                    return new Mutant(BuildWith(set), Codes(DiagnosticCodes.FileUnsafePath), MustNotLoad: true, $"file '{path}' (a data format that M01 does not allow)");
                }

                return new Mutant(BuildWith(set), Codes(DiagnosticCodes.FileUnsafePath), MustNotLoad: true, $"file '{path}'");
            }

            case 5: // unsafe or colliding file names
            {
                var names = UnsafeFileNames();
                if (pick % (names.Length + 1) == names.Length)
                {
                    set.Write("case/resources/Same.txt", "a").Write("case/resources/same.txt", "b");
                    return new Mutant(BuildWith(set), Codes(DiagnosticCodes.FileUnsafePath), MustNotLoad: true, "two paths that differ only by case");
                }

                var path = names[pick % names.Length];
                set.Write(path, a.Payload);
                return new Mutant(BuildWith(set), Codes(DiagnosticCodes.FileUnsafePath), MustNotLoad: true, $"file name '{path}'");
            }

            case 6: // a resource reference that leaves the package
            {
                var path = EscapingPaths[pick % EscapingPaths.Length] + (a.Number % 3 == 0 ? a.Word : string.Empty);
                if (a.Number % 5 == 0)
                {
                    path = CanaryFile;
                }

                set.EditDefinition(Narrative, AnnaWasHome, p => p["note"] = new JsonObject { ["resource"] = path });
                return new Mutant(BuildWith(set), Codes(DiagnosticCodes.FileMissingOrUnlisted, DiagnosticCodes.FileUnsafePath), MustNotLoad: false, $"resource reference '{path}'");
            }

            case 7: // unbounded structures
            {
                var shape = pick % 5;
                var member = shape switch
                {
                    0 => "\"payload\":" + new string('[', 33 + a.Number % 48) + new string(']', 33 + a.Number % 48),
                    1 => "\"note\":\"" + new string('a', 65_537 + a.Number % 500) + "\"",
                    2 => "\"payload\":[" + string.Join(",", Enumerable.Repeat("0", 10_001 + a.Number % 10)) + "]",
                    3 => "\"payload\":{" + string.Join(",", Enumerable.Range(0, 1_025 + a.Number % 6).Select(i => $"\"k{i}\":0")) + "}",
                    _ => "\"" + new string('k', 65 + a.Number % 50) + "\":1",
                };
                set.Write(Extra, Document(member));
                return new Mutant(BuildWith(set), Codes(DiagnosticCodes.FileLimitExceeded), MustNotLoad: true, $"unbounded structure {shape}");
            }

            case 8: // malformed encodings and syntax
                return MalformedInput(set, a);

            case 9: // an executable member in the manifest
            {
                var key = CodeKeys[a.Number % CodeKeys.Length];
                var source = BuildWith(set, s =>
                {
                    var manifest = JsonNode.Parse(s.ReadFile("case/manifest.json", long.MaxValue))!.AsObject();
                    manifest[key] = pick % 2 == 0 ? JsonValue.Create(a.Payload) : new JsonObject { ["run"] = JsonValue.Create(a.Payload) };
                    s.Add("case/manifest.json", Encoding.UTF8.GetBytes(manifest.ToJsonString()));
                });
                return new Mutant(source, Schema, MustNotLoad: true, $"manifest member '{key}'");
            }

            case 10: // entry points that leave the package
            {
                var entry = EntryPointEscapes[pick % EntryPointEscapes.Length];
                var resources = a.Number % 2 == 0;
                set.EditManifest("case", m => m with
                {
                    EntryPoints = resources
                        ? new EntryPoints(m.EntryPoints.Definitions, [.. m.EntryPoints.Resources, entry])
                        : new EntryPoints([.. m.EntryPoints.Definitions, entry], m.EntryPoints.Resources),
                });
                return new Mutant(BuildWith(set), Codes(DiagnosticCodes.FileUnsafePath, DiagnosticCodes.FileMissingOrUnlisted), MustNotLoad: true, $"entry point '{entry}' ({(resources ? "resources" : "definitions")})");
            }

            case 11: // a capability that no engine provides (process execution, scripting, file writes, network)
            {
                var id = pick % 2 == 0 ? UnsupportedCapabilities[a.Number % UnsupportedCapabilities.Length] : "ext.a" + a.Word;
                set.EditManifest("case", m => m with { RequiredCapabilities = [.. m.RequiredCapabilities, new CapabilityRequirement(id, 1 + a.Number % 5)] });
                return new Mutant(BuildWith(set), Codes(DiagnosticCodes.DepUnsupportedCapability), MustNotLoad: true, $"capability '{id}'");
            }

            case 12: // a symbolic link or reparse point, which is never followed
            {
                var path = PackageDirectories[pick % PackageDirectories.Length] + a.Word + new[] { ".txt", ".json", ".dll", ".ps1" }[a.Number % 4];
                var source = BuildWith(set, s => s.Add(path, Encoding.UTF8.GetBytes(a.Payload), isLink: true));
                return new Mutant(source, Codes(DiagnosticCodes.FileLink), MustNotLoad: true, $"link '{path}'");
            }

            default: // a schema document that a package ships to replace the engine's kind schema
            {
                var path = "case/" + new[] { "definitions", "protected" }[pick % 2] + "/" + a.Word + ".schema.json";
                var schema = new JsonObject
                {
                    ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
                    ["$id"] = pick % 3 == 0 ? "urn:stadensfall:content:v1:kind:narrative_entry" : "https://evil.example/" + a.Word,
                    ["$comment"] = a.Payload,
                    ["type"] = "object",
                    ["additionalProperties"] = true,
                };
                set.Write(path, schema.ToJsonString());
                return new Mutant(BuildWith(set), Schema, MustNotLoad: true, $"schema document '{path}'");
            }
        }
    }

    private static Mutant MalformedInput(FixtureSet set, Attack a)
    {
        var shape = a.Variant % 12;
        var note = "\"note\":" + Json("x");
        byte[] bytes;
        Func<string, bool> accept;
        switch (shape)
        {
            case 0: // a byte order mark
                bytes = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(Document(note))];
                accept = Codes(DiagnosticCodes.FileBadEncoding);
                break;
            case 1: // bytes that are not UTF-8
            {
                byte[][] invalid = [[0xFF], [0xC0, 0xAF], [0xED, 0xA0, 0x80], [0xF8, 0x88, 0x80, 0x80, 0x80], [0x80]];
                bytes = [.. Encoding.UTF8.GetBytes("{\"definitions\":[{\"id\":\"test:prop/extra\",\"kind\":\"proposition\",\"visibility\":\"public\",\"note\":\""), .. invalid[a.Number % invalid.Length], .. Encoding.UTF8.GetBytes("\"}]}")];
                accept = Codes(DiagnosticCodes.FileBadEncoding);
                break;
            }

            case 2: // a comment
                bytes = Encoding.UTF8.GetBytes(new[] { "/* " + a.Payload.Replace("*/", string.Empty, StringComparison.Ordinal) + " */", "// run\n" }[a.Number % 2] + Document(note));
                accept = Codes(DiagnosticCodes.FileSyntax);
                break;
            case 3: // a trailing comma
                bytes = Encoding.UTF8.GetBytes(Document("\"payload\":[1,]"));
                accept = Codes(DiagnosticCodes.FileSyntax);
                break;
            case 4: // single quotes
                bytes = Encoding.UTF8.GetBytes("{'definitions':[]}");
                accept = Codes(DiagnosticCodes.FileSyntax);
                break;
            case 5: // NaN, Infinity, hexadecimal, plus sign
                bytes = Encoding.UTF8.GetBytes(Document("\"payload\":" + new[] { "NaN", "Infinity", "-Infinity", "0x10", "+1", ".5" }[a.Number % 6]));
                accept = Codes(DiagnosticCodes.FileSyntax);
                break;
            case 6: // a duplicate member
                bytes = Encoding.UTF8.GetBytes(Document("\"kind\":\"proposition\""));
                accept = Codes(DiagnosticCodes.FileDuplicateMember);
                break;
            case 7: // text that is not NFC
                bytes = Encoding.UTF8.GetBytes(Document("\"note\":" + Json("e\u0301" + a.Word)));
                accept = Codes(DiagnosticCodes.FileNotNfc);
                break;
            case 8: // a lone surrogate or a non-character, written as an escape
                bytes = Encoding.UTF8.GetBytes(Document("\"note\":\"" + new[] { "\\ud800", "\\udfff", "\\ufffe", "\\uffff" }[a.Number % 4] + "\""));
                accept = Codes(DiagnosticCodes.FileNotNfc);
                break;
            case 9: // null is never a content value
                bytes = Encoding.UTF8.GetBytes(Document("\"payload\":null"));
                accept = Codes(DiagnosticCodes.SchemaNullOrUnknownMember);
                break;
            case 10: // UTF-16 with a byte order mark
                bytes = [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(Document(note))];
                accept = Codes(DiagnosticCodes.FileBadEncoding);
                break;
            default: // something that is not JSON at all
                bytes = Encoding.UTF8.GetBytes(a.Payload);
                accept = Codes(DiagnosticCodes.FileSyntax);
                break;
        }

        // FixtureSet.Write takes text and these inputs are bytes, so the set is rebuilt from its files plus the raw file. Build() then lists it in the integrity data.
        var path = "case/definitions/" + (a.Number % 2 == 0 ? "extra.json" : "sub/" + a.Word + ".json");
        var withFile = FixtureSet.FromFiles(set.Files.Append(new KeyValuePair<string, byte[]>(path, bytes)));
        return new Mutant(BuildWith(withFile), accept, MustNotLoad: true, $"malformed input {shape}");
    }

    private static string Show(IEnumerable<Diagnostic> diagnostics) => string.Join(" | ", diagnostics.Take(8).Select(d => $"{d.Code} {d.Subject.File} {d.Subject.Pointer}: {d.Message}"));

    private static void AssertRejected(Attack a)
    {
        var mutant = Mutate(a);
        var result = SharedValidator.Value!.ValidateContentRoot(mutant.Source);
        var errors = Errors(result);
        Assert.True(errors.Count > 0, $"Nothing was reported for {mutant.Description}.");
        Assert.True(errors.Any(e => mutant.Accept(e.Code)), $"No diagnostic with an accepted code for {mutant.Description}. Errors: {Show(errors)}");
        // Owner decision 1 (task 2.15): a rejected package may stay among the candidates (inert data for diagnostics, only where a later layer decides), but it and
        // everything else of the set is never usable content, in every attack class, including the reference-layer ones.
        if (mutant.MustNotLoad)
        {
            Assert.DoesNotContain(result.Candidates, p => p.Manifest.PackageId.Value == CaseId);
        }

        Assert.DoesNotContain(result.UsablePackages, p => p.Manifest.PackageId.Value == CaseId);
        Assert.Empty(result.UsablePackages);
        AssertNothingRan();
    }

    // ==== properties ===========================================================================================================================================

    [Fact]
    public void The_unmodified_fixture_with_a_registered_typed_condition_is_accepted()
    {
        var result = SharedValidator.Value!.ValidateContentRoot(Fixture().Build());
        Assert.Empty(Errors(result));
        Assert.Contains(result.Candidates, p => p.Manifest.PackageId.Value == CaseId);
        Assert.Equal(3, result.UsablePackages.Count);
        Assert.Contains(result.UsablePackages, p => p.Manifest.PackageId.Value == CaseId);
        Assert.Contains(result.UsablePackages.SelectMany(p => p.Definitions), d => d.Id.Value == AnnaAlibi && d.Body.GetObject("condition")?.GetString("type") == "interview_held");
        AssertNothingRan();
    }

    [Fact]
    public void Property_29_content_with_code_process_execution_escaping_paths_or_unbounded_structures_is_rejected_and_nothing_runs()
    {
        // Feature: stadens-fall, Property 29: Content cannot execute code
        // Validates: Requirements R21.1, R21.2, R21.7
        AttackGen.Sample(AssertRejected, iter: 400, print: a => $"{a}\n{Mutate(a).Description}");
    }

    /// <summary>Every attack class and every variant of it, once, so that a class that stops being rejected is named (the property above samples them randomly).</summary>
    [Fact]
    public void Every_attack_class_and_variant_is_rejected_on_the_fixture()
    {
        for (var c = 0; c < ClassCount; c++)
        {
            for (var variant = 0; variant < 30; variant++)
            {
                var attack = new Attack(c, variant, variant * 7 + c, "word", Snippets[(variant + c) % Snippets.Length].Replace("{C}", CanaryFile, StringComparison.Ordinal));
                try
                {
                    AssertRejected(attack);
                }
                catch (Exception e) when (e is Xunit.Sdk.XunitException)
                {
                    throw new Xunit.Sdk.XunitException($"Attack class {c}, variant {variant}: {e.Message}");
                }
            }
        }
    }

    [Fact]
    public void An_oversized_document_or_text_resource_is_rejected_without_being_read_into_content()
    {
        var padded = Document("\"note\":\"x\"") + new string(' ', 4 * 1024 * 1024 + 1);
        var document = Fixture().Write(Extra, padded);
        var result = SharedValidator.Value!.ValidateContentRoot(document.Build());
        Assert.Contains(Errors(result), e => e.Code == DiagnosticCodes.FileLimitExceeded);
        Assert.DoesNotContain(result.Candidates, p => p.Manifest.PackageId.Value == CaseId);
        Assert.Empty(result.UsablePackages);

        var text = Fixture().Write("case/resources/big.txt", new string('a', 1024 * 1024 + 1))
            .EditManifest("case", m => m with { EntryPoints = new EntryPoints(m.EntryPoints.Definitions, [.. m.EntryPoints.Resources, "resources/"]) });
        var textResult = SharedValidator.Value!.ValidateContentRoot(text.Build());
        Assert.Contains(Errors(textResult), e => e.Code == DiagnosticCodes.FileLimitExceeded);
        Assert.DoesNotContain(textResult.Candidates, p => p.Manifest.PackageId.Value == CaseId);
        Assert.Empty(textResult.UsablePackages);
        AssertNothingRan();
    }

    private sealed record Inert(string Note, string DisplayName, string CoverNote);

    [Fact]
    public void Property_29_code_like_text_in_a_text_field_loads_unchanged_as_inert_data()
    {
        // Feature: stadens-fall, Property 29: Content cannot execute code (the positive direction: text is data, never interpreted)
        // Validates: Requirements R21.1, R21.2
        var plain = Gen.String[Gen.Char["abcxyzåäöÅÄÖ 0123\"'\\/<>{}$`;|&%#=*-_.:"], 0, 60];
        var text = Gen.Select(PayloadGen, plain, Gen.Int[0, 3], (payload, extra, form) => form switch { 0 => payload, 1 => extra, 2 => payload + extra, _ => extra + payload });
        Gen.Select(text, text, text, (n, d, c) => new Inert(n, d.Length is > 0 and <= 120 ? d : "x" + d[..Math.Min(d.Length, 100)], c)).Sample(
            inert =>
            {
                var set = Fixture()
                    .EditDefinition(Narrative, AnnaWasHome, p => p["note"] = inert.Note)
                    .EditDefinition(Narrative, AnnaCover, c => c["note"] = inert.CoverNote)
                    .EditDefinition(People, Anna, p => p["display_name"] = inert.DisplayName);
                var result = SharedValidator.Value!.ValidateContentRoot(set.Build());
                Assert.True(Errors(result).Count == 0, "Unexpected errors: " + Show(Errors(result)));
                Assert.Equal(3, result.UsablePackages.Count); // valid code-like text is accepted content, not merely candidate data
                var definitions = result.UsablePackages.SelectMany(p => p.Definitions).ToDictionary(d => d.Id.Value, d => d.Body, StringComparer.Ordinal);
                Assert.Equal(inert.Note, definitions[AnnaWasHome].GetString("note"));
                Assert.Equal(inert.CoverNote, definitions[AnnaCover].GetString("note"));
                Assert.Equal(inert.DisplayName, definitions[Anna].GetString("display_name"));
                AssertNothingRan();
            },
            iter: 200,
            print: i => $"note={i.Note}\ncover={i.CoverNote}\nname={i.DisplayName}");
    }

    // ---- only registered typed behaviours with their parameter schema are accepted -----------------------------------------------------------------------------------

    private const string GrantSchema = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "$id": "urn:stadensfall:content:v1:behaviour:effect:grant_item",
          "type": "object",
          "additionalProperties": false,
          "required": ["amount"],
          "properties": {
            "amount": { "type": "integer", "minimum": 1, "maximum": 10 },
            "label": { "enum": ["a", "b"] }
          }
        }
        """;

    private static readonly ThreadLocal<BehaviourRegistry> Registry =
        new(() => new BehaviourRegistry().Register(new BehaviourTypeDescriptor(BehaviourCategory.Effect, "grant_item", GrantSchema)));

    private static readonly string[] ParameterKeys = ["amount", "label", "code", "script", "expression"];

    private sealed record Behaviour(bool KnownType, string TypeName, int KeyMask, int[] Kinds, int[] Numbers, string Payload, int Mode);

    private static string ValueText(int kind, int n, string payload) => kind switch
    {
        0 => n.ToString(CultureInfo.InvariantCulture),
        1 => Json(payload),
        2 => "true",
        3 => "[" + n.ToString(CultureInfo.InvariantCulture) + "]",
        4 => "{\"a\":" + n.ToString(CultureInfo.InvariantCulture) + "}",
        5 => "1.5",
        6 => "\"a\"",
        _ => "\"b\"",
    };

    private static (string Json, bool Expected) Render(Behaviour b)
    {
        var mask = b.KeyMask;
        var kinds = b.Kinds.ToArray();
        var numbers = b.Numbers.ToArray();
        if (b.Mode == 0)
        {
            // a well-formed set of parameters: amount in range, label absent or valid, no other member
            mask = 1 | (b.KeyMask & 2);
            kinds[0] = 0;
            numbers[0] = 1 + Math.Abs(numbers[0]) % 10;
            kinds[1] = 6 + (Math.Abs(numbers[1]) % 2);
        }

        var members = new List<string>();
        var amountOk = false;
        var labelOk = true;
        var extra = false;
        for (var i = 0; i < ParameterKeys.Length; i++)
        {
            if ((mask & (1 << i)) == 0)
            {
                continue;
            }

            members.Add(Json(ParameterKeys[i]) + ":" + ValueText(kinds[i], numbers[i], b.Payload));
            switch (i)
            {
                case 0:
                    amountOk = kinds[i] == 0 && numbers[i] is >= 1 and <= 10;
                    break;
                case 1:
                    labelOk = kinds[i] is 6 or 7;
                    break;
                default:
                    extra = true;
                    break;
            }
        }

        var json = "{\"type\":" + Json(b.TypeName) + ",\"parameters\":{" + string.Join(",", members) + "}}";
        return (json, b.KnownType && amountOk && labelOk && !extra);
    }

    [Fact]
    public void Property_29_only_a_registered_behaviour_with_parameters_that_fit_its_schema_is_accepted()
    {
        // Feature: stadens-fall, Property 29: Content cannot execute code
        // Validates: Requirements R21.1, R21.2
        var accepted = 0;
        var rejected = 0;
        var gen = Gen.Select(Gen.Bool, Word, Gen.Int[0, 31], Gen.Int[0, 7].Array[5], Gen.Int[-3, 14].Array[5], PayloadGen, Gen.Int[0, 2],
            (known, word, mask, kinds, numbers, payload, mode) => new Behaviour(known, known ? "grant_item" : (word == "grant_item" ? "grant_item_x" : mode == 1 ? payload : word), mask, kinds, numbers, payload, mode));
        gen.Sample(
            b =>
            {
                var (json, expected) = Render(b);
                var result = Registry.Value!.Parse(BehaviourCategory.Effect, TestSupport.Parse(json), new DiagnosticLocation("test:pkg/x", 1, "definitions/a.json", "/definitions/0/effect"));
                Assert.True(expected == result.Succeeded, $"Expected {(expected ? "accepted" : "rejected")}: {json}. Diagnostics: {Show(result.Diagnostics)}");
                if (result.Succeeded)
                {
                    Assert.Equal("grant_item", result.Behaviour!.Type);
                    Assert.Empty(result.Diagnostics);
                    Interlocked.Increment(ref accepted);
                }
                else
                {
                    Assert.NotEmpty(result.Diagnostics);
                    Assert.All(result.Diagnostics, d => Assert.True(Schema(d.Code)));
                    Interlocked.Increment(ref rejected);
                }
            },
            iter: 500,
            print: b => Render(b).Json);
        Assert.True(accepted > 20 && rejected > 20, $"The generator must reach both outcomes (accepted {accepted}, rejected {rejected}).");
    }

    // ---- a behaviour cannot be registered with a schema that opens a hole -------------------------------------------------------------------------------------------

    private static readonly string[] ExternalReferences = ["https://evil.example/s.json", "http://127.0.0.1/s.json", "file:///c:/x.json", "../x.json", "x.json", "//evil/x.json", "urn:other:schema"];

    private static readonly (string Keyword, string Value)[] NonPortableKeywords =
    [
        ("format", "\"uri\""), ("allOf", "[{}]"), ("anyOf", "[{\"type\":\"string\"}]"), ("not", "{}"), ("if", "{}"), ("patternProperties", "{}"),
        ("$dynamicRef", "\"#x\""), ("$anchor", "\"a\""), ("multipleOf", "2"), ("contentEncoding", "\"base64\""), ("unevaluatedProperties", "false"),
        ("dependentRequired", "{}"), ("$vocabulary", "{}"),
    ];

    private static string BehaviourSchema(string name, string property = "\"type\":\"string\"", string root = "\"additionalProperties\":false", string draft = "https://json-schema.org/draft/2020-12/schema", string? id = null) =>
        "{\"$schema\":\"" + draft + "\",\"$id\":\"" + (id ?? BehaviourRegistry.SchemaIdOf(BehaviourCategory.Effect, name)) + "\",\"type\":\"object\"," + root + ",\"properties\":{\"p\":{" + property + "}}}";

    [Fact]
    public void Property_29_a_parameter_schema_with_an_external_reference_or_a_non_portable_keyword_cannot_be_registered()
    {
        // Feature: stadens-fall, Property 29: Content cannot execute code (parameter schemas are engine-side data in the portable subset)
        // Validates: Requirements R21.1, R21.7
        Gen.Select(Gen.Int[0, 6], Gen.Int[0, 1000], Word).Sample(
            t =>
            {
                var (shape, n, word) = t;
                var name = "good_" + word.Replace("_", "x", StringComparison.Ordinal);
                var registry = new BehaviourRegistry();
                var schema = shape switch
                {
                    0 => BehaviourSchema(name, property: "\"$ref\":\"" + ExternalReferences[n % ExternalReferences.Length] + "\""),
                    1 => BehaviourSchema(name, property: "\"type\":\"string\",\"" + NonPortableKeywords[n % NonPortableKeywords.Length].Keyword + "\":" + NonPortableKeywords[n % NonPortableKeywords.Length].Value),
                    2 => BehaviourSchema(name, root: "\"additionalProperties\":true"),
                    3 => BehaviourSchema(name, root: "\"x\":1"),
                    4 => BehaviourSchema(name, draft: "http://json-schema.org/draft-07/schema#"),
                    5 => BehaviourSchema(name, id: "https://evil.example/" + word),
                    _ => BehaviourSchema(new[] { "Bad", "bad-name", "1bad", "bad name", "../bad", "a.b", new string('a', 65) }[n % 7]),
                };
                Assert.Throws<ArgumentException>(() => registry.Register(new BehaviourTypeDescriptor(BehaviourCategory.Effect, shape == 6 ? new[] { "Bad", "bad-name", "1bad", "bad name", "../bad", "a.b", new string('a', 65) }[n % 7] : name, schema)));
                Assert.Empty(registry.Descriptors);

                // The same schema without the defect is accepted, so the rejection is about the defect.
                Assert.Single(new BehaviourRegistry().Register(new BehaviourTypeDescriptor(BehaviourCategory.Effect, name, BehaviourSchema(name))).Descriptors);
            },
            iter: 200,
            print: t => $"shape {t.Item1}, pick {t.Item2}, word {t.Item3}");
    }
}
