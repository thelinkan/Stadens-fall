using System.Text;

namespace StadensFall.Content.Json;

/// <summary>How the canonical printer treats one array (contracts 5.2 rule 4): <c>ordered</c> arrays keep their order, <c>set</c> arrays are sorted by a key.</summary>
public sealed record ArrayOrder
{
    private ArrayOrder(bool isSet, string? key) => (IsSet, Key) = (isSet, key);

    /// <summary>Order is meaning. Elements keep their order.</summary>
    public static ArrayOrder Ordered { get; } = new(false, null);

    /// <summary>Order is not meaning. String elements are sorted by value.</summary>
    public static ArrayOrder SetOfStrings { get; } = new(true, null);

    /// <summary>Order is not meaning. Object elements are sorted by the string value of the named member.</summary>
    public static ArrayOrder SetByMember(string member) => new(true, member);

    public bool IsSet { get; }

    /// <summary>The member that orders object elements, or null for ordered arrays and arrays of strings.</summary>
    public string? Key { get; }
}

/// <summary>
/// Resolves the order class of an array from its position. <paramref name="path"/> is the member path with array indexes replaced by <c>*</c>
/// (for example <c>/integrity/files</c>). Schema-driven resolution from <c>x-sf-array</c> belongs to the validator work of task 2.9.
/// </summary>
public delegate ArrayOrder ArrayOrderResolver(string path);

/// <summary>
/// The canonical printer (content contracts section 5.2): UTF-8 without BOM, LF, two-space indentation, one member or element per line,
/// object members sorted by name (ordinal comparison of the UTF-8 bytes), set arrays sorted by their key, minimal string escaping,
/// canonical numbers, exactly one final LF.
/// </summary>
public static class CanonicalJsonPrinter
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Resolver that treats every array as ordered.</summary>
    public static ArrayOrderResolver AllOrdered { get; } = _ => ArrayOrder.Ordered;

    public static string PrintToString(ContentJsonValue value, ArrayOrderResolver? orderOf = null)
    {
        var builder = new StringBuilder();
        Write(builder, value, 0, string.Empty, orderOf ?? AllOrdered);
        builder.Append('\n');
        return builder.ToString();
    }

    public static byte[] Print(ContentJsonValue value, ArrayOrderResolver? orderOf = null) =>
        Utf8.GetBytes(PrintToString(value, orderOf));

    /// <summary>Compares strings by their UTF-8 bytes (ordinal), which differs from UTF-16 ordinal order for supplementary characters.</summary>
    public static int CompareUtf8(string left, string right) =>
        Utf8.GetBytes(left).AsSpan().SequenceCompareTo(Utf8.GetBytes(right));

    private static void Write(StringBuilder builder, ContentJsonValue value, int indent, string path, ArrayOrderResolver orderOf)
    {
        switch (value)
        {
            case ContentJsonObject obj:
                if (obj.Members.Count == 0)
                {
                    builder.Append("{}");
                    return;
                }

                builder.Append("{\n");
                var members = obj.Members.ToList();
                members.Sort((a, b) => CompareUtf8(a.Key, b.Key));
                for (var i = 0; i < members.Count; i++)
                {
                    builder.Append(' ', (indent + 1) * 2);
                    WriteString(builder, members[i].Key);
                    builder.Append(": ");
                    Write(builder, members[i].Value, indent + 1, path + "/" + members[i].Key, orderOf);
                    builder.Append(i < members.Count - 1 ? ",\n" : "\n");
                }

                builder.Append(' ', indent * 2).Append('}');
                return;
            case ContentJsonArray array:
                if (array.Items.Count == 0)
                {
                    builder.Append("[]");
                    return;
                }

                var items = array.Items.ToList();
                var order = orderOf(path);
                if (order.IsSet)
                {
                    items.Sort((a, b) => CompareUtf8(SetKey(a, order), SetKey(b, order)));
                }

                builder.Append("[\n");
                for (var i = 0; i < items.Count; i++)
                {
                    builder.Append(' ', (indent + 1) * 2);
                    Write(builder, items[i], indent + 1, path + "/*", orderOf);
                    builder.Append(i < items.Count - 1 ? ",\n" : "\n");
                }

                builder.Append(' ', indent * 2).Append(']');
                return;
            case ContentJsonString text:
                WriteString(builder, text.Value);
                return;
            case ContentJsonNumber number:
                builder.Append(number.ToCanonicalText());
                return;
            case ContentJsonBoolean flag:
                builder.Append(flag.Value ? "true" : "false");
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown content JSON value.");
        }
    }

    private static string SetKey(ContentJsonValue element, ArrayOrder order)
    {
        if (order.Key is null)
        {
            return element is ContentJsonString text
                ? text.Value
                : throw new InvalidOperationException("A set of strings contains an element that is not a string.");
        }

        return element is ContentJsonObject obj && obj.GetString(order.Key) is { } key
            ? key
            : throw new InvalidOperationException($"A set array element has no string member '{order.Key}'.");
    }

    private static void WriteString(StringBuilder builder, string value)
    {
        builder.Append('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"': builder.Append("\\\""); break;
                case '\\': builder.Append("\\\\"); break;
                case '\b': builder.Append("\\b"); break;
                case '\t': builder.Append("\\t"); break;
                case '\n': builder.Append("\\n"); break;
                case '\f': builder.Append("\\f"); break;
                case '\r': builder.Append("\\r"); break;
                case < ' ': builder.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture)); break;
                default: builder.Append(c); break;
            }
        }

        builder.Append('"');
    }
}
