using System.Text;
using System.Text.Json;
using StadensFall.Content.Diagnostics;

namespace StadensFall.Content.Json;

/// <summary>Outcome of reading one document: either a value or exactly one diagnostic (the reader stops at the first problem of a document).</summary>
public sealed class ContentJsonReadResult
{
    private ContentJsonReadResult(ContentJsonValue? root, Diagnostic? error)
    {
        Root = root;
        Error = error;
    }

    public ContentJsonValue? Root { get; }

    public Diagnostic? Error { get; }

    public bool IsSuccess => Root is not null;

    internal static ContentJsonReadResult Ok(ContentJsonValue root) => new(root, null);

    internal static ContentJsonReadResult Fail(Diagnostic error) => new(null, error);
}

/// <summary>
/// The bounded content JSON parser (content contracts section 5.1). It runs before any schema library sees a document, so the library only
/// receives checked input. It rejects: a BOM, invalid UTF-8, comments, trailing commas, duplicate member names (also names that
/// differ only by escaping), strings and names that are not valid NFC Unicode, <c>null</c>, number tokens outside the content grammar, and
/// every parsing limit of <see cref="ContentJsonLimits"/>.
/// </summary>
public static class ContentJsonReader
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static ContentJsonReadResult Read(ReadOnlySpan<byte> utf8, ContentJsonLimits? limits = null, DiagnosticLocation? location = null)
    {
        limits ??= ContentJsonLimits.Default;
        location ??= DiagnosticLocation.None;

        if (utf8.Length > limits.MaxDocumentBytes)
        {
            return Fail(DiagnosticCodes.FileLimitExceeded, $"Document size {utf8.Length} bytes exceeds the limit MaxDocumentBytes = {limits.MaxDocumentBytes}.", location);
        }

        if (utf8.Length >= 3 && utf8[0] == 0xEF && utf8[1] == 0xBB && utf8[2] == 0xBF)
        {
            return Fail(DiagnosticCodes.FileBadEncoding, "The document starts with a UTF-8 byte order mark. Content is UTF-8 without BOM.", location);
        }

        try
        {
            _ = StrictUtf8.GetCharCount(utf8);
        }
        catch (DecoderFallbackException)
        {
            return Fail(DiagnosticCodes.FileBadEncoding, "The document is not valid UTF-8.", location);
        }

        var reader = new Utf8JsonReader(utf8, new JsonReaderOptions
        {
            CommentHandling = JsonCommentHandling.Disallow,
            AllowTrailingCommas = false,
            MaxDepth = limits.MaxDepth + 8, // the reader's own limit must not fire before the project's limit below
        });

        try
        {
            var state = new ParseState(limits, location);
            if (!reader.Read())
            {
                return Fail(DiagnosticCodes.FileSyntax, "The document is empty.", location);
            }

            var root = ReadValue(ref reader, state, depth: 0, pointer: string.Empty);
            if (state.Error is not null)
            {
                return ContentJsonReadResult.Fail(state.Error);
            }

            if (reader.Read())
            {
                return Fail(DiagnosticCodes.FileSyntax, "Unexpected content after the root value.", location);
            }

            return ContentJsonReadResult.Ok(root!);
        }
        catch (JsonException exception)
        {
            return Fail(
                DiagnosticCodes.FileSyntax,
                $"JSON syntax error at line {exception.LineNumber + 1}, column {exception.BytePositionInLine + 1}: {exception.Message}",
                location);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            return Fail(DiagnosticCodes.FileNotNfc, $"A string is not valid Unicode text: {exception.Message}", location);
        }
    }

    private sealed class ParseState(ContentJsonLimits limits, DiagnosticLocation location)
    {
        public ContentJsonLimits Limits { get; } = limits;

        public DiagnosticLocation Location { get; } = location;

        public Diagnostic? Error { get; set; }

        public bool Fail(string code, string message, string pointer)
        {
            Error ??= Diagnostic.Create(code, message, Location with { Pointer = pointer });
            return false;
        }
    }

    private static ContentJsonValue? ReadValue(ref Utf8JsonReader reader, ParseState state, int depth, string pointer)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.StartObject:
                return ReadObject(ref reader, state, depth + 1, pointer);
            case JsonTokenType.StartArray:
                return ReadArray(ref reader, state, depth + 1, pointer);
            case JsonTokenType.String:
                return ReadString(reader.GetString()!, state, pointer, isName: false) is { } text ? new ContentJsonString(text) : null;
            case JsonTokenType.Number:
                var token = Encoding.UTF8.GetString(reader.ValueSpan);
                if (!ContentJsonNumber.TryCreate(token, out var number, out var reason))
                {
                    state.Fail(DiagnosticCodes.SchemaNumberForm, $"Number '{token}' is not allowed: {reason}.", pointer);
                    return null;
                }

                return number;
            case JsonTokenType.True:
                return new ContentJsonBoolean(true);
            case JsonTokenType.False:
                return new ContentJsonBoolean(false);
            case JsonTokenType.Null:
                state.Fail(DiagnosticCodes.SchemaNullOrUnknownMember, "null is never a content value. Omit the member instead (contracts 3.2).", pointer);
                return null;
            default:
                state.Fail(DiagnosticCodes.FileSyntax, $"Unexpected token {reader.TokenType}.", pointer);
                return null;
        }
    }

    private static ContentJsonObject? ReadObject(ref Utf8JsonReader reader, ParseState state, int depth, string pointer)
    {
        if (depth > state.Limits.MaxDepth)
        {
            state.Fail(DiagnosticCodes.FileLimitExceeded, $"Nesting depth exceeds the limit MaxDepth = {state.Limits.MaxDepth}.", pointer);
            return null;
        }

        var members = new List<KeyValuePair<string, ContentJsonValue>>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return new ContentJsonObject(members);
            }

            var name = reader.GetString()!;
            var childPointer = pointer + "/" + EscapePointerToken(name);
            if (ReadString(name, state, childPointer, isName: true) is null)
            {
                return null;
            }

            if (members.Count >= state.Limits.MaxMembersPerObject)
            {
                state.Fail(DiagnosticCodes.FileLimitExceeded, $"An object has more than MaxMembersPerObject = {state.Limits.MaxMembersPerObject} members.", pointer);
                return null;
            }

            if (!names.Add(name))
            {
                state.Fail(DiagnosticCodes.FileDuplicateMember, $"Duplicate object member name '{name}'.", childPointer);
                return null;
            }

            reader.Read();
            var value = ReadValue(ref reader, state, depth, childPointer);
            if (value is null)
            {
                return null;
            }

            members.Add(new KeyValuePair<string, ContentJsonValue>(name, value));
        }

        return null; // unreachable: the reader throws on a truncated document
    }

    private static ContentJsonArray? ReadArray(ref Utf8JsonReader reader, ParseState state, int depth, string pointer)
    {
        if (depth > state.Limits.MaxDepth)
        {
            state.Fail(DiagnosticCodes.FileLimitExceeded, $"Nesting depth exceeds the limit MaxDepth = {state.Limits.MaxDepth}.", pointer);
            return null;
        }

        var items = new List<ContentJsonValue>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return new ContentJsonArray(items);
            }

            if (items.Count >= state.Limits.MaxElementsPerArray)
            {
                state.Fail(DiagnosticCodes.FileLimitExceeded, $"An array has more than MaxElementsPerArray = {state.Limits.MaxElementsPerArray} elements.", pointer);
                return null;
            }

            var value = ReadValue(ref reader, state, depth, pointer + "/" + items.Count);
            if (value is null)
            {
                return null;
            }

            items.Add(value);
        }

        return null;
    }

    private static string? ReadString(string value, ParseState state, string pointer, bool isName)
    {
        if (isName && value.Length > state.Limits.MaxPropertyNameLength)
        {
            state.Fail(DiagnosticCodes.FileLimitExceeded, $"A property name is longer than MaxPropertyNameLength = {state.Limits.MaxPropertyNameLength}.", pointer);
            return null;
        }

        if (!isName && Encoding.UTF8.GetByteCount(value) > state.Limits.MaxStringBytes)
        {
            state.Fail(DiagnosticCodes.FileLimitExceeded, $"A string is longer than MaxStringBytes = {state.Limits.MaxStringBytes} bytes.", pointer);
            return null;
        }

        if (!IsValidUnicode(value))
        {
            state.Fail(DiagnosticCodes.FileNotNfc, "A string contains a lone surrogate or a non-character (U+FFFE, U+FFFF).", pointer);
            return null;
        }

        if (!value.IsNormalized(NormalizationForm.FormC))
        {
            state.Fail(DiagnosticCodes.FileNotNfc, "A string is not in Unicode normalisation form NFC. Content is never normalised silently.", pointer);
            return null;
        }

        return value;
    }

    /// <summary>True when the text has no lone surrogate and no U+FFFE or U+FFFF (contracts 5.1).</summary>
    public static bool IsValidUnicode(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                i++;
            }
            else if (char.IsSurrogate(c) || c is '\uFFFE' or '\uFFFF')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Escapes a member name for an RFC 6901 JSON Pointer (<c>~</c> as <c>~0</c>, <c>/</c> as <c>~1</c>).</summary>
    public static string EscapePointerToken(string token) =>
        token.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    private static ContentJsonReadResult Fail(string code, string message, DiagnosticLocation location) =>
        ContentJsonReadResult.Fail(Diagnostic.Create(code, message, location));
}
