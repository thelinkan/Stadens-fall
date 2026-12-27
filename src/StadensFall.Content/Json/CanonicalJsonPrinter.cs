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
/// (for example <c>/integrity/files</c>). The schema-driven resolvers (<c>x-sf-array</c>) are built by <c>SchemaOrder</c>.
/// </summary>
public delegate ArrayOrder ArrayOrderResolver(string path);

/// <summary>
/// One step of the location of a value in a document: an object member name, or an array index together with the element itself.
/// <see cref="Index"/> is the position in the source array, also when the printer sorts a set array.
/// </summary>
public readonly record struct PathSegment(string? Name, int Index, ContentJsonValue? Value)
{
    public static PathSegment Member(string name, ContentJsonValue value) => new(name, -1, value);

    public static PathSegment At(int index, ContentJsonValue value) => new(null, index, value);

    public bool IsIndex => Name is null;
}

/// <summary>
/// Resolves the order class of an array from its exact location (member names, array indexes and the values met on the way). It is used where the
/// order class depends on the instance, for example on the <c>kind</c> of the definition that holds the array.
/// </summary>
public delegate ArrayOrder ArrayOrderLocator(IReadOnlyList<PathSegment> path);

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

    public static string PrintToString(ContentJsonValue value, ArrayOrderResolver? orderOf = null) =>
        PrintToString(value, AsLocator(orderOf ?? AllOrdered));

    public static string PrintToString(ContentJsonValue value, ArrayOrderLocator locator)
    {
        var builder = new StringBuilder();
        Write(builder, value, 0, [], locator);
        builder.Append('\n');
        return builder.ToString();
    }

    public static byte[] Print(ContentJsonValue value, ArrayOrderResolver? orderOf = null) =>
        Utf8.GetBytes(PrintToString(value, orderOf));

    public static byte[] Print(ContentJsonValue value, ArrayOrderLocator locator) =>
        Utf8.GetBytes(PrintToString(value, locator));

    /// <summary>The pattern form of a location: member names, with <c>*</c> for every array index (for example <c>/integrity/files/*/path</c>).</summary>
    public static string PatternOf(IReadOnlyList<PathSegment> path) =>
        string.Concat(path.Select(s => s.IsIndex ? "/*" : "/" + s.Name));

    private static ArrayOrderLocator AsLocator(ArrayOrderResolver resolver) => path => resolver(PatternOf(path));

    /// <summary>Compares strings by their UTF-8 bytes (ordinal), which differs from UTF-16 ordinal order for supplementary characters.</summary>
    public static int CompareUtf8(string left, string right) =>
        Utf8.GetBytes(left).AsSpan().SequenceCompareTo(Utf8.GetBytes(right));

    private static void Write(StringBuilder builder, ContentJsonValue value, int indent, List<PathSegment> path, ArrayOrderLocator orderOf)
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
                    path.Add(PathSegment.Member(members[i].Key, members[i].Value));
                    Write(builder, members[i].Value, indent + 1, path, orderOf);
                    path.RemoveAt(path.Count - 1);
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

                var items = array.Items.Select((item, index) => (Item: item, Index: index)).ToList();
                var order = orderOf(path);
                if (order.IsSet)
                {
                    // List.Sort is not stable, so ties (duplicate keys) fall back to the source index to keep the output deterministic.
                    items.Sort((a, b) =>
                    {
                        var byKey = CompareUtf8(SetKey(a.Item, order), SetKey(b.Item, order));
                        return byKey != 0 ? byKey : a.Index.CompareTo(b.Index);
                    });
                }

                builder.Append("[\n");
                for (var i = 0; i < items.Count; i++)
                {
                    builder.Append(' ', (indent + 1) * 2);
                    path.Add(PathSegment.At(items[i].Index, items[i].Item));
                    Write(builder, items[i].Item, indent + 1, path, orderOf);
                    path.RemoveAt(path.Count - 1);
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
