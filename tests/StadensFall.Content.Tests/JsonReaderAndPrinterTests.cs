using System.Text;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>The bounded reader and the canonical printer of content contracts section 5 (the round-trip property is task 2.11).</summary>
public class JsonReaderAndPrinterTests
{
    private static ContentJsonReadResult Read(string json, ContentJsonLimits? limits = null) => ContentJsonReader.Read(TestSupport.Bytes(json), limits);

    private static string Code(ContentJsonReadResult result) => result.Error?.Code ?? "ok";

    [Fact]
    public void A_valid_document_is_read_with_swedish_letters_and_escapes()
    {
        var result = Read("""{"text":"Åke säger \"hej\"\n","n":[1,2.50,true]}""");
        var root = Assert.IsType<ContentJsonObject>(result.Root);
        Assert.Equal("Åke säger \"hej\"\n", root.GetString("text"));
        Assert.Equal("2.50", ((ContentJsonNumber)root.GetArray("n")!.Items[1]).Token);
    }

    [Fact]
    public void A_byte_order_mark_is_rejected()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(TestSupport.Bytes("{}")).ToArray();
        Assert.Equal(DiagnosticCodes.FileBadEncoding, ContentJsonReader.Read(bytes).Error!.Code);
    }

    [Fact]
    public void Invalid_utf8_is_rejected()
    {
        var bytes = new byte[] { 0x7B, 0x22, 0x61, 0x22, 0x3A, 0x22, 0xC3, 0x28, 0x22, 0x7D };
        Assert.Equal(DiagnosticCodes.FileBadEncoding, ContentJsonReader.Read(bytes).Error!.Code);
    }

    [Theory]
    [InlineData("{\"a\":1,}")]
    [InlineData("{\"a\":1} x")]
    [InlineData("// c\n{}")]
    [InlineData("/* c */{}")]
    [InlineData("{'a':1}")]
    [InlineData("{\"a\":NaN}")]
    [InlineData("")]
    [InlineData("{\"a\":")]
    public void Json_that_is_not_strict_rfc_8259_is_a_syntax_error(string json)
    {
        Assert.Equal(DiagnosticCodes.FileSyntax, Code(Read(json)));
    }

    [Fact]
    public void A_syntax_error_names_line_and_column()
    {
        var error = Read("{\n  \"a\": ]\n}").Error!;
        Assert.Matches(@"line 2, column \d+", error.Message);
    }

    [Fact]
    public void Duplicate_member_names_are_rejected_also_when_spelled_differently()
    {
        Assert.Equal(DiagnosticCodes.FileDuplicateMember, Code(Read("""{"a":1,"a":2}""")));
        Assert.Equal(DiagnosticCodes.FileDuplicateMember, Code(Read("""{"a":1,"\u0061":2}""")));
        Assert.Equal(DiagnosticCodes.FileDuplicateMember, Code(Read("""{"x":{"a":1,"a":1}}""")));
    }

    [Fact]
    public void Null_is_never_a_content_value()
    {
        var error = Read("""{"a":[1,null]}""").Error!;
        Assert.Equal(DiagnosticCodes.SchemaNullOrUnknownMember, error.Code);
        Assert.Equal("/a/1", error.Subject.Pointer);
    }

    [Fact]
    public void Strings_must_be_nfc_and_valid_unicode()
    {
        Assert.Equal(DiagnosticCodes.FileNotNfc, Code(Read("{\"a\":\"A\u030A\"}"))); // A + combining ring is not NFC
        Assert.Equal(DiagnosticCodes.FileNotNfc, Code(Read("{\"A\u030A\":1}")));
        Assert.Equal(DiagnosticCodes.FileNotNfc, Code(Read("""{"a":"\ud800"}""")));
        Assert.Equal(DiagnosticCodes.FileNotNfc, Code(Read("""{"a":"\uffff"}""")));
        Assert.Equal("ok", Code(Read("{\"a\":\"\u00C5\"}")));
    }

    [Theory]
    [InlineData("1e2")]
    [InlineData("1E2")]
    [InlineData("-0")]
    [InlineData("-0.0")]
    [InlineData("9007199254740992")]
    [InlineData("1.0000000001")]
    [InlineData("12345678901234567890")]
    public void Number_tokens_outside_the_content_grammar_are_rejected(string token)
    {
        Assert.Equal(DiagnosticCodes.SchemaNumberForm, Code(Read($"{{\"a\":{token}}}")));
    }

    [Theory]
    [InlineData("0", true)]
    [InlineData("-5", true)]
    [InlineData("9007199254740991", true)]
    [InlineData("-9007199254740991", true)]
    [InlineData("1.5", false)]
    [InlineData("1.50", false)]
    [InlineData("0.000000001", false)]
    public void Valid_number_tokens_keep_their_form_and_say_whether_they_are_integer_tokens(string token, bool isInteger)
    {
        var number = (ContentJsonNumber)((ContentJsonObject)Read($"{{\"a\":{token}}}").Root!).Get("a")!;
        Assert.Equal(token, number.Token);
        Assert.Equal(isInteger, number.IsIntegerToken);
    }

    [Fact]
    public void Decimals_are_compared_as_System_Decimal_so_1_5_equals_1_50()
    {
        Assert.True(ContentJsonEquality.SemanticallyEqual(TestSupport.Parse("""{"a":1.5}"""), TestSupport.Parse("""{"a":1.500}""")));
        Assert.False(ContentJsonEquality.SemanticallyEqual(TestSupport.Parse("""{"a":1.5}"""), TestSupport.Parse("""{"a":1.6}""")));
    }

    // ---- limits (contracts 5.1, R21.7) ---------------------------------------------------------------------------

    [Fact]
    public void Exceeding_a_limit_is_file_004_and_names_the_limit()
    {
        var small = ContentJsonLimits.Default with { MaxDocumentBytes = 10 };
        Assert.Contains("MaxDocumentBytes", Read("""{"a":"0123456789"}""", small).Error!.Message, StringComparison.Ordinal);

        Assert.Contains("MaxMembersPerObject", Read("""{"a":1,"b":2,"c":3}""", ContentJsonLimits.Default with { MaxMembersPerObject = 2 }).Error!.Message, StringComparison.Ordinal);
        Assert.Contains("MaxElementsPerArray", Read("[1,2,3]", ContentJsonLimits.Default with { MaxElementsPerArray = 2 }).Error!.Message, StringComparison.Ordinal);
        Assert.Contains("MaxPropertyNameLength", Read("""{"abcdef":1}""", ContentJsonLimits.Default with { MaxPropertyNameLength = 5 }).Error!.Message, StringComparison.Ordinal);
        Assert.Contains("MaxStringBytes", Read("""{"a":"abcdef"}""", ContentJsonLimits.Default with { MaxStringBytes = 5 }).Error!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Nesting_deeper_than_32_is_rejected_and_32_is_accepted()
    {
        string Nested(int depth) => new string('[', depth) + new string(']', depth);
        Assert.Equal("ok", Code(Read(Nested(32))));
        var result = Read(Nested(33));
        Assert.Equal(DiagnosticCodes.FileLimitExceeded, result.Error!.Code);
        Assert.Contains("MaxDepth", result.Error.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticCodes.FileLimitExceeded, Code(Read(Nested(5000))));
    }

    [Fact]
    public void The_default_limits_are_the_initial_values_of_section_5_1()
    {
        var limits = ContentJsonLimits.Default;
        Assert.Equal((4 * 1024 * 1024, 1024 * 1024, 32, 64 * 1024, 64, 1_024, 10_000, 10_000, 20_000, 240, 64),
            (limits.MaxDocumentBytes, limits.MaxTextResourceBytes, limits.MaxDepth, limits.MaxStringBytes, limits.MaxPropertyNameLength,
             limits.MaxMembersPerObject, limits.MaxElementsPerArray, limits.MaxDefinitionsPerDocument, limits.MaxFilesPerPackage,
             limits.MaxPathLength, limits.MaxPathSegmentLength));
    }

    // ---- canonical printer (contracts 5.2) -------------------------------------------------------------------------

    [Fact]
    public void The_canonical_print_sorts_members_indents_by_two_spaces_and_ends_with_one_lf()
    {
        var node = TestSupport.Parse("""{"b":[1,{"z":true,"a":[]}],"a":{},"c":"x"}""");
        const string expected = "{\n  \"a\": {},\n  \"b\": [\n    1,\n    {\n      \"a\": [],\n      \"z\": true\n    }\n  ],\n  \"c\": \"x\"\n}\n";
        Assert.Equal(expected, CanonicalJsonPrinter.PrintToString(node));
    }

    [Fact]
    public void Strings_escape_only_what_section_5_2_requires_and_write_swedish_letters_literally()
    {
        var node = new ContentJsonObject([new("a", new ContentJsonString("\"\\/\b\t\n\f\r\u0001\u001f\u007f\u2028åäö"))]);
        Assert.Equal("{\n  \"a\": \"\\\"\\\\/\\b\\t\\n\\f\\r\\u0001\\u001f\u007f\u2028åäö\"\n}\n", CanonicalJsonPrinter.PrintToString(node));
    }

    [Fact]
    public void Output_is_utf8_without_bom()
    {
        var bytes = CanonicalJsonPrinter.Print(TestSupport.Parse("""{"a":"å"}"""));
        Assert.Equal((byte)'{', bytes[0]);
        var at = Array.IndexOf(bytes, (byte)0xC3);
        Assert.True(at > 0 && bytes[at + 1] == 0xA5);
    }

    [Theory]
    [InlineData("2.0", "2")]
    [InlineData("1.50", "1.5")]
    [InlineData("0.0", "0")]
    [InlineData("0.500", "0.5")]
    [InlineData("-3.250", "-3.25")]
    [InlineData("10", "10")]
    [InlineData("0.000000001", "0.000000001")]
    public void Decimals_print_in_the_shortest_form_without_exponent_or_trailing_zeros(string input, string expected)
    {
        var root = TestSupport.Parse($"{{\"a\":{input}}}");
        Assert.Equal($"{{\n  \"a\": {expected}\n}}\n", CanonicalJsonPrinter.PrintToString(root));
    }

    [Fact]
    public void Printing_is_stable_when_the_printed_text_is_parsed_and_printed_again()
    {
        var first = CanonicalJsonPrinter.PrintToString(TestSupport.Parse("""{"z":1.50,"a":["å",{"y":false,"x":"\u0001"}]}"""));
        var second = CanonicalJsonPrinter.PrintToString(TestSupport.Parse(first));
        Assert.Equal(first, second);
    }

    [Fact]
    public void Member_names_are_sorted_by_utf8_bytes_not_utf16_code_units()
    {
        // U+FF5E (BMP, UTF-8 EF BD 9E) sorts before U+1F600 (UTF-8 F0 9F 98 80) by bytes, but after it by UTF-16 code units (D83D < FF5E).
        var node = new ContentJsonObject([new("\U0001F600", new ContentJsonBoolean(true)), new("\uFF5E", new ContentJsonBoolean(true))]);
        var printed = CanonicalJsonPrinter.PrintToString(node);
        Assert.True(printed.IndexOf('\uFF5E', StringComparison.Ordinal) < printed.IndexOf("\U0001F600", StringComparison.Ordinal));
    }

    [Fact]
    public void Set_arrays_are_sorted_by_their_key_and_ordered_arrays_keep_their_order()
    {
        var node = TestSupport.Parse("""{"files":[{"path":"b"},{"path":"a"}],"names":["y","x"],"entries":["y","x"]}""");
        ArrayOrderResolver order = path => path switch
        {
            "/files" => ArrayOrder.SetByMember("path"),
            "/names" => ArrayOrder.SetOfStrings,
            _ => ArrayOrder.Ordered,
        };
        var printed = CanonicalJsonPrinter.PrintToString(node, order);
        Assert.True(printed.IndexOf("\"a\"", StringComparison.Ordinal) < printed.IndexOf("\"b\"", StringComparison.Ordinal));
        var parsed = TestSupport.Parse(printed);
        Assert.Equal(["x", "y"], parsed.GetArray("names")!.Items.Cast<ContentJsonString>().Select(s => s.Value));
        Assert.Equal(["y", "x"], parsed.GetArray("entries")!.Items.Cast<ContentJsonString>().Select(s => s.Value));
    }

    [Fact]
    public void Integers_print_as_plain_digits()
    {
        Assert.Equal("{\n  \"a\": 9007199254740991\n}\n", CanonicalJsonPrinter.PrintToString(new ContentJsonObject([new("a", ContentJsonNumber.FromInt64(9007199254740991))])));
        Assert.Throws<ArgumentOutOfRangeException>(() => ContentJsonNumber.FromInt64(9007199254740992));
        Assert.Equal("1.5", ContentJsonNumber.FromDecimal(1.50m).ToCanonicalText());
        Assert.Equal("0", ContentJsonNumber.FromDecimal(0.00m).ToCanonicalText());
    }

    [Fact]
    public void An_escaped_control_character_is_read_and_printed_escaped_again()
    {
        var node = TestSupport.Parse("{\"a\":\"\\u0007\"}");
        Assert.Equal("{\n  \"a\": \"\\u0007\"\n}\n", CanonicalJsonPrinter.PrintToString(node));
        Assert.Equal(Encoding.UTF8.GetBytes("{\n  \"a\": \"\\u0007\"\n}\n"), CanonicalJsonPrinter.Print(node));
    }
}
