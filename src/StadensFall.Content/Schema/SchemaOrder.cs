using StadensFall.Content.Json;

namespace StadensFall.Content.Schema;

/// <summary>
/// Schema-driven array order for the canonical printer (contracts 5.2 rule 4, section 6). The order class of an array comes from the schema:
/// <c>"x-sf-array": "set"</c> (optionally with <c>"x-sf-key": "&lt;member&gt;"</c> for arrays of objects, no key for arrays of strings) means that order
/// is not meaning and the printer sorts the array. <c>"x-sf-array": "ordered"</c> means that order is meaning. <b>An array that the schema does not
/// mark, or that no schema describes, keeps its order</b>, so a missing annotation can never reorder authored data. If several alternatives of a
/// <c>oneOf</c> disagree, the array also keeps its order.
/// </summary>
public sealed class SchemaOrder
{
    private readonly SchemaGraph _graph;

    public SchemaOrder(SchemaCatalogue catalogue) => _graph = new SchemaGraph(catalogue);

    /// <summary>The resolver for documents that are described from the root by <paramref name="schemaId"/> (for example the manifest).</summary>
    public ArrayOrderLocator ForSchema(string schemaId) =>
        path => _graph.TryGetRoot(schemaId, out var root) ? OrderAt([root], path, 0) : ArrayOrder.Ordered;

    /// <summary>
    /// The resolver for a definition file (<c>{ "definitions": [ ... ] }</c>). The envelope schema describes the file, and each definition is
    /// additionally described by the schema of its <c>kind</c> (<see cref="SchemaIds.ForKind"/>) when the catalogue has one.
    /// </summary>
    public ArrayOrderLocator ForDefinitionFile(string envelopeSchemaId, int schemaVersion = 1) => path =>
    {
        if (!_graph.TryGetRoot(envelopeSchemaId, out var envelope))
        {
            return ArrayOrder.Ordered;
        }

        return path.Count >= 2 && path[0].Name == "definitions" && path[1].IsIndex && path[1].Value is ContentJsonObject definition
            ? OrderAt(DefinitionSchemas(envelope, definition, schemaVersion).ToList(), path, 2)
            : OrderAt([envelope], path, 0);
    };

    internal IEnumerable<SchemaNode> DefinitionSchemas(SchemaNode envelope, ContentJsonObject definition, int schemaVersion)
    {
        foreach (var item in _graph.Property(envelope, "definitions").SelectMany(d => _graph.Item(d, 0)))
        {
            yield return item;
        }

        if (definition.GetString("kind") is { } kind && _graph.TryGetRoot(SchemaIds.ForKind(kind, schemaVersion), out var kindSchema))
        {
            yield return kindSchema;
        }
    }

    internal SchemaGraph Graph => _graph;

    /// <summary>
    /// True when the schema of the member at <paramref name="pointer"/> (relative to the document that <paramref name="schemaId"/> describes) is a reference
    /// (<c>x-sf-ref</c>). The loader uses it to report a missing required reference as <c>SFC-REF-001</c> instead of a schema violation (contracts 3.2).
    /// </summary>
    internal bool IsReferenceMember(string schemaId, string pointer)
    {
        if (!_graph.TryGetRoot(schemaId, out var root))
        {
            return false;
        }

        IEnumerable<SchemaNode> current = [root];
        foreach (var raw in pointer.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var token = raw.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
            var snapshot = current.ToList();
            current = int.TryParse(token, out var index)
                ? snapshot.SelectMany(n => _graph.Item(n, index))
                : snapshot.SelectMany(n => _graph.Property(n, token));
        }

        return current.Any(n => _graph.Annotation(n, "x-sf-ref") is ContentJsonArray);
    }

    private ArrayOrder OrderAt(IReadOnlyList<SchemaNode> start, IReadOnlyList<PathSegment> path, int from)
    {
        IEnumerable<SchemaNode> current = start;
        for (var i = from; i < path.Count; i++)
        {
            var segment = path[i];
            var snapshot = current.ToList();
            current = segment.IsIndex
                ? snapshot.SelectMany(n => _graph.Item(n, segment.Index))
                : snapshot.SelectMany(n => _graph.Property(n, segment.Name!));
        }

        // The location is the array itself: read the annotation on every alternative that describes it.
        var orders = current.Select(Read).Where(o => o is not null).Select(o => o!).Distinct().ToList();
        return orders.Count == 1 ? orders[0] : ArrayOrder.Ordered;
    }

    private ArrayOrder? Read(SchemaNode node)
    {
        if (_graph.Annotation(node, "x-sf-array") is not ContentJsonString kind)
        {
            return null;
        }

        if (kind.Value != "set")
        {
            return ArrayOrder.Ordered;
        }

        return _graph.Annotation(node, "x-sf-key") is ContentJsonString key ? ArrayOrder.SetByMember(key.Value) : ArrayOrder.SetOfStrings;
    }
}
