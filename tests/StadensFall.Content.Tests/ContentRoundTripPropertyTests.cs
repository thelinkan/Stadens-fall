using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CsCheck;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;
using StadensFall.Content.Validation;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// Feature: stadens-fall, Property 4: Content definition round trip (task 2.11, content contracts 5.1, 5.2, 5.4).
/// <para>
/// For every valid definition d, <c>parse(print(d))</c> equals d under semantic equality (member order ignored, <c>set</c> arrays compared as sets, ordered
/// arrays in order, decimals by value, time values by instant), and <c>print(parse(print(d)))</c> equals <c>print(d)</c> byte for byte. The property is tested at
/// four levels, always against the real reader, printer, schemas, canonicaliser and validator:
/// </para>
/// <list type="number">
/// <item><b>Generic JSON</b> (bounded-reader limits): generated documents with Swedish letters, quotes, backslashes, control characters, empty containers,
/// supplementary characters, nesting up to the limit and decimals drawn as (mantissa, scale) including trailing-zero spellings, zero and the largest allowed magnitude.</item>
/// <item><b>Schema-aware</b>: generated definitions of a test kind that has every array and number class (set of strings, set of objects by key, ordered and unmarked
/// arrays, integer and decimal fields of scale 1, 2 and 9), of the production kinds (<c>person</c> with all <c>Known&lt;T&gt;</c> forms and generation controls,
/// <c>case_relevance</c>, <c>narrative_entry</c>, <c>proposition</c>, <c>attribute_vocabulary</c>, from the generator of Property 3) and of a test kind that carries the <c>defs</c>
/// forms <c>time_value</c> (six tagged forms), <c>time_bound</c>, <c>interval</c> and <c>text_ref</c> (no production kind carries them yet, task 6.4). They are written in an untidy
/// spelling (member order, set order, whitespace, escapes, trailing zeros), canonicalised by <see cref="PackageCanonicaliser"/>, and the result is compared with the source.</item>
/// <item><b>Manifest</b>: <see cref="ManifestWriter"/> and <see cref="ManifestReader"/>, the digest, and set-array order.</item>
/// <item><b>Rejection</b>: input that the canonical form forbids is rejected with the code of the contract, never normalised (BOM, invalid UTF-8, non-NFC text, lone surrogates, duplicate members,
/// number forms outside the grammar, a fraction in an integer field, more significant fractional digits than <c>x-sf-scale</c> (trailing zeros do not count), nesting above the limit).</item>
/// </list>
/// <para>
/// The canonical print of an exact time (contracts 7.4: Stockholm local time with offset, never <c>Z</c>) is implemented since task 2.14 by <c>PackageCanonicaliser</c>
/// (<c>ExactTimeCanonicaliser</c>). Level 4 still compares time strings by instant (contracts 5.4), and the 2.14 retest (section 4b) adds exact-time generators: equivalent spellings print
/// to byte-identical files, compared with an independent oracle of the Stockholm-2 offsets, and invalid offsets are reported and never corrected.
/// </para>
/// </summary>
public sealed class ContentRoundTripPropertyTests
{
    private const long MaxInteger = ContentJsonNumber.MaxInteger;
    private const string DefinitionsFile = "definitions/definitions.json";
    private const string ManifestName = "manifest.json";

    // ---- construction helpers ----------------------------------------------------------------------------------------------------------------------------------

    private static ContentJsonValue S(string value) => new ContentJsonString(value);

    private static ContentJsonValue I(long value) => ContentJsonNumber.FromInt64(value);

    private static ContentJsonValue Num(string token) =>
        ContentJsonNumber.TryCreate(token, out var number, out var reason) ? number! : throw new InvalidOperationException($"'{token}' is not a content number: {reason}");

    private static ContentJsonObject O(params (string Name, ContentJsonValue Value)[] members) =>
        new(members.Select(m => new KeyValuePair<string, ContentJsonValue>(m.Name, m.Value)));

    private static ContentJsonArray A(IEnumerable<ContentJsonValue> items) => new(items);

    private static ContentJsonObject WithoutDuplicateNames(IEnumerable<(string Name, ContentJsonValue Value)> members) =>
        new(members.GroupBy(m => m.Name, StringComparer.Ordinal).Select(g => new KeyValuePair<string, ContentJsonValue>(g.Key, g.First().Value)));

    private static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

    private static ContentJsonValue ReadOk(byte[] bytes)
    {
        var read = ContentJsonReader.Read(bytes);
        Assert.True(read.IsSuccess, read.Error?.Message);
        return read.Root!;
    }

    private static string Describe(ContentJsonValue value)
    {
        try
        {
            return CanonicalJsonPrinter.PrintToString(value);
        }
        catch (InvalidOperationException exception)
        {
            return "(cannot be printed: " + exception.Message + ")";
        }
    }

    // ---- generators: text, numbers, trees -------------------------------------------------------------------------------------------------------------------------

    private static readonly string[] Fragments =
    [
        "a", "Z", "0", " ", "'", "\"", "\\", "/", "\b", "\t", "\n", "\f", "\r", "\u0000", "\u0001", "\u001f", "\u007f", "\u0085", "\u00a0",
        "å", "ä", "ö", "Å", "Ä", "Ö", "é", "ß", "\u0301", "\u030a", "\u0308", "e\u0301", "A\u030a", "\u2028", "\u2029", "\uff5e",
        "\ud83d\ude00", "\ud83d\udca9", "\ud55c", "\ue000", "\\u0041", "\\n",
    ];

    /// <summary>Strings as the contracts name them (5.4): Swedish letters, quotes, backslashes, control characters, supplementary characters. Always NFC, because the reader rejects the rest.</summary>
    private static readonly Gen<string> TextGen = Gen.OneOf(Fragments).List[0, 8].Select(parts => string.Concat(parts).Normalize(NormalizationForm.FormC));

    private static readonly Gen<string> NonEmptyText = TextGen.Where(t => t.Length > 0);

    private static string Spell(long whole, string fraction, bool negative)
    {
        var isZero = whole == 0 && fraction.All(c => c == '0');
        return (negative && !isZero ? "-" : string.Empty) + whole.ToString(CultureInfo.InvariantCulture) + (fraction.Length > 0 ? "." + fraction : string.Empty);
    }

    private static readonly Gen<ContentJsonValue> IntegerGen = Gen.Long[-MaxInteger, MaxInteger].Select(v => I(v));

    /// <summary>Fractional digits, biased towards zeros so that trailing-zero spellings are frequent.</summary>
    private static readonly Gen<string> FractionGen = Gen.OneOf(Gen.Int[0, 9], Gen.Const(0)).List[1, 9].Select(digits => string.Concat(digits));

    private static readonly string[] BoundaryDecimals =
    [
        "0", "0.0", "0.000000000", "9007199254740991", "-9007199254740991", "9007199254740991.999999999", "-9007199254740991.999999999", "0.000000001",
        "0.100000000", "1.50", "10.00", "100", "-1.0", "5", "-0.000000001", "9007199254740990.000000000",
    ];

    private static readonly Gen<ContentJsonValue> DecimalGen = Gen.OneOf(
        Gen.Select(Gen.Long[0, MaxInteger], FractionGen, Gen.Bool, (whole, fraction, negative) => Num(Spell(whole, fraction, negative))),
        Gen.OneOf(BoundaryDecimals).Select(Num));

    private static readonly Gen<ContentJsonValue> BoolGen = Gen.Bool.Select(b => (ContentJsonValue)new ContentJsonBoolean(b));

    private static readonly Gen<ContentJsonValue> TextValue = TextGen.Select(S);

    private static readonly Gen<ContentJsonValue> ScalarWithDecimals = Gen.OneOf(TextValue, TextValue, IntegerGen, DecimalGen, DecimalGen, BoolGen);

    private static readonly Gen<ContentJsonValue> ScalarIntegersOnly = Gen.OneOf(TextValue, TextValue, IntegerGen, BoolGen);

    /// <summary>A tree with at most <paramref name="levels"/> nested containers (the reader accepts 32). The recursion is lazy and subcritical, so documents stay small.</summary>
    private static Gen<ContentJsonValue> Tree(int levels, bool decimals)
    {
        var scalar = decimals ? ScalarWithDecimals : ScalarIntegersOnly;
        if (levels <= 0)
        {
            return scalar;
        }

        var array = Gen.Const(0).SelectMany(_ => Tree(levels - 1, decimals).List[0, 4]).Select(items => (ContentJsonValue)new ContentJsonArray(items));
        var obj = Gen.Const(0).SelectMany(_ => Gen.Select(TextGen, Tree(levels - 1, decimals)).List[0, 4])
            .Select(members => (ContentJsonValue)WithoutDuplicateNames(members.Select(m => (m.Item1, m.Item2))));
        return Gen.OneOf(scalar, scalar, scalar, scalar, scalar, array, obj);
    }

    /// <summary>Exactly <paramref name="depth"/> nested containers (arrays and objects alternating) around one scalar.</summary>
    private static ContentJsonValue Chain(int depth, ContentJsonValue leaf)
    {
        var value = leaf;
        for (var level = 0; level < depth; level++)
        {
            value = level % 2 == 0 ? A([value]) : O(("k", value));
        }

        return value;
    }

    // ---- inspection helpers ---------------------------------------------------------------------------------------------------------------------------------------

    private static IEnumerable<string> Tokens(ContentJsonValue value) => value switch
    {
        ContentJsonNumber n => [n.Token],
        ContentJsonObject o => o.Members.SelectMany(m => Tokens(m.Value)),
        ContentJsonArray a => a.Items.SelectMany(Tokens),
        _ => [],
    };

    /// <summary>Independent oracle for contracts 5.1 rule 3: the shortest form, no trailing zeros, integer values without a fraction. It never uses the printer.</summary>
    private static string Oracle(string token) => token.Contains('.', StringComparison.Ordinal) ? token.TrimEnd('0').TrimEnd('.') : token;

    private static void AssertTokensAreCanonical(ContentJsonValue source, ContentJsonValue canonical)
    {
        Assert.Equal(Tokens(source).Select(Oracle).Order(StringComparer.Ordinal), Tokens(canonical).Order(StringComparer.Ordinal));
        Assert.All(Tokens(canonical), token => Assert.False(token.Contains('.', StringComparison.Ordinal) && token.EndsWith('0'), $"'{token}' keeps a trailing zero."));
    }

    private static void AssertMembersSorted(ContentJsonValue value)
    {
        switch (value)
        {
            case ContentJsonObject o:
                var names = o.Members.Select(m => m.Key).ToList();
                for (var i = 1; i < names.Count; i++)
                {
                    Assert.True(CanonicalJsonPrinter.CompareUtf8(names[i - 1], names[i]) < 0, "Members are not sorted by their UTF-8 bytes.");
                }

                foreach (var (_, child) in o.Members)
                {
                    AssertMembersSorted(child);
                }

                break;
            case ContentJsonArray a:
                foreach (var item in a.Items)
                {
                    AssertMembersSorted(item);
                }

                break;
        }
    }

    private static void AssertCanonicalShape(byte[] bytes)
    {
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "BOM");
        var text = new UTF8Encoding(false, true).GetString(bytes);
        Assert.EndsWith("\n", text, StringComparison.Ordinal);
        Assert.False(text.EndsWith("\n\n", StringComparison.Ordinal), "more than one final LF");
        Assert.All(text.Where(c => c < ' ' && c != '\n'), c => Assert.Fail($"control character U+{(int)c:X4} written literally"));
        AssertEscapesAreMinimal(text);
    }

    /// <summary>Contracts 5.2 rule 5: only <c>\"</c>, <c>\\</c>, the short forms <c>\b \t \n \f \r</c> and lowercase <c>\u00xx</c> for the other control characters are ever written. Never <c>\/</c>.</summary>
    private static void AssertEscapesAreMinimal(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\\')
            {
                continue;
            }

            Assert.True(i + 1 < text.Length, "a backslash ends the text");
            var next = text[i + 1];
            if (next is '"' or '\\' or 'b' or 't' or 'n' or 'f' or 'r')
            {
                i++;
                continue;
            }

            Assert.True(next == 'u' && i + 5 < text.Length, $"escape \\{next} is not one of the canonical escapes");
            var digits = text.Substring(i + 2, 4);
            Assert.Matches("^00[01][0-9a-f]$", digits);
            Assert.DoesNotContain(Convert.ToInt32(digits, 16), new[] { 0x08, 0x09, 0x0A, 0x0C, 0x0D });
            i += 5;
        }
    }

    private static string SetKey(ContentJsonValue item, ArrayOrder order) =>
        order.Key is null ? ((ContentJsonString)item).Value : ((ContentJsonObject)item).GetString(order.Key)!;

    /// <summary>Every array that the locator names a set is sorted by its key in this (canonical) tree. Returns how many set arrays with at least two elements were met.</summary>
    private static int AssertSetsSorted(ContentJsonValue value, ArrayOrderLocator locator, List<PathSegment> path)
    {
        var met = 0;
        switch (value)
        {
            case ContentJsonObject o:
                foreach (var (name, child) in o.Members)
                {
                    path.Add(PathSegment.Member(name, child));
                    met += AssertSetsSorted(child, locator, path);
                    path.RemoveAt(path.Count - 1);
                }

                break;
            case ContentJsonArray a:
                var order = locator(path);
                if (order.IsSet)
                {
                    var keys = a.Items.Select(i => SetKey(i, order)).ToList();
                    for (var i = 1; i < keys.Count; i++)
                    {
                        Assert.True(CanonicalJsonPrinter.CompareUtf8(keys[i - 1], keys[i]) <= 0, "A set array is not sorted by its key.");
                    }

                    met += a.Items.Count >= 2 ? 1 : 0;
                }

                for (var i = 0; i < a.Items.Count; i++)
                {
                    path.Add(PathSegment.At(i, a.Items[i]));
                    met += AssertSetsSorted(a.Items[i], locator, path);
                    path.RemoveAt(path.Count - 1);
                }

                break;
        }

        return met;
    }

    /// <summary>Semantic equality of contracts 5.4 over a schema: member order ignored, set arrays compared as sets, ordered arrays in order, decimals by value, strings by <paramref name="sameString"/>.</summary>
    private static bool SameMeaning(ContentJsonValue left, ContentJsonValue right, ArrayOrderLocator locator, Func<string, string, bool>? sameString = null) =>
        SameMeaning(left, right, locator, [], sameString ?? string.Equals);

    private static bool SameMeaning(ContentJsonValue left, ContentJsonValue right, ArrayOrderLocator locator, List<PathSegment> path, Func<string, string, bool> sameString)
    {
        switch (left)
        {
            case ContentJsonObject a when right is ContentJsonObject b:
                if (a.Members.Count != b.Members.Count)
                {
                    return false;
                }

                foreach (var (name, value) in a.Members)
                {
                    if (!b.TryGet(name, out var other))
                    {
                        return false;
                    }

                    path.Add(PathSegment.Member(name, value));
                    var same = SameMeaning(value, other, locator, path, sameString);
                    path.RemoveAt(path.Count - 1);
                    if (!same)
                    {
                        return false;
                    }
                }

                return true;
            case ContentJsonArray a when right is ContentJsonArray b:
                if (a.Items.Count != b.Items.Count)
                {
                    return false;
                }

                var order = locator(path);
                var first = a.Items.Select((item, index) => (Item: item, Index: index)).ToList();
                var second = b.Items.Select((item, index) => (Item: item, Index: index)).ToList();
                if (order.IsSet)
                {
                    int Compare((ContentJsonValue Item, int Index) x, (ContentJsonValue Item, int Index) y)
                    {
                        var byKey = CanonicalJsonPrinter.CompareUtf8(SetKey(x.Item, order), SetKey(y.Item, order));
                        return byKey != 0 ? byKey : x.Index.CompareTo(y.Index);
                    }

                    first.Sort(Compare);
                    second.Sort(Compare);
                }

                for (var i = 0; i < first.Count; i++)
                {
                    path.Add(PathSegment.At(first[i].Index, first[i].Item));
                    var same = SameMeaning(first[i].Item, second[i].Item, locator, path, sameString);
                    path.RemoveAt(path.Count - 1);
                    if (!same)
                    {
                        return false;
                    }
                }

                return true;
            case ContentJsonString a when right is ContentJsonString b:
                return sameString(a.Value, b.Value);
            case ContentJsonNumber a when right is ContentJsonNumber b:
                return a.AsDecimal() == b.AsDecimal();
            case ContentJsonBoolean a when right is ContentJsonBoolean b:
                return a.Value == b.Value;
            default:
                return false;
        }
    }

    // ---- an untidy writer: the same meaning in a different spelling --------------------------------------------------------------------------------------------------

    private static readonly (Regex Pattern, int Scale)[] DecimalFields =
    [
        (new Regex(@"/shoe_size/(known|around|between/\*|min|max|step)$", RegexOptions.CultureInvariant), 1),
        (new Regex(@"/constraint/(min|max)$", RegexOptions.CultureInvariant), 1),
        (new Regex(@"/weight$", RegexOptions.CultureInvariant), 2),
        (new Regex(@"/precise$", RegexOptions.CultureInvariant), 9),
        (new Regex(@"/amount$", RegexOptions.CultureInvariant), 1),
    ];

    /// <summary>
    /// Writes a value as valid content JSON that the canonical form would never produce: random whitespace and line endings, shuffled member order, shuffled <c>set</c> arrays
    /// (never ordered ones), random <c>\uXXXX</c> and <c>\/</c> escapes, and trailing zeros up to nine fractional digits on decimal fields. The meaning is unchanged.
    /// </summary>
    private sealed class UntidyWriter(Random random, ArrayOrderLocator locator, bool spellZeros)
    {
        private readonly StringBuilder _text = new();
        private readonly List<PathSegment> _path = [];

        public string Write(ContentJsonValue root)
        {
            Value(root);
            return _text.ToString();
        }

        public byte[] WriteBytes(ContentJsonValue root) => Utf8(Write(root));

        private void Space()
        {
            switch (random.Next(7))
            {
                case 0: _text.Append(' '); break;
                case 1: _text.Append("\r\n"); break;
                case 2: _text.Append('\n').Append(' ', random.Next(6)); break;
                case 3: _text.Append('\t'); break;
                default: break;
            }
        }

        private List<T> Shuffle<T>(List<T> items)
        {
            for (var i = items.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }

            return items;
        }

        private void Value(ContentJsonValue value)
        {
            switch (value)
            {
                case ContentJsonObject o:
                    _text.Append('{');
                    var members = Shuffle(o.Members.ToList());
                    for (var i = 0; i < members.Count; i++)
                    {
                        Space();
                        Quote(members[i].Key);
                        Space();
                        _text.Append(':');
                        Space();
                        _path.Add(PathSegment.Member(members[i].Key, members[i].Value));
                        Value(members[i].Value);
                        _path.RemoveAt(_path.Count - 1);
                        Space();
                        if (i < members.Count - 1)
                        {
                            _text.Append(',');
                        }
                    }

                    _text.Append('}');
                    break;
                case ContentJsonArray a:
                    _text.Append('[');
                    var items = a.Items.Select((item, index) => (Item: item, Index: index)).ToList();
                    if (locator(_path).IsSet)
                    {
                        Shuffle(items);
                    }

                    for (var i = 0; i < items.Count; i++)
                    {
                        Space();
                        _path.Add(PathSegment.At(items[i].Index, items[i].Item));
                        Value(items[i].Item);
                        _path.RemoveAt(_path.Count - 1);
                        Space();
                        if (i < items.Count - 1)
                        {
                            _text.Append(',');
                        }
                    }

                    _text.Append(']');
                    break;
                case ContentJsonString s:
                    Quote(s.Value);
                    break;
                case ContentJsonNumber n:
                    _text.Append(SpellNumber(n.Token));
                    break;
                case ContentJsonBoolean b:
                    _text.Append(b.Value ? "true" : "false");
                    break;
            }
        }

        private string SpellNumber(string token)
        {
            if (!spellZeros)
            {
                return token;
            }

            var pattern = CanonicalJsonPrinter.PatternOf(_path);
            foreach (var (regex, scale) in DecimalFields)
            {
                if (!regex.IsMatch(pattern))
                {
                    continue;
                }

                var digits = token.Contains('.', StringComparison.Ordinal) ? token.Length - token.IndexOf('.', StringComparison.Ordinal) - 1 : 0;
                // Zeros may also run beyond the scale (up to the nine-digit token limit): they do not raise the effective scale (contracts 5.1 rule 1).
                var target = random.Next(digits, 10);
                return target > digits ? (digits == 0 ? token + "." : token) + new string('0', target - digits) : token;
            }

            return token;
        }

        private void Quote(string value)
        {
            _text.Append('"');
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (char.IsHighSurrogate(c) && i + 1 < value.Length)
                {
                    var escape = random.Next(3) == 0;
                    Append(c, escape);
                    Append(value[++i], escape);
                    continue;
                }

                Append(c, random.Next(8) == 0);
            }

            _text.Append('"');
        }

        private void Append(char c, bool escape)
        {
            var hex = random.Next(2) == 0 ? "x4" : "X4";
            if (escape)
            {
                _text.Append("\\u").Append(((int)c).ToString(hex, CultureInfo.InvariantCulture));
                return;
            }

            switch (c)
            {
                case '"': _text.Append("\\\""); break;
                case '\\': _text.Append("\\\\"); break;
                case '/': _text.Append(random.Next(4) == 0 ? "\\/" : "/"); break;
                case '\b': _text.Append("\\b"); break;
                case '\t': _text.Append("\\t"); break;
                case '\n': _text.Append("\\n"); break;
                case '\f': _text.Append("\\f"); break;
                case '\r': _text.Append("\\r"); break;
                case < ' ': _text.Append("\\u").Append(((int)c).ToString(hex, CultureInfo.InvariantCulture)); break;
                default: _text.Append(c); break;
            }
        }
    }

    /// <summary>Minimal JSON text of a string (escape only what RFC 8259 requires), or with every UTF-16 code unit as <c>\uXXXX</c>.</summary>
    private static string Quote(string value, bool everyCharacter)
    {
        var text = new StringBuilder("\"");
        foreach (var c in value)
        {
            if (everyCharacter || c < ' ' || c is '"' or '\\')
            {
                text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            }
            else
            {
                text.Append(c);
            }
        }

        return text.Append('"').ToString();
    }

    // ---- tools that hold state per thread (CsCheck runs iterations in parallel) --------------------------------------------------------------------------------------

    private sealed class Tools
    {
        public SchemaCatalogue Embedded { get; } = SchemaCatalogue.FromEmbedded(1);

        public SchemaCatalogue WithKinds { get; } = TestSupport.CatalogueWithTestKinds();

        public SchemaCatalogue WithLocation { get; } = SchemaCatalogue.FromEmbedded(1).Combine(SchemaCatalogue.FromDocuments([TimeFormTests.LocationKindSchema]));

        public ArrayOrderLocator EmbeddedDefinitions { get; }

        public ArrayOrderLocator EmbeddedManifest { get; }

        public ArrayOrderLocator KindDefinitions { get; }

        public ArrayOrderLocator LocationDefinitions { get; }

        public PackageCanonicaliser EmbeddedCanonicaliser { get; }

        public PackageCanonicaliser KindCanonicaliser { get; }

        public PackageCanonicaliser LocationCanonicaliser { get; }

        public ContentLoader KindLoaderRelease { get; } = TestSupport.LoaderWithTestKinds(ValidationProfile.Release);

        public ContentLoader KindLoaderDevelopment { get; } = TestSupport.LoaderWithTestKinds();

        public ContentValidator ScenarioValidator { get; } = FixtureValidation.Validator();

        public ContentValidator LocationValidator { get; }

        /// <summary>The loader of the Release profile with the civil-time rules, which owns the format check SFC-FILE-007 (the reference-layer rules of the Release profile reserve the namespace 'test').</summary>
        public ContentLoader LocationLoaderRelease { get; }

        public Tools()
        {
            LocationLoaderRelease = new ContentLoader(TestSupport.Engine(), new CorvusSchemaValidator(WithLocation), NodaTimeCivilTimeRules.Instance, profile: ValidationProfile.Release, catalogue: WithLocation);
            EmbeddedDefinitions = new SchemaOrder(Embedded).ForDefinitionFile(SchemaIds.Definitions);
            EmbeddedManifest = new SchemaOrder(Embedded).ForSchema(SchemaIds.Manifest);
            KindDefinitions = new SchemaOrder(WithKinds).ForDefinitionFile(SchemaIds.Definitions);
            LocationDefinitions = new SchemaOrder(WithLocation).ForDefinitionFile(SchemaIds.Definitions);
            EmbeddedCanonicaliser = new PackageCanonicaliser(TestSupport.EmbeddedValidator(), NodaTimeCivilTimeRules.Instance, Embedded);
            KindCanonicaliser = new PackageCanonicaliser(new CorvusSchemaValidator(WithKinds), NodaTimeCivilTimeRules.Instance, WithKinds);
            LocationCanonicaliser = new PackageCanonicaliser(new CorvusSchemaValidator(WithLocation), NodaTimeCivilTimeRules.Instance, WithLocation);
            LocationValidator = new ContentValidator(TestSupport.Engine(), new CorvusSchemaValidator(WithLocation), NodaTimeCivilTimeRules.Instance, ValidationProfile.Development, WithLocation);
        }
    }

    private static readonly ThreadLocal<Tools> Shared = new(() => new Tools());

    private static Tools Tool => Shared.Value!;

    private static InMemoryPackageSource Pack(CanonicalisationResult result)
    {
        var packed = new InMemoryPackageSource();
        foreach (var (path, bytes) in result.Files)
        {
            packed.Add(path, bytes);
        }

        return packed;
    }

    // ==== 1. generic JSON =============================================================================================================================================

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_generic_documents_round_trip_and_the_canonical_print_is_idempotent()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        Gen.Select(Tree(32, decimals: true), Gen.Int, (doc, seed) => (doc, seed)).Sample(
            t =>
            {
                var printed = CanonicalJsonPrinter.Print(t.doc);
                AssertCanonicalShape(printed);

                var parsed = ReadOk(printed);
                Assert.True(ContentJsonEquality.SemanticallyEqual(t.doc, parsed), "parse(print(d)) differs from d");
                Assert.True(printed.AsSpan().SequenceEqual(CanonicalJsonPrinter.Print(parsed)), "print(parse(print(d))) differs from print(d)");
                AssertMembersSorted(parsed);
                AssertTokensAreCanonical(t.doc, parsed);

                // The canonical print is a function of the meaning: another spelling of the same document prints to the same bytes.
                var untidy = new UntidyWriter(new Random(t.seed), _ => ArrayOrder.Ordered, spellZeros: false).WriteBytes(t.doc);
                var reread = ReadOk(untidy);
                Assert.True(ContentJsonEquality.SemanticallyEqual(t.doc, reread), "the untidy spelling changed the meaning");
                Assert.True(printed.AsSpan().SequenceEqual(CanonicalJsonPrinter.Print(reread)), "the untidy spelling prints differently");
            },
            iter: 500,
            print: t => Describe(t.doc));
    }

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_nesting_up_to_the_limit_and_the_size_limits_round_trip()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        Gen.Select(Gen.Int[1, ContentJsonLimits.Default.MaxDepth], Tree(0, decimals: true), (depth, leaf) => (depth, leaf)).Sample(
            t =>
            {
                var doc = Chain(t.depth, t.leaf);
                var printed = CanonicalJsonPrinter.Print(doc);
                var parsed = ReadOk(printed);
                Assert.True(ContentJsonEquality.SemanticallyEqual(doc, parsed));
                Assert.True(printed.AsSpan().SequenceEqual(CanonicalJsonPrinter.Print(parsed)));
            },
            iter: 100,
            print: t => $"depth {t.depth}");

        var limits = ContentJsonLimits.Default;
        var wide = A(Enumerable.Range(0, limits.MaxElementsPerArray).Select(i => I(i)));
        var members = O(Enumerable.Range(0, limits.MaxMembersPerObject).Select(i => ($"m{i:D4}", I(i))).ToArray());
        var longName = O((new string('å', limits.MaxPropertyNameLength), I(1)));
        foreach (var doc in new ContentJsonValue[] { wide, members, longName, Chain(limits.MaxDepth, S("x")) })
        {
            var printed = CanonicalJsonPrinter.Print(doc);
            Assert.True(printed.AsSpan().SequenceEqual(CanonicalJsonPrinter.Print(ReadOk(printed))));
        }
    }

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_decimals_drawn_as_mantissa_and_scale_print_in_the_shortest_exact_form()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        Gen.Select(Gen.Long[0, MaxInteger], Gen.Int[0, 9], Gen.Int[0, 9], Gen.Bool, (mantissa, scale, extraZeros, negative) => (mantissa, scale, extraZeros, negative)).Sample(
            t =>
            {
                // The value is mantissa / 10^scale. The spelling carries extra trailing zeros (up to nine fractional digits in all).
                var digits = t.mantissa.ToString(CultureInfo.InvariantCulture).PadLeft(t.scale + 1, '0');
                var whole = t.scale == 0 ? digits : digits[..^t.scale];
                var fraction = t.scale == 0 ? string.Empty : digits[^t.scale..];
                var spelled = fraction + new string('0', Math.Min(t.extraZeros, 9 - t.scale));
                var isZero = t.mantissa == 0;
                var sign = t.negative && !isZero ? "-" : string.Empty;
                var token = sign + whole + (spelled.Length > 0 ? "." + spelled : string.Empty);
                var trimmed = fraction.TrimEnd('0');
                var expected = sign + whole + (trimmed.Length > 0 ? "." + trimmed : string.Empty);

                var node = O(("a", Num(token)));
                var printed = CanonicalJsonPrinter.PrintToString(node);
                Assert.Equal("{\n  \"a\": " + expected + "\n}\n", printed);

                var back = (ContentJsonNumber)((ContentJsonObject)ReadOk(Utf8(printed))).Get("a")!;
                Assert.Equal(decimal.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture), back.AsDecimal());
                Assert.Equal(expected, back.Token);

                // A decimal built from its value prints the same text as the spelling with trailing zeros (the printer strips them itself, System.Decimal keeps its scale).
                var asDecimal = new decimal((int)(t.mantissa & 0xFFFFFFFF), (int)(t.mantissa >> 32), 0, t.negative && !isZero, (byte)t.scale);
                Assert.Equal(expected, ContentJsonNumber.FromDecimal(asDecimal).ToCanonicalText());
            },
            iter: 1000,
            print: t => $"mantissa {t.mantissa}, scale {t.scale}, extra zeros {t.extraZeros}, negative {t.negative}");
    }

    // ==== 2. schema-aware: a test kind with every array and number class ===========================================================================================

    private static List<TItem> Append<TItem>(List<TItem> list, TItem item) => [.. list, item];

    private static Gen<(string, ContentJsonValue)?> Optional(string name, Gen<ContentJsonValue> value) =>
        Gen.Select(Gen.Int[0, 3], value, (roll, v) => roll == 0 ? ((string, ContentJsonValue)?)null : (name, v));

    private static Gen<ContentJsonValue> DecimalWithin(int scale) =>
        Gen.Select(Gen.Long[0, 100_000], Gen.Int[0, 9].List[0, scale], Gen.Bool, (whole, digits, negative) => Num(Spell(whole, string.Concat(digits), negative)));

    private static Gen<ContentJsonValue> DistinctTexts(int max) =>
        NonEmptyText.List[0, max].Select(items => (ContentJsonValue)A(items.Distinct(StringComparer.Ordinal).Select(S)));

    private static Gen<ContentJsonValue> LinksGen =>
        Gen.Select(NonEmptyText, DecimalWithin(1), TextGen, Gen.Int[0, 2], (id, amount, note, shape) => (id, amount, note, shape)).List[0, 4].Select(items =>
            (ContentJsonValue)A(items.DistinctBy(i => i.id, StringComparer.Ordinal).Select(i => (ContentJsonValue)WithoutDuplicateNames(
            [
                ("id", S(i.id)),
                .. i.shape == 0 ? [] : new (string, ContentJsonValue)[] { ("amount", i.amount) },
                .. i.shape == 2 ? new (string, ContentJsonValue)[] { ("note", S(i.note)) } : [],
            ]))));

    private static Gen<ContentJsonObject> ObjectDefinition(int index)
    {
        var parts = new[]
        {
            Optional("weight", DecimalWithin(2)),
            Optional("precise", DecimalWithin(9)),
            Optional("count", Gen.Long[-1_000_000, 1_000_000].Select(v => I(v))),
            Optional("tags", DistinctTexts(6)),
            Optional("links", LinksGen),
            Optional("steps", TextValue.List[0, 5].Select(items => (ContentJsonValue)A(items))),
            Optional("unmarked", TextValue.List[0, 4].Select(items => (ContentJsonValue)A(items))),
            Optional("free", Tree(4, decimals: false)),
        };
        var all = Gen.Const(new List<(string, ContentJsonValue)>());
        foreach (var part in parts)
        {
            all = Gen.Select(all, part, (list, member) => member is { } m ? Append(list, m) : list);
        }

        return all.Select(members => O([("id", S($"test:obj/d{index}")), ("kind", S("object")), .. members]));
    }

    private static readonly Gen<List<ContentJsonObject>> ObjectDefinitionsGen = Gen.Int[1, 4].SelectMany(count =>
    {
        var all = Gen.Const(new List<ContentJsonObject>());
        for (var i = 0; i < count; i++)
        {
            all = Gen.Select(all, ObjectDefinition(i), (list, d) => Append(list, d));
        }

        return all;
    });

    private static (InMemoryPackageSource Source, string Text) ObjectPackage(string packageId, ContentJsonObject document, int seed, ArrayOrderLocator locator)
    {
        var text = new UntidyWriter(new Random(seed), locator, spellZeros: true).Write(document);
        return (new TestPackage(packageId).WithRawDefinitions(text).Build().Source, text);
    }

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_generated_definitions_of_a_kind_with_set_arrays_and_decimals_survive_canonicalisation()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        var setArraysMet = 0;
        Gen.Select(ObjectDefinitionsGen, Gen.Int, Gen.Int, (defs, seedA, seedB) => (defs, seedA, seedB)).Sample(
            t =>
            {
                var tools = Tool;
                var document = O(("definitions", A(t.defs)));
                var (source, _) = ObjectPackage("test:pkg/obj", document, t.seedA, tools.KindDefinitions);

                // The source is valid content (only the format warning of an untidy file is allowed).
                var before = tools.KindLoaderDevelopment.Load(source);
                Assert.DoesNotContain(before.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
                Assert.Equal(t.defs.Count, before.Package!.Definitions.Count);

                var result = tools.KindCanonicaliser.Canonicalise(source);
                Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
                var sourceRoot = ReadOk(source.ReadFile(DefinitionsFile, long.MaxValue));
                var canonicalBytes = result.Files[DefinitionsFile];
                var canonicalRoot = ReadOk(canonicalBytes);
                AssertCanonicalShape(canonicalBytes);

                // parse(print(d)) equals d (sets as sets, ordered arrays in order, decimals by value) and the original document is what was generated.
                Assert.True(SameMeaning(document, sourceRoot, tools.KindDefinitions), "the untidy spelling changed the meaning");
                Assert.True(SameMeaning(sourceRoot, canonicalRoot, tools.KindDefinitions), "canonicalisation changed the meaning");
                AssertTokensAreCanonical(sourceRoot, canonicalRoot);
                AssertMembersSorted(canonicalRoot);
                Interlocked.Add(ref setArraysMet, AssertSetsSorted(canonicalRoot, tools.KindDefinitions, []));

                // Integer fields never print as 1.0, decimal fields never keep trailing zeros.
                foreach (var definition in canonicalRoot is ContentJsonObject root ? root.GetArray("definitions")!.Items.Cast<ContentJsonObject>() : [])
                {
                    if (definition.Get("count") is ContentJsonNumber count)
                    {
                        Assert.True(count.IsIntegerToken, $"count printed as {count.Token}");
                    }
                }

                // print(parse(print(d))) equals print(d), and the loader of the Release profile (format check is an error there) accepts the package.
                var packed = Pack(result);
                var after = tools.KindLoaderRelease.Load(packed);
                Assert.Empty(after.Diagnostics);
                Assert.Equal(before.Package.Definitions.Select(d => d.Id.Value).Order(StringComparer.Ordinal), after.Package!.Definitions.Select(d => d.Id.Value).Order(StringComparer.Ordinal));
                var again = tools.KindCanonicaliser.Canonicalise(packed);
                Assert.True(again.Succeeded);
                Assert.Empty(again.ChangedPaths);

                // The canonical bytes are a function of the meaning, not of the spelling of the source.
                var (otherSource, _) = ObjectPackage("test:pkg/obj", document, t.seedB, tools.KindDefinitions);
                var other = tools.KindCanonicaliser.Canonicalise(otherSource);
                Assert.True(other.Succeeded);
                Assert.True(canonicalBytes.AsSpan().SequenceEqual(other.Files[DefinitionsFile]), "two spellings of one meaning canonicalise differently");
                Assert.True(result.Files[ManifestName].AsSpan().SequenceEqual(other.Files[ManifestName]));
            },
            iter: 300,
            print: t => Describe(O(("definitions", A(t.defs)))));
        Assert.True(setArraysMet > 0, "the generator never produced a set array with two elements");
    }

    // ==== decimals and integers: accepted exactly within the scale, never rounded =================================================================================

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_a_decimal_field_accepts_at_most_its_scale_in_fractional_digits_and_is_never_rounded_and_an_integer_field_never_takes_a_fraction()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        Gen.Select(Gen.Long[0, 1_000_000], Gen.Int[0, 9].List[0, 9], Gen.Bool, Gen.Int[0, 2], (whole, digits, negative, field) => (whole, digits, negative, field)).Sample(
            t =>
            {
                var scales = new[] { 2, 9, 0 };
                var names = new[] { "weight", "precise", "count" };
                var scale = scales[t.field];
                var fraction = string.Concat(t.digits);
                if (t.field == 2)
                {
                    fraction = fraction.Length == 0 ? "0" : fraction;
                }

                var token = Spell(t.whole, fraction, t.negative);
                var json = "{\"definitions\":[{\"id\":\"test:obj/d0\",\"kind\":\"object\",\"" + names[t.field] + "\":" + token + "}]}";
                var source = new TestPackage("test:pkg/obj").WithRawDefinitions(json).Build().Source;
                var result = Tool.KindCanonicaliser.Canonicalise(source);

                // Contracts 5.1 rule 1: trailing zeros do not count, so a decimal field takes any spelling whose significant fractional digits fit the scale. An integer field takes no fraction at all.
                var accepted = t.field == 2 ? fraction.Length == 0 : fraction.TrimEnd('0').Length <= scale;
                if (accepted)
                {
                    Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
                    var value = ((ContentJsonObject)((ContentJsonArray)((ContentJsonObject)ReadOk(result.Files[DefinitionsFile])).Get("definitions")!).Items[0]).Get(names[t.field]) as ContentJsonNumber;
                    Assert.NotNull(value);
                    Assert.Equal(Oracle(token), value.Token);
                }
                else
                {
                    // More significant fractional digits than the scale, and any fraction (also 1.0) in an integer field, is rejected as SFC-SCHEMA-010 and nothing is produced.
                    Assert.False(result.Succeeded);
                    Assert.Empty(result.Files);
                    var finding = Assert.Single(result.Diagnostics);
                    Assert.Equal(DiagnosticCodes.SchemaNumberForm, finding.Code);
                    Assert.Equal("/definitions/0/" + names[t.field], finding.Subject.Pointer);
                }
            },
            iter: 600,
            print: t => $"field {t.field}, whole {t.whole}, digits {string.Concat(t.digits)}, negative {t.negative}");
    }

    /// <summary>
    /// **Validates: Requirements R18.5**
    /// A value of scale at most s with any number of extra trailing zeros (within the nine-digit token limit) is accepted and prints canonically, equal to its short form. A value whose
    /// scale is above s after trimming is rejected without rounding, however many zeros follow it.
    /// </summary>
    [Fact]
    public void Property_4_trailing_zeros_that_do_not_raise_the_effective_scale_are_equal_to_the_short_form_and_digits_beyond_the_scale_are_rejected_without_rounding()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        var scales = new[] { 2, 9, 1 };
        var names = new[] { "weight", "precise", "amount" };
        Gen.Select(Gen.Long[0, 1_000_000], Gen.Int[0, 2], Gen.Bool, Gen.Int[0, 9], Gen.Int[0, 9], Gen.Long[0, 999_999_999], (whole, field, negative, significant, zeros, mantissa) => (whole, field, negative, significant, zeros, mantissa)).Sample(
            t =>
            {
                var scale = scales[t.field];
                // A fraction of at most `significant` digits that ends in a non-zero digit (or no fraction), followed by `zeros` zeros, nine digits in all at most.
                var body = t.significant == 0 ? string.Empty : (t.mantissa % (long)Math.Pow(10, t.significant)).ToString(CultureInfo.InvariantCulture).PadLeft(t.significant, '0').TrimEnd('0');
                if (t.significant > 0 && body.Length == 0)
                {
                    body = "7";
                }

                var fraction = body + new string('0', Math.Min(t.zeros, 9 - body.Length));
                var token = Spell(t.whole, fraction, t.negative);
                var member = t.field == 2 ? "\"links\":[{\"id\":\"x\",\"amount\":" + token + "}]" : "\"" + names[t.field] + "\":" + token;
                var json = "{\"definitions\":[{\"id\":\"test:obj/d0\",\"kind\":\"object\"," + member + "}]}";
                var result = Tool.KindCanonicaliser.Canonicalise(new TestPackage("test:pkg/obj").WithRawDefinitions(json).Build().Source);

                if (body.Length <= scale)
                {
                    Assert.True(result.Succeeded, $"{token} (scale {scale}): " + string.Join("; ", result.Diagnostics.Select(d => d.Message)));
                    var definition = (ContentJsonObject)((ContentJsonArray)((ContentJsonObject)ReadOk(result.Files[DefinitionsFile])).Get("definitions")!).Items[0];
                    var printed = t.field == 2
                        ? (ContentJsonNumber)((ContentJsonObject)((ContentJsonArray)definition.Get("links")!).Items[0]).Get("amount")!
                        : (ContentJsonNumber)definition.Get(names[t.field])!;
                    Assert.Equal(Oracle(token), printed.Token);
                    Assert.Equal(Oracle(Spell(t.whole, body, t.negative)), printed.Token);
                }
                else
                {
                    Assert.False(result.Succeeded);
                    Assert.Empty(result.Files);
                    var finding = Assert.Single(result.Diagnostics);
                    Assert.Equal(DiagnosticCodes.SchemaNumberForm, finding.Code);
                    Assert.Contains("never rounded", finding.Message, StringComparison.Ordinal);
                }
            },
            iter: 800,
            print: t => $"field {t.field}, whole {t.whole}, significant {t.significant}, zeros {t.zeros}, mantissa {t.mantissa}");
    }
    // ==== 3. production kinds: person, case_relevance, narrative_entry, proposition, attribute_vocabulary =======================================================

    private const string VocabularyFile = "appearance/definitions/vocabulary.json";
    private const string PeopleFile = "town/definitions/people.json";
    private const string NarrativeFile = "case/definitions/narrative.json";
    private static readonly string[] DefinitionFiles =
        [VocabularyFile, PeopleFile, "case/definitions/mystery.json", NarrativeFile, "case/definitions/relevance.json", "case/protected/truth.json"];

    private static readonly string[] ExtraWords =
        ["blågrå", "hasselnöt", "mörkbrun", "rödhårig", "kastanj", "ljusbrun", "gråsprängd", "vågigt", "lockigt", "flätor", "tofs", "ståndare", "åäö", "slät", "mullvadsgrå", "ärtgrön"];

    private static IEnumerable<ContentJsonValue> WordsWith(string[] baseWords, int mask) =>
        baseWords.Concat(ExtraWords.Where((_, i) => (mask & (1 << i)) != 0)).Select(S);

    /// <summary>A vocabulary that is a superset of the one the graph generator draws values from, with the ranges widened, so persons stay valid.</summary>
    private static readonly Gen<ContentJsonObject> VocabularyGen = Gen.Select(
        Gen.Select(Gen.Int[0, 0xFFFF], Gen.Int[0, 0xFFFF], Gen.Int[0, 0xFFFF], (e, h, s) => (e, h, s)),
        Gen.Select(Gen.Int[0, 140], Gen.Int[210, 300], Gen.Int[0, 40], Gen.Int[160, 400], Gen.Int[10, 30], Gen.Int[50, 99], (hMin, hMax, wMin, wMax, sMin, sMax) => (hMin, hMax, wMin, wMax, sMin, sMax)),
        (words, ranges) => O(
            ("id", S("test:catalogue/appearance")),
            ("kind", S("attribute_vocabulary")),
            ("eye_colours", A(WordsWith(["blå", "brun", "grön"], words.e))),
            ("hair_colours", A(WordsWith(["blond", "brun", "grå", "svart"], words.h))),
            ("hairstyles", A(WordsWith(["kal", "kort", "långt"], words.s))),
            ("height_cm", O(("min", I(ranges.hMin)), ("max", I(ranges.hMax)))),
            ("weight_kg", O(("min", I(ranges.wMin)), ("max", I(ranges.wMax)))),
            ("shoe_size", O(("min", I(ranges.sMin)), ("max", I(ranges.sMax)), ("step", Num("0.5"))))));

    /// <summary>Extra public propositions and narrative entries with <c>asserts</c> (a set of objects by <c>proposition</c>) in the mystery package.</summary>
    private static readonly Gen<List<ContentJsonObject>> NarrativeExtrasGen = Gen.Int[0, 4].SelectMany(propositionCount =>
        Gen.Select(
            TextGen.List[propositionCount, propositionCount],
            Gen.Select(Gen.Int[0, 15], Gen.Int[0, 15], Gen.Bool, Gen.Bool, (picks, polarities, bertil, withNote) => (picks, polarities, bertil, withNote)).List[0, 3],
            (notes, entries) =>
            {
                var result = new List<ContentJsonObject>();
                for (var p = 0; p < propositionCount; p++)
                {
                    result.Add(O([("id", S($"test:prop/extra-{p}")), ("kind", S("proposition")), ("visibility", S("public")), .. notes[p].Length > 0 ? new (string, ContentJsonValue)[] { ("note", S(notes[p])) } : []]));
                }

                if (propositionCount > 0)
                {
                    // Since task 2.16 the validator checks R9.10 on content, so the generated beliefs have to be consistent: a belief is only asserted when the person
                    // holds it (one information entry per person and proposition, with a polarity that depends on the pair only), and an entry without assertions is
                    // a withholding, because a disclosing entry without content is inconsistent. The syntax coverage (empty and non-empty sets of objects) is unchanged.
                    var held = new HashSet<(bool Bertil, int Proposition)>();
                    for (var e = 0; e < entries.Count; e++)
                    {
                        var chosen = Enumerable.Range(0, propositionCount).Where(p => (entries[e].picks & (1 << p)) != 0).ToList();
                        var topic = chosen.Count > 0 ? chosen[0] : 0;
                        var person = entries[e].bertil ? "test:person/bertil" : "test:person/anna";
                        string PolarityOf(int p) => (p + (entries[e].bertil ? 1 : 0)) % 2 == 0 ? "affirms" : "denies";
                        foreach (var p in chosen.Where(p => held.Add((entries[e].bertil, p))))
                        {
                            result.Add(O(
                                ("id", S($"test:info/extra-{(entries[e].bertil ? "bertil" : "anna")}-{p}")),
                                ("kind", S("information_entry")),
                                ("person", S(person)),
                                ("proposition", S($"test:prop/extra-{p}")),
                                ("polarity", S(PolarityOf(p))),
                                ("state", S("belief")),
                                ("source", S("communication"))));
                        }

                        result.Add(O(
                            ("id", S($"test:pni/extra-{e}")),
                            ("kind", S("narrative_entry")),
                            ("person", S(person)),
                            ("topic", S($"test:prop/extra-{topic}")),
                            ("mode", S(chosen.Count > 0 ? "belief" : "omission")),
                            ("permission", S(chosen.Count > 0 ? "disclose" : "withhold")),
                            ("authorship", S("authored_by_mystery")),
                            ("asserts", A(chosen.Select(p => (ContentJsonValue)O(("proposition", S($"test:prop/extra-{p}")), ("polarity", S(PolarityOf(p)))))))));
                    }
                }

                return result;
            }));

    private sealed record Case(ReferenceIdentityPermissionPropertyTests.Graph Graph, ContentJsonObject Vocabulary, List<ContentJsonObject> Extras, int Defect, int SeedA, int SeedB);

    private static readonly Gen<Case> CaseGen = Gen.Select(
        ReferenceIdentityPermissionPropertyTests.GraphGen, VocabularyGen, NarrativeExtrasGen, Gen.Int[0, 5], Gen.Int, Gen.Int,
        (graph, vocabulary, extras, defect, seedA, seedB) => new Case(graph, vocabulary, extras, defect, seedA, seedB));

    private static string DescribeCase(Case c) =>
        ReferenceIdentityPermissionPropertyTests.Describe(c.Graph) + Describe(c.Vocabulary) + string.Concat(c.Extras.Select(Describe)) + $"defect {c.Defect}, seeds {c.SeedA} {c.SeedB}";

    private static readonly string[] DefectNames = ["none", "none", "none", "dangling template", "missing person", "wrong kind topic"];

    /// <summary>The rendered graph plus vocabulary, extras and an optional defect, with every definition file rewritten in an untidy spelling.</summary>
    private static InMemoryPackageSource BuildUntidy(Case c, int seed, ArrayOrderLocator locator)
    {
        var set = ReferenceIdentityPermissionPropertyTests.Render(c.Graph);
        set.Write(VocabularyFile, Describe(O(("definitions", A([c.Vocabulary])))));
        foreach (var extra in c.Extras)
        {
            set.AddDefinition(NarrativeFile, Describe(extra));
        }

        switch (c.Defect)
        {
            case 3:
                set.EditDefinition(PeopleFile, "test:person/gen-0", d => d["template"] = "test:template/missing");
                break;
            case 4:
                set.AddDefinition(NarrativeFile, """{"id":"test:pni/defect","kind":"narrative_entry","person":"test:person/nobody","topic":"test:prop/anna-was-home","mode":"omission","permission":"withhold","authorship":"authored_by_mystery"}""");
                break;
            case 5:
                set.AddDefinition(NarrativeFile, """{"id":"test:pni/defect","kind":"narrative_entry","person":"test:person/anna","topic":"test:person/bertil","mode":"omission","permission":"withhold","authorship":"authored_by_mystery"}""");
                break;
        }

        var random = new Random(seed);
        foreach (var file in DefinitionFiles)
        {
            var root = ReadOk(Utf8(set.Text(file)));
            set.Write(file, new UntidyWriter(random, locator, spellZeros: true).Write(root));
        }

        return set.Build();
    }

    private static List<string> Fingerprint(ContentValidationResult result) =>
        result.Diagnostics
            .Where(d => d.Code != DiagnosticCodes.FileNotCanonical)
            .Select(d => $"{d.Code}|{d.Severity}|{d.Subject.PackageId}|{d.Subject.File}|{d.Subject.EntityId}")
            .Order(StringComparer.Ordinal)
            .ToList();

    private static List<string> PackageDirectories(InMemoryPackageSource root) =>
        root.ListFiles().Where(e => e.Path.EndsWith("/" + ManifestName, StringComparison.Ordinal)).Select(e => e.Path[..^(ManifestName.Length + 1)]).Order(StringComparer.Ordinal).ToList();

    private static InMemoryPackageSource CanonicaliseRoot(InMemoryPackageSource root, PackageCanonicaliser canonicaliser)
    {
        var output = new InMemoryPackageSource();
        foreach (var directory in PackageDirectories(root))
        {
            var result = canonicaliser.Canonicalise(new SubTreePackageSource(root, directory));
            Assert.True(result.Succeeded, directory + ": " + string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Message)));
            foreach (var (path, bytes) in result.Files)
            {
                output.Add(directory + "/" + path, bytes);
            }
        }

        return output;
    }

    private static ContentJsonObject Without(ContentJsonObject value, string member) =>
        new(value.Members.Where(m => m.Key != member));

    private static readonly ConcurrentDictionary<string, int> KnownFormsSeen = new();

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_generated_production_definitions_keep_their_meaning_and_their_diagnostics_through_canonicalisation()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        var setArraysMet = 0;
        var defectsSeen = 0;
        CaseGen.Sample(
            c =>
            {
                var tools = Tool;
                var source = BuildUntidy(c, c.SeedA, tools.EmbeddedDefinitions);
                var before = tools.ScenarioValidator.ValidateContentRoot(source);
                var beforeErrors = FixtureValidation.Errors(before);
                if (c.Defect < 3)
                {
                    // The generated content is valid, so the property is about valid definitions (Property 3 covers the defects).
                    Assert.True(beforeErrors.Count == 0, "Unexpected errors: " + string.Join(" | ", beforeErrors.Select(d => $"{d.Code} {d.Subject.EntityId}: {d.Message}")));
                }
                else
                {
                    Assert.NotEmpty(beforeErrors);
                    Interlocked.Increment(ref defectsSeen);
                }

                var canonical = CanonicaliseRoot(source, tools.EmbeddedCanonicaliser);

                // Meaning: every definition file and every manifest (except the recomputed integrity) means the same as before.
                foreach (var entry in source.ListFiles().Where(e => e.Path.EndsWith(".json", StringComparison.Ordinal)))
                {
                    var left = ReadOk(source.ReadFile(entry.Path, long.MaxValue));
                    var right = ReadOk(canonical.ReadFile(entry.Path, long.MaxValue));
                    var isManifest = entry.Path.EndsWith("/" + ManifestName, StringComparison.Ordinal);
                    var locator = isManifest ? tools.EmbeddedManifest : tools.EmbeddedDefinitions;
                    Assert.True(
                        isManifest ? SameMeaning(Without((ContentJsonObject)left, "integrity"), Without((ContentJsonObject)right, "integrity"), locator) : SameMeaning(left, right, locator),
                        entry.Path + " changed its meaning");
                    if (!isManifest)
                    {
                        AssertTokensAreCanonical(left, right);
                        AssertMembersSorted(right);
                        Interlocked.Add(ref setArraysMet, AssertSetsSorted(right, locator, []));
                        CountKnownForms(right);
                    }
                }

                // Diagnostics: the same codes on the same definitions, apart from the format warning, which is gone.
                var after = tools.ScenarioValidator.ValidateContentRoot(canonical);
                Assert.Equal(Fingerprint(before), Fingerprint(after));
                Assert.DoesNotContain(after.Diagnostics, d => d.Code == DiagnosticCodes.FileNotCanonical);
                Assert.Equal(before.Candidates.SelectMany(p => p.Definitions).Count(), after.Candidates.SelectMany(p => p.Definitions).Count());

                // Idempotence: canonicalising canonical content changes nothing, byte for byte (manifests with integrity and digest included).
                foreach (var directory in PackageDirectories(canonical))
                {
                    var again = tools.EmbeddedCanonicaliser.Canonicalise(new SubTreePackageSource(canonical, directory));
                    Assert.True(again.Succeeded);
                    Assert.Empty(again.ChangedPaths);
                }

                // Function of the meaning: another spelling of every file and of every manifest gives the same canonical package.
                var otherSource = BuildUntidy(c, c.SeedB, tools.EmbeddedDefinitions);
                foreach (var directory in PackageDirectories(otherSource))
                {
                    var path = directory + "/" + ManifestName;
                    var manifest = ReadOk(otherSource.ReadFile(path, long.MaxValue));
                    otherSource.Add(path, new UntidyWriter(new Random(c.SeedB), tools.EmbeddedManifest, spellZeros: false).WriteBytes(manifest));
                }

                var otherCanonical = CanonicaliseRoot(otherSource, tools.EmbeddedCanonicaliser);
                Assert.Equal(canonical.ListFiles().Select(e => e.Path), otherCanonical.ListFiles().Select(e => e.Path));
                foreach (var entry in canonical.ListFiles())
                {
                    Assert.True(canonical.ReadFile(entry.Path, long.MaxValue).AsSpan().SequenceEqual(otherCanonical.ReadFile(entry.Path, long.MaxValue)), entry.Path + " differs between two spellings");
                }
            },
            iter: 150,
            print: DescribeCase);

        Assert.True(setArraysMet > 0, "no set array with two elements was generated");
        Assert.True(defectsSeen > 0, "no defect was injected");
        Assert.Equal(["absent", "around", "between", "described", "known", "unknown"], KnownFormsSeen.Keys.Order(StringComparer.Ordinal));
    }

    private static void CountKnownForms(ContentJsonValue root)
    {
        if (root is not ContentJsonObject { } envelope || envelope.GetArray("definitions") is not { } definitions)
        {
            return;
        }

        foreach (var definition in definitions.Items.OfType<ContentJsonObject>().Where(d => d.GetString("kind") == "person"))
        {
            foreach (var slot in definition.GetObject("attributes")?.Members.Select(m => m.Value).OfType<ContentJsonObject>() ?? [])
            {
                KnownFormsSeen.AddOrUpdate(slot.Members.Single().Key, 1, (_, n) => n + 1);
            }
        }
    }

    // ==== 4. the defs forms time_value, time_bound, interval and text_ref (test kind: no production kind carries them yet) ======================================

    private static readonly int LastDayNumber = new DateOnly(2199, 12, 31).DayNumber;

    private static readonly Gen<DateOnly> DateGen = Gen.Int[0, LastDayNumber].Select(DateOnly.FromDayNumber);

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Instants in winter (+01:00), summer (+02:00) or UTC (Z), away from the changes of offset, with a pair of them ordered inside one block.</summary>
    private static readonly Gen<(string From, string To)> InstantPairGen = Gen.Select(
        Gen.Int[0, 2], Gen.Int[1990, 2100], Gen.Int[0, (20 * 86_400) + 86_399], Gen.Int[1, 28 * 86_400], Gen.OneOf("", ".5", ".25", ".123", ".000"), Gen.OneOf("", ".5", ".999"),
        (block, year, start, delta, fraction1, fraction2) =>
        {
            var origin = new DateTime(year, block == 1 ? 6 : 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
            var suffix = block switch { 0 => "+01:00", 1 => "+02:00", _ => "Z" };
            string Format(int seconds, string fraction) => origin.AddSeconds(seconds).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + fraction + suffix;
            return (Format(start, fraction1), Format(start + delta, fraction2));
        });

    private static readonly Gen<string> InstantGen = InstantPairGen.Select(p => p.From);

    private static readonly Gen<ContentJsonValue> TimeValueGen = Gen.OneOf(
        InstantGen.Select(i => (ContentJsonValue)O(("exact", S(i)))),
        DateGen.Select(d => (ContentJsonValue)O(("date", S(Day(d))))),
        DateGen.Select(d => (ContentJsonValue)O(("month", S(d.ToString("yyyy-MM", CultureInfo.InvariantCulture))))),
        DateGen.Select(d => (ContentJsonValue)O(("year", S(d.Year.ToString("D4", CultureInfo.InvariantCulture))))),
        Gen.Select(InstantGen, Gen.Int[1, 1440], (center, tolerance) => (ContentJsonValue)O(("approx", O(("center", S(center)), ("tolerance_minutes", I(tolerance)))))),
        InstantPairGen.Select(p => (ContentJsonValue)O(("between", A([S(p.From), S(p.To)])))));

    private static readonly Gen<ContentJsonValue> TimeBoundGen = Gen.OneOf(DateGen.Select(d => S(Day(d))), InstantGen.Select(S));

    private static readonly Gen<ContentJsonValue> IntervalGen = Gen.OneOf(
        Gen.Select(Gen.Int[0, LastDayNumber - 1], Gen.Int[1, 5000], (a, span) => (ContentJsonValue)O(("from", S(Day(DateOnly.FromDayNumber(a)))), ("to", S(Day(DateOnly.FromDayNumber(Math.Min(a + span, LastDayNumber))))))),
        InstantPairGen.Select(p => (ContentJsonValue)O(("from", S(p.From)), ("to", S(p.To)))),
        TimeBoundGen.Select(b => (ContentJsonValue)O(("from", b))),
        TimeBoundGen.Select(b => (ContentJsonValue)O(("to", b))));

    private static readonly Gen<ContentJsonValue> TextRefGen = Gen.OneOf(
        TextGen.Select(S),
        Gen.Const((ContentJsonValue)O(("resource", S("resources/history.txt")))));

    private static Gen<ContentJsonObject> LocationDefinition(int index)
    {
        var parts = new[] { Optional("when", TimeValueGen), Optional("bound", TimeBoundGen), Optional("span", IntervalGen), Optional("text", TextRefGen) };
        var all = Gen.Const(new List<(string, ContentJsonValue)>());
        foreach (var part in parts)
        {
            all = Gen.Select(all, part, (list, member) => member is { } m ? Append(list, m) : list);
        }

        return all.Select(members => O([("id", S($"test:location/l{index}")), ("kind", S("location")), .. members]));
    }

    private static readonly Gen<List<ContentJsonObject>> LocationsGen = Gen.Int[1, 4].SelectMany(count =>
    {
        var all = Gen.Const(new List<ContentJsonObject>());
        for (var i = 0; i < count; i++)
        {
            all = Gen.Select(all, LocationDefinition(i), (list, d) => Append(list, d));
        }

        return all;
    });

    private static readonly Regex InstantShape = new(@"^\d{4}-\d{2}-\d{2}T", RegexOptions.CultureInvariant);

    /// <summary>Time strings are equal when they are the same text or the same instant (contracts 5.4: time values compare by kind and instant).</summary>
    private static bool SameTimeString(string left, string right)
    {
        if (string.Equals(left, right, StringComparison.Ordinal))
        {
            return true;
        }

        if (!InstantShape.IsMatch(left) || !InstantShape.IsMatch(right))
        {
            return false;
        }

        var a = InstantParser.Parse(left, NodaTimeCivilTimeRules.Instance);
        var b = InstantParser.Parse(right, NodaTimeCivilTimeRules.Instance);
        return a.Succeeded && b.Succeeded && a.Instant == b.Instant;
    }

    private static InMemoryPackageSource LocationPackage(ContentJsonObject document, int seed, ArrayOrderLocator locator) =>
        new TestPackage("test:pkg/places").Resource("resources/history.txt", "Torget.\n")
            .WithRawDefinitions(new UntidyWriter(new Random(seed), locator, spellZeros: false).Write(document)).Build().Source;

    private static readonly ConcurrentDictionary<string, int> TimeFormsSeen = new();

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_time_values_bounds_intervals_and_text_references_keep_their_meaning_through_canonicalisation()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        Gen.Select(LocationsGen, Gen.Int, Gen.Int, (defs, seedA, seedB) => (defs, seedA, seedB)).Sample(
            t =>
            {
                var tools = Tool;
                var document = O(("definitions", A(t.defs)));
                var source = LocationPackage(document, t.seedA, tools.LocationDefinitions);

                // Valid forms: no error before (instants have an offset in force, intervals are ordered, the resource exists).
                var before = tools.LocationValidator.Validate([source]);
                Assert.True(FixtureValidation.Errors(before).Count == 0, string.Join(" | ", FixtureValidation.Errors(before).Select(d => d.Code + " " + d.Message)));

                var result = tools.LocationCanonicaliser.Canonicalise(source);
                Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
                var left = ReadOk(source.ReadFile(DefinitionsFile, long.MaxValue));
                var right = ReadOk(result.Files[DefinitionsFile]);
                Assert.True(SameMeaning(left, right, tools.LocationDefinitions, SameTimeString), "canonicalisation changed the meaning of a time or text form");
                AssertTokensAreCanonical(left, right);
                AssertMembersSorted(right);

                // The canonical package is valid, has no format finding, and canonicalising it again changes nothing.
                var packed = Pack(result);
                var after = tools.LocationValidator.Validate([packed]);
                Assert.DoesNotContain(after.Diagnostics, d => d.Severity == DiagnosticSeverity.Error || d.Code == DiagnosticCodes.FileNotCanonical);
                Assert.Equal(Fingerprint(before), Fingerprint(after));
                var again = tools.LocationCanonicaliser.Canonicalise(packed);
                Assert.True(again.Succeeded);
                Assert.Empty(again.ChangedPaths);

                var other = tools.LocationCanonicaliser.Canonicalise(LocationPackage(document, t.seedB, tools.LocationDefinitions));
                Assert.True(other.Succeeded);
                Assert.True(result.Files[DefinitionsFile].AsSpan().SequenceEqual(other.Files[DefinitionsFile]));

                foreach (var definition in ((ContentJsonObject)right).GetArray("definitions")!.Items.Cast<ContentJsonObject>())
                {
                    foreach (var tag in definition.GetObject("when")?.Members.Select(m => m.Key) ?? [])
                    {
                        TimeFormsSeen.AddOrUpdate("when." + tag, 1, (_, n) => n + 1);
                    }

                    foreach (var name in new[] { "bound", "span", "text" }.Where(n => definition.Get(n) is not null))
                    {
                        TimeFormsSeen.AddOrUpdate(name + (definition.Get(name) is ContentJsonObject o ? "." + string.Join("+", o.Members.Select(m => m.Key).Order(StringComparer.Ordinal)) : ".string"), 1, (_, n) => n + 1);
                    }
                }
            },
            iter: 300,
            print: t => Describe(O(("definitions", A(t.defs)))));

        Assert.Equal(
            ["bound.string", "span.from", "span.from+to", "span.to", "text.resource", "text.string", "when.approx", "when.between", "when.date", "when.exact", "when.month", "when.year"],
            TimeFormsSeen.Keys.Order(StringComparer.Ordinal));
    }

    // ==== 4b. exact times: the canonical print (task 2.14, contracts 5.2 rule 7 and 7.4, Owner decision 2026-12-29) ============================================

    private sealed record ExactDef(string Form, long A, long B);

    private static readonly string[] ExactForms = ["exact", "approx", "between", "span", "spanFrom", "spanTo", "bound", "dateOnly", "dayBound"];

    /// <summary>Two instants in strictly increasing order inside the playable range (an interval and <c>between</c> need <c>from &lt; to</c>).</summary>
    private static (long A, long B) Ordered(long a, long b) =>
        a == b ? (b < StockholmOracle.PlayableEnd ? (a, b + 1) : (a - 1, b)) : a < b ? (a, b) : (b, a);

    private static readonly Gen<ExactDef> ExactDefGen = Gen.Select(Gen.OneOf(ExactForms), StockholmOracle.InstantGen, StockholmOracle.InstantGen, (form, first, second) =>
    {
        var (a, b) = Ordered(first, second);
        return new ExactDef(form, a, b);
    });

    /// <summary>One <c>location</c> definition per generated form. Its <c>text</c> is a string that merely looks like an exact time and must never be changed.</summary>
    private static ContentJsonObject ExactLocation(int index, ExactDef def, Func<long, string> spell)
    {
        var members = new List<(string, ContentJsonValue)> { ("id", S($"test:location/l{index}")), ("kind", S("location")), ("text", S(LooksLikeATime)) };
        switch (def.Form)
        {
            case "exact": members.Add(("when", O(("exact", S(spell(def.A)))))); break;
            case "approx": members.Add(("when", O(("approx", O(("center", S(spell(def.A))), ("tolerance_minutes", I(30))))))); break;
            case "between": members.Add(("when", O(("between", A([S(spell(def.A)), S(spell(def.B))]))))); break;
            case "span": members.Add(("span", O(("from", S(spell(def.A))), ("to", S(spell(def.B)))))); break;
            case "spanFrom": members.Add(("span", O(("from", S(spell(def.A)))))); break;
            case "spanTo": members.Add(("span", O(("to", S(spell(def.A)))))); break;
            case "bound": members.Add(("bound", S(spell(def.A)))); break;
            case "dateOnly": members.Add(("when", O(("date", S("2031-03-14"))))); break;
            case "dayBound": members.Add(("bound", S("2031-03-14"))); break;
            default: throw new InvalidOperationException(def.Form);
        }

        return O([.. members]);
    }

    private const string LooksLikeATime = "2031-03-14T08:30:00Z";

    private static ContentJsonObject ExactDocument(IReadOnlyList<ExactDef> defs, Func<long, string> spell) =>
        O(("definitions", A(defs.Select((d, i) => (ContentJsonValue)ExactLocation(i, d, spell)))));

    private static InMemoryPackageSource RawPackage(string definitions) =>
        new TestPackage("test:pkg/places").Resource("resources/history.txt", "Torget.\n").WithRawDefinitions(definitions).Build().Source;

    private static readonly ConcurrentDictionary<string, int> ExactSeen = new();

    private static string Describe(IReadOnlyList<ExactDef> defs) =>
        string.Join("; ", defs.Select(d => $"{d.Form} A={d.A} ({StockholmOracle.Canonical(d.A)}) B={d.B} ({StockholmOracle.Canonical(d.B)})"));

    /// <summary>
    /// **Validates: Requirements R18.5**
    /// The canonical print of exact times (contracts 7.4). Equivalent valid spellings of the same instants (<c>Z</c>, the Stockholm offset, a fraction of one to three digits) print
    /// to byte-identical files whose exact times are the canonical Stockholm local time with the offset in force. The expected strings come from an independent oracle of the
    /// pinned Stockholm-2 rules (<see cref="StockholmOracle"/>). Text that looks like a timestamp, the date forms and the tolerance are untouched. The canonical package
    /// round-trips by instant and by bytes, passes the Release format check, and the same file written with <c>Z</c> is SFC-FILE-007 in Release.
    /// </summary>
    [Fact]
    public void Property_4_equivalent_spellings_of_exact_times_print_to_byte_identical_canonical_files()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        Gen.Select(ExactDefGen.List[1, 4], Gen.Int, Gen.Int, Gen.Int, (defs, seedZ, seedO, seedLayout) => (defs, seedZ, seedO, seedLayout)).Sample(
            t =>
            {
                var tools = Tool;
                var zulu = new Random(t.seedZ);
                var offset = new Random(t.seedO);
                var canonicalDocument = ExactDocument(t.defs, StockholmOracle.Canonical);
                var expected = CanonicalJsonPrinter.Print(canonicalDocument, tools.LocationDefinitions);
                var spelled = new[]
                {
                    ExactDocument(t.defs, ms => StockholmOracle.Spell(ms, 1, zulu)),
                    ExactDocument(t.defs, ms => StockholmOracle.Spell(ms, 2, offset)),
                    canonicalDocument,
                };

                byte[]? manifest = null;
                foreach (var document in spelled)
                {
                    var source = LocationPackage(document, t.seedLayout, tools.LocationDefinitions);
                    var before = tools.LocationValidator.Validate([source]);
                    Assert.True(FixtureValidation.Errors(before).Count == 0, string.Join(" | ", FixtureValidation.Errors(before).Select(d => d.Code + " " + d.Message)));

                    var result = tools.LocationCanonicaliser.Canonicalise(source);
                    Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Message)));

                    // Byte-identical to the oracle, and no exact time is written with Z.
                    Assert.True(expected.AsSpan().SequenceEqual(result.Files[DefinitionsFile]), "the canonical bytes differ from the oracle: " + Encoding.UTF8.GetString(result.Files[DefinitionsFile]));
                    var zuluStrings = Regex.Matches(Encoding.UTF8.GetString(result.Files[DefinitionsFile]), "\"\\d{4}-\\d\\d-\\d\\dT[^\"]*Z\"").Select(m => m.Value).Where(v => v != "\"" + LooksLikeATime + "\"");
                    Assert.Empty(zuluStrings);
                    manifest ??= result.Files[ManifestName];
                    Assert.True(manifest.AsSpan().SequenceEqual(result.Files[ManifestName]), "the manifest (integrity data) depends on the spelling");

                    // Round trip by instant and by bytes.
                    var canonical = ReadOk(result.Files[DefinitionsFile]);
                    Assert.True(SameMeaning(ReadOk(source.ReadFile(DefinitionsFile, long.MaxValue)), canonical, tools.LocationDefinitions, SameTimeString), "canonicalisation changed an instant");

                    // Owner decision 6: an approximate time stays approximate. Only its centre string changes; the form, the tolerance token, the precision and the possible range do not.
                    var authoredItems = ((ContentJsonObject)ReadOk(source.ReadFile(DefinitionsFile, long.MaxValue))).GetArray("definitions")!.Items;
                    var canonicalItems = ((ContentJsonObject)canonical).GetArray("definitions")!.Items;
                    for (var i = 0; i < authoredItems.Count; i++)
                    {
                        var authoredMeaning = ExactTimeCanonicalisationTests.ApproximateMeaning((ContentJsonObject)authoredItems[i]);
                        var canonicalMeaning = ExactTimeCanonicalisationTests.ApproximateMeaning((ContentJsonObject)canonicalItems.Single(d => ((ContentJsonObject)d).GetString("id") == ((ContentJsonObject)authoredItems[i]).GetString("id")));
                        Assert.Equal(authoredMeaning is null, canonicalMeaning is null);
                        if (authoredMeaning is { } a && canonicalMeaning is { } c)
                        {
                            Assert.Equal(TimePrecision.Approximate, a.Precision);
                            Assert.Equal(TimePrecision.Approximate, c.Precision);
                            Assert.Equal(a.FormMembers.Order(StringComparer.Ordinal), c.FormMembers.Order(StringComparer.Ordinal)); // member order is layout, the members are the meaning
                            Assert.Equal(a.ApproxMembers.Order(StringComparer.Ordinal), c.ApproxMembers.Order(StringComparer.Ordinal));
                            Assert.Equal(a.ToleranceToken, c.ToleranceToken);
                            Assert.Equal(a.Range, c.Range);
                        }
                    }

                    Assert.True(result.Files[DefinitionsFile].AsSpan().SequenceEqual(CanonicalJsonPrinter.Print(canonical, tools.LocationDefinitions)), "print(parse(print(d))) differs from print(d)");
                    var packed = Pack(result);
                    Assert.Empty(tools.LocationCanonicaliser.Canonicalise(packed).ChangedPaths);

                    // The canonical package has no format finding at all in the Release profile (SFC-FILE-007 is an error there).
                    Assert.Empty(tools.LocationLoaderRelease.Load(packed).Diagnostics);
                }

                // The same structure with Z (in canonical layout) is not canonical: exactly SFC-FILE-007, an error in Release.
                var zuluFile = CanonicalJsonPrinter.PrintToString(ExactDocument(t.defs, ms => StockholmOracle.Zulu(ms, StockholmOracle.CanonicalDigits(ms))), tools.LocationDefinitions);
                var released = tools.LocationLoaderRelease.Load(RawPackage(zuluFile)).Diagnostics;
                if (t.defs.Any(d => d.Form is not ("dateOnly" or "dayBound")))
                {
                    var finding = Assert.Single(released);
                    Assert.Equal(DiagnosticCodes.FileNotCanonical, finding.Code);
                    Assert.Equal(DiagnosticSeverity.Error, finding.Severity);
                }
                else
                {
                    Assert.Empty(released); // only date forms: nothing to normalise
                }

                foreach (var def in t.defs)
                {
                    ExactSeen.AddOrUpdate("form." + def.Form, 1, (_, n) => n + 1);
                    if (def.Form is not ("dateOnly" or "dayBound"))
                    {
                        ExactSeen.AddOrUpdate("moment." + StockholmOracle.Category(def.A), 1, (_, n) => n + 1);
                        ExactSeen.AddOrUpdate(def.A % 1000 == 0 ? "whole-second" : "fraction", 1, (_, n) => n + 1);
                    }
                }
            },
            iter: 300,
            print: t => Describe(t.defs));

        Assert.Equal(ExactForms.Select(f => "form." + f).Order(StringComparer.Ordinal), ExactSeen.Keys.Where(k => k.StartsWith("form.", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        foreach (var key in new[] { "moment.winter", "moment.summer", "moment.historical-winter", "moment.summer-1916", "moment.ambiguous-hour", "whole-second", "fraction" })
        {
            Assert.True(ExactSeen.ContainsKey(key), $"no generated instant of the kind '{key}'");
        }
    }

    private static readonly ConcurrentDictionary<string, int> InvalidSeen = new();

    /// <summary>
    /// **Validates: Requirements R18.5**
    /// An exact time whose offset is not the one in force (<c>SFC-SCHEMA-007</c>) or whose local time does not exist (<c>SFC-SCHEMA-008</c>) is reported with that code and never corrected:
    /// the canonicaliser produces no output, and the validator reports the same code. The same generated values with the right offset (also in the repeated autumn hour) are accepted and
    /// print with that offset. Expectations come from <see cref="StockholmOracle"/>.
    /// </summary>
    [Fact]
    public void Property_4_an_exact_time_with_a_wrong_offset_or_in_a_spring_gap_is_reported_and_never_corrected()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        const long Day = 86_400_000L;
        Gen.Select(StockholmOracle.InstantGen.Where(ms => ms > StockholmOracle.PlayableStart + (2 * Day) && ms < StockholmOracle.PlayableEnd - (2 * Day)), Gen.Int[-1, 3], (local, hours) => (local, hours)).Sample(
            t =>
            {
                var tools = Tool;
                var instant = t.local - (t.hours * 3_600_000L);
                var authored = StockholmOracle.LocalText(t.local, 0) + StockholmOracle.Fraction(t.local, StockholmOracle.CanonicalDigits(t.local)) + StockholmOracle.OffsetText(t.hours);
                var source = LocationPackage(O(("definitions", A([(ContentJsonValue)O(("id", S("test:location/l0")), ("kind", S("location")), ("when", O(("exact", S(authored)))))]))), 0, tools.LocationDefinitions);
                var result = tools.LocationCanonicaliser.Canonicalise(source);

                if (StockholmOracle.OffsetHours(instant) == t.hours)
                {
                    Assert.True(result.Succeeded, authored + ": " + string.Join("; ", result.Diagnostics.Select(d => d.Code)));
                    var exact = ((ContentJsonObject)((ContentJsonObject)ReadOk(result.Files[DefinitionsFile])).GetArray("definitions")!.Items[0]).GetObject("when")!.GetString("exact");
                    Assert.Equal(StockholmOracle.Canonical(instant), exact);
                    InvalidSeen.AddOrUpdate("valid." + StockholmOracle.Category(instant), 1, (_, n) => n + 1);
                    return;
                }

                var year = StockholmOracle.FromMs(t.local).Year;
                var inGap = (year >= 1980 && t.local >= StockholmOracle.SummerWindow(year).Start + 3_600_000L && t.local < StockholmOracle.SummerWindow(year).Start + 7_200_000L)
                    || (t.local >= StockholmOracle.Summer1916Start + 3_600_000L && t.local < StockholmOracle.Summer1916Start + 7_200_000L);
                var code = inGap ? DiagnosticCodes.SchemaNonexistentLocalTime : DiagnosticCodes.SchemaOffsetMismatch;
                Assert.False(result.Succeeded, authored + " must be rejected");
                var finding = Assert.Single(result.Diagnostics);
                Assert.Equal(code, finding.Code);
                Assert.Equal("/definitions/0/when/exact", finding.Subject.Pointer);
                Assert.Empty(result.Files);
                Assert.Contains(tools.LocationValidator.Validate([source]).Diagnostics, d => d.Code == code && d.Severity == DiagnosticSeverity.Error);
                InvalidSeen.AddOrUpdate(code, 1, (_, n) => n + 1);
            },
            iter: 400,
            print: t => $"local={t.local} ({StockholmOracle.LocalText(t.local, 0)}) offset={StockholmOracle.OffsetText(t.hours)}");

        Assert.True(InvalidSeen.ContainsKey(DiagnosticCodes.SchemaNonexistentLocalTime) && InvalidSeen.ContainsKey(DiagnosticCodes.SchemaOffsetMismatch), "both rejection codes must be generated");
        Assert.True(InvalidSeen.Keys.Count(k => k.StartsWith("valid.", StringComparison.Ordinal)) >= 3, "valid values of several kinds must be generated");
    }

    // ==== 5. manifests =============================================================================================================================================

    private const string Lower = "abcdefghijklmnopqrstuvwxyz";
    private const string LowerDigits = "abcdefghijklmnopqrstuvwxyz0123456789";

    private static Gen<string> Joined(Gen<string> part, string separator, int min, int max) => part.List[min, max].Select(parts => string.Join(separator, parts));

    private static readonly Gen<string> Segment = Gen.OneOf(LowerDigits.ToCharArray()).List[1, 6].Select(c => new string([.. c]));

    private static readonly Gen<string> IdentifierText = Gen.Select(Joined(Segment, ".", 1, 2), Joined(Segment, "/", 1, 3), (ns, name) => ns + ":" + name);

    private static readonly Gen<string> CapabilityText = Gen.Select(
        Gen.OneOf(Lower.ToCharArray()), Gen.OneOf((LowerDigits + "_").ToCharArray()).List[0, 5], (first, rest) => first + new string([.. rest])).List[1, 3].Select(parts => string.Join('.', parts));

    private static readonly Gen<string> HexGen = Gen.Int[0, 15].List[64, 64].Select(d => new string([.. d.Select(x => "0123456789abcdef"[x])]));

    private static readonly Gen<PackageManifest> ManifestGen = Gen.Select(
        Gen.Select(IdentifierText, Gen.Int[0, 5], Gen.Int[1, int.MaxValue].SelectMany(revision => Gen.Int[1, revision].Select(compatible => (revision, compatible))), Gen.Int[1, int.MaxValue],
            (id, type, revisions, schema) => (id, type, revisions.revision, revisions.compatible, schema)),
        Gen.Select(
            Gen.Select(Gen.Int[0, 50], Gen.Int[0, 50], Gen.Int[0, 50], Gen.Int[0, 5], (a, b, c, bump) => (a, b, c, bump)),
            Gen.Select(CapabilityText, Gen.Int[1, int.MaxValue]).List[0, 4],
            Gen.Select(IdentifierText, Gen.Int[1, 1000], Gen.Int[0, 1000], Gen.Int[0, 2], Gen.Bool, (id, min, extra, hasMax, optional) => (id, min, extra, hasMax, optional)).List[0, 4],
            (engine, capabilities, dependencies) => (engine, capabilities, dependencies)),
        Gen.Select(
            Joined(Segment, "/", 1, 3).List[0, 3],
            Joined(Segment, "/", 1, 3).List[0, 3],
            Gen.Select(Joined(Segment, "/", 1, 3), Gen.Long[0, MaxInteger], HexGen).List[0, 5],
            HexGen,
            Gen.OneOf(
                Gen.Const(() => (PublicMetadata?)null),
                Gen.Select(TextGen, TextGen, Gen.Int[0, 2], (title, description, shape) => (PublicMetadata?)new PublicMetadata(shape == 1 ? null : title, shape == 0 ? null : description))),
            (definitions, resources, files, digest, metadata) => (definitions, resources, files, digest, metadata)),
        (head, middle, tail) =>
        {
            var type = PackageTypeNames.All[head.type];
            var min = new EngineVersion(middle.engine.a, middle.engine.b, middle.engine.c);
            EngineVersion? max = middle.engine.bump == 0 ? null : new EngineVersion(min.Major + middle.engine.bump, 0, 0);
            return new PackageManifest(
                TestSupport.Id(head.id),
                type,
                head.revision,
                head.compatible,
                head.schema,
                new EngineCompatibility(min, max),
                middle.capabilities.DistinctBy(c => c.Item1, StringComparer.Ordinal).Select(c => new CapabilityRequirement(c.Item1, c.Item2)).ToList(),
                type == PackageType.Campaign
                    ? []
                    : middle.dependencies.DistinctBy(d => d.id, StringComparer.Ordinal)
                        .Select(d => new PackageDependency(TestSupport.Id(d.id), d.min, d.hasMax == 0 ? null : d.min + d.extra, d.optional)).ToList(),
                new EntryPoints(tail.definitions, tail.resources),
                new PackageIntegrity(tail.files.DistinctBy(f => f.Item1, StringComparer.Ordinal).Select(f => new IntegrityFile(f.Item1, f.Item2, f.Item3)).ToList(), tail.digest),
                tail.metadata);
        });

    private static bool SameManifest(PackageManifest a, PackageManifest b) =>
        a.PackageId.Value == b.PackageId.Value && a.PackageType == b.PackageType && a.Revision == b.Revision && a.BackwardCompatibleSince == b.BackwardCompatibleSince
        && a.SchemaVersion == b.SchemaVersion && a.Engine == b.Engine
        && a.RequiredCapabilities.OrderBy(c => c.Id, StringComparer.Ordinal).SequenceEqual(b.RequiredCapabilities.OrderBy(c => c.Id, StringComparer.Ordinal))
        && a.Dependencies.OrderBy(d => d.Package.Value, StringComparer.Ordinal).SequenceEqual(b.Dependencies.OrderBy(d => d.Package.Value, StringComparer.Ordinal))
        && a.EntryPoints.Definitions.SequenceEqual(b.EntryPoints.Definitions) && a.EntryPoints.Resources.SequenceEqual(b.EntryPoints.Resources)
        && a.Integrity.Files.OrderBy(f => f.Path, StringComparer.Ordinal).SequenceEqual(b.Integrity.Files.OrderBy(f => f.Path, StringComparer.Ordinal))
        && a.Integrity.PackageDigest == b.Integrity.PackageDigest && Equals(a.PublicMetadata, b.PublicMetadata);

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_generated_manifests_round_trip_through_the_writer_and_the_reader_and_the_digest_is_a_function_of_the_meaning()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        ManifestGen.Sample(
            manifest =>
            {
                var tools = Tool;
                var bytes = ManifestWriter.ToCanonicalBytes(manifest);
                AssertCanonicalShape(bytes);

                // The generated manifest is valid by the manifest schema.
                Assert.True(TestSupport.EmbeddedValidator().Validate(SchemaIds.Manifest, bytes).IsValid);

                var root = (ContentJsonObject)ReadOk(bytes);
                var (parsed, findings) = ManifestReader.Read(root);
                Assert.Empty(findings);
                Assert.True(SameManifest(manifest, parsed!), "the reader gives another manifest than the writer was given");
                Assert.True(SameMeaning(ManifestWriter.ToNode(manifest), root, tools.EmbeddedManifest));
                _ = AssertSetsSorted(root, tools.EmbeddedManifest, []);

                // print(parse(print(m))) equals print(m).
                Assert.True(bytes.AsSpan().SequenceEqual(ManifestWriter.ToCanonicalBytes(parsed!)));

                // The set arrays are printed sorted, so reversing them changes neither the bytes nor the digest. Entry points keep their order.
                var reversed = manifest with
                {
                    RequiredCapabilities = manifest.RequiredCapabilities.Reverse().ToList(),
                    Dependencies = manifest.Dependencies.Reverse().ToList(),
                    Integrity = manifest.Integrity with { Files = manifest.Integrity.Files.Reverse().ToList() },
                };
                Assert.True(bytes.AsSpan().SequenceEqual(ManifestWriter.ToCanonicalBytes(reversed)));
                Assert.Equal(ManifestWriter.ComputeDigest(manifest), ManifestWriter.ComputeDigest(reversed));

                // The digest is recomputed from the parsed manifest to the stored value, ignores the stored digest and depends on the file list.
                var sealedManifest = ManifestWriter.WithComputedDigest(manifest);
                var sealedRoot = (ContentJsonObject)ReadOk(ManifestWriter.ToCanonicalBytes(sealedManifest));
                Assert.Equal(sealedManifest.Integrity.PackageDigest, ManifestWriter.ComputeDigest(sealedRoot));
                Assert.Equal(sealedManifest.Integrity.PackageDigest, ManifestWriter.ComputeDigest(ManifestWriter.WithComputedDigest(manifest with { Integrity = manifest.Integrity with { PackageDigest = new string('f', 64) } })));
                var changed = manifest with { Integrity = manifest.Integrity with { Files = [.. manifest.Integrity.Files, new IntegrityFile("added/file.json", 1, new string('a', 64))] } };
                Assert.NotEqual(ManifestWriter.ComputeDigest(manifest), ManifestWriter.ComputeDigest(changed));
            },
            iter: 400,
            print: m => Describe(ManifestWriter.ToNode(m)));
    }

    // ==== 6. rejection: what the canonical form forbids is rejected, never normalised ===============================================================================

    private static ContentJsonReadResult ReadText(string json) => ContentJsonReader.Read(Utf8(json));

    private static readonly (string Base, string Mark)[] Composable = [("A", "\u030a"), ("a", "\u0308"), ("o", "\u0308"), ("e", "\u0301"), ("u", "\u0308"), ("O", "\u0308"), ("N", "\u0303")];

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_text_that_is_not_nfc_or_not_valid_unicode_is_rejected_in_values_and_names_whatever_the_spelling()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        Gen.Select(TextGen, Gen.Int[0, Composable.Length - 1], TextGen, Gen.Bool, Gen.Bool, (prefix, pair, suffix, asName, escaped) => (prefix, pair, suffix, asName, escaped)).Sample(
            t =>
            {
                var text = t.prefix + Composable[t.pair].Base + Composable[t.pair].Mark + t.suffix;
                if (text.IsNormalized(NormalizationForm.FormC))
                {
                    return; // the neighbouring text composed with the mark, so this string is NFC after all
                }

                var quoted = Quote(text, t.escaped);
                var json = t.asName ? "{" + quoted + ":1}" : "{\"k\":" + quoted + "}";
                Assert.Equal(DiagnosticCodes.FileNotNfc, ReadText(json).Error?.Code);
            },
            iter: 400);

        // Lone surrogates and the non-characters U+FFFE and U+FFFF (only possible as escapes) are not valid Unicode text either.
        Gen.Select(Gen.OneOf(Gen.Int[0xD800, 0xDBFF], Gen.Int[0xDC00, 0xDFFF], Gen.OneOf(0xFFFE, 0xFFFF)), TextGen, Gen.Bool, Gen.Bool, (unit, suffix, asName, highFollowedByNonSurrogate) => (unit, suffix, asName, highFollowedByNonSurrogate)).Sample(
            t =>
            {
                var lone = "\\u" + t.unit.ToString("x4", CultureInfo.InvariantCulture);
                var quoted = "\"" + lone + (t.unit is >= 0xD800 and <= 0xDBFF && t.highFollowedByNonSurrogate ? "x" : string.Empty) + Quote(t.suffix, false)[1..];
                var json = t.asName ? "{" + quoted + ":1}" : "{\"k\":" + quoted + "}";
                Assert.Equal(DiagnosticCodes.FileNotNfc, ReadText(json).Error?.Code);
            },
            iter: 300);
    }

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_duplicate_member_names_are_rejected_also_when_spelled_differently_and_at_any_depth()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        Gen.Select(NonEmptyText, Gen.Int[0, 3], Gen.Bool, (name, depth, spelledOtherwise) => (name, depth, spelledOtherwise)).Sample(
            t =>
            {
                var first = Quote(t.name, false);
                var second = Quote(t.name, t.spelledOtherwise);
                var inner = "{" + first + ":1,\"other\":2," + second + ":3}";
                var json = inner;
                for (var level = 0; level < t.depth; level++)
                {
                    json = level % 2 == 0 ? "[" + json + "]" : "{\"w\":" + json + "}";
                }

                var read = ReadText(json);
                Assert.Equal(DiagnosticCodes.FileDuplicateMember, read.Error?.Code);
            },
            iter: 300);
    }

    private static readonly byte[][] InvalidUtf8 = [[0xC3, 0x28], [0xA0, 0xA1], [0xE2, 0x28, 0xA1], [0xF0, 0x28, 0x8C, 0xBC], [0xFF], [0xC0, 0xAF], [0xED, 0xA0, 0x80]];

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_a_byte_order_mark_and_invalid_utf8_are_rejected_in_front_of_any_document()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        Gen.Select(Tree(5, decimals: true), Gen.Int[0, InvalidUtf8.Length - 1], (doc, which) => (doc, which)).Sample(
            t =>
            {
                var printed = CanonicalJsonPrinter.Print(t.doc);
                Assert.Equal(DiagnosticCodes.FileBadEncoding, ContentJsonReader.Read([0xEF, 0xBB, 0xBF, .. printed]).Error?.Code);
                Assert.Equal(DiagnosticCodes.FileBadEncoding, ContentJsonReader.Read([.. Utf8("{\"a\":\""), .. InvalidUtf8[t.which], .. Utf8("\"}")]).Error?.Code);
                Assert.Equal(DiagnosticCodes.FileBadEncoding, ContentJsonReader.Read([.. InvalidUtf8[t.which], .. printed]).Error?.Code);
            },
            iter: 200,
            print: t => Describe(t.doc));
    }

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_number_forms_outside_the_content_grammar_are_rejected_and_never_rewritten()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        var syntax = Gen.OneOf(
            Gen.Int[0, 9].Select(d => $"0{d}"),
            Gen.Long[0, MaxInteger].Select(n => $"+{n}"),
            Gen.Long[0, MaxInteger].Select(n => $".{n}"),
            Gen.Long[0, MaxInteger].Select(n => $"{n}."),
            Gen.OneOf("NaN", "Infinity", "-Infinity", "--1", "1..2", "0x10"));
        var grammar = Gen.OneOf(
            Gen.Select(Gen.Long[0, MaxInteger], Gen.Int[-30, 30], Gen.OneOf("e", "E"), (n, e, mark) => $"{n}{mark}{e}"),
            Gen.Select(Gen.Long[0, 1000], FractionGen, Gen.Int[0, 9], (n, f, e) => $"{n}.{f}e{e}"),
            Gen.Int[0, 12].Select(zeros => zeros == 0 ? "-0" : "-0." + new string('0', zeros)),
            Gen.Long[MaxInteger + 1, long.MaxValue].Select(n => n.ToString(CultureInfo.InvariantCulture)),
            Gen.Long[MaxInteger + 1, long.MaxValue].Select(n => "-" + n.ToString(CultureInfo.InvariantCulture)),
            Gen.Select(Gen.Long[0, MaxInteger], Gen.Int[0, 9].List[10, 20], (n, digits) => $"{n}.{string.Concat(digits)}"));
        Gen.Select(syntax, grammar, Gen.Bool, (a, b, nested) => (a, b, nested)).Sample(
            t =>
            {
                string Wrap(string token) => t.nested ? $"[1,{{\"a\":[{token}]}}]" : $"{{\"a\":{token}}}";
                Assert.Equal(DiagnosticCodes.FileSyntax, ReadText(Wrap(t.a)).Error?.Code);
                Assert.Equal(DiagnosticCodes.SchemaNumberForm, ReadText(Wrap(t.b)).Error?.Code);
            },
            iter: 500,
            print: t => $"{t.a} | {t.b}");

        // A raw control character inside a string is not RFC 8259 JSON.
        Gen.Select(Gen.Int[0, 0x1F], TextGen, (control, text) => (control, text)).Sample(
            t => Assert.Equal(DiagnosticCodes.FileSyntax, ReadText("{\"a\":\"" + Quote(t.text, false)[1..^1] + (char)t.control + "\"}").Error?.Code),
            iter: 100);
    }

    /// <summary>**Validates: Requirements R18.5**</summary>
    [Fact]
    public void Property_4_nesting_above_the_limit_is_rejected_with_the_name_of_the_limit()
    {
        // Feature: stadens-fall, Property 4: Content definition round trip
        Gen.Select(Gen.Int[ContentJsonLimits.Default.MaxDepth + 1, 300], Tree(2, decimals: true), (depth, leaf) => (depth, leaf)).Sample(
            t =>
            {
                var read = ContentJsonReader.Read(CanonicalJsonPrinter.Print(Chain(t.depth, t.leaf)));
                Assert.Equal(DiagnosticCodes.FileLimitExceeded, read.Error?.Code);
                Assert.Contains("MaxDepth", read.Error!.Message, StringComparison.Ordinal);
            },
            iter: 100,
            print: t => $"depth {t.depth}");
    }
}
