using StadensFall.Content.Json;

namespace StadensFall.Content.Schema;

/// <summary>A schema node together with the id of the schema document that contains it (needed to resolve local <c>$ref</c> values).</summary>
internal readonly record struct SchemaNode(string DocumentId, ContentJsonObject Node);

/// <summary>
/// Read-only navigation over the schema documents of a <see cref="SchemaCatalogue"/> for the <c>x-sf-*</c> annotations (contracts section 6).
/// It follows <c>$ref</c> (local <c>#/...</c> and <c>urn:stadensfall:content:v&lt;n&gt;:&lt;name&gt;#/...</c>) and expands <c>oneOf</c> into alternatives.
/// It never validates an instance: the schema library does that. Schemas are parsed once.
/// </summary>
internal sealed class SchemaGraph
{
    private const int MaxRefDepth = 32;

    private readonly Dictionary<string, ContentJsonObject> _documents;

    public SchemaGraph(SchemaCatalogue catalogue) =>
        _documents = catalogue.Parsed().ToDictionary(d => d.Key, d => d.Value, StringComparer.Ordinal);

    public bool TryGetRoot(string schemaId, out SchemaNode node)
    {
        if (_documents.TryGetValue(schemaId, out var document))
        {
            node = new SchemaNode(schemaId, document);
            return true;
        }

        node = default;
        return false;
    }

    /// <summary>The node itself after following <c>$ref</c> chains, expanded through <c>oneOf</c> branches. Never empty for a resolvable schema.</summary>
    public IEnumerable<SchemaNode> Alternatives(SchemaNode node) => Alternatives(node, 0);

    private IEnumerable<SchemaNode> Alternatives(SchemaNode node, int depth)
    {
        if (depth > MaxRefDepth)
        {
            yield break;
        }

        var target = Deref(node);
        yield return target;
        if (target.Node.GetArray("oneOf") is { } branches)
        {
            foreach (var branch in branches.Items.OfType<ContentJsonObject>())
            {
                foreach (var alternative in Alternatives(new SchemaNode(target.DocumentId, branch), depth + 1))
                {
                    yield return alternative;
                }
            }
        }
    }

    /// <summary>Follows <c>$ref</c> until a node without one is reached. An unresolvable reference returns the last resolvable node.</summary>
    public SchemaNode Deref(SchemaNode node)
    {
        for (var i = 0; i < MaxRefDepth; i++)
        {
            if (node.Node.GetString("$ref") is not { } reference || !TryResolve(node.DocumentId, reference, out var next))
            {
                return node;
            }

            node = next;
        }

        return node;
    }

    /// <summary>The value of an annotation on the node or, if absent there, on what its <c>$ref</c> chain points to.</summary>
    public ContentJsonValue? Annotation(SchemaNode node, string name)
    {
        for (var i = 0; i < MaxRefDepth; i++)
        {
            if (node.Node.Get(name) is { } value)
            {
                return value;
            }

            if (node.Node.GetString("$ref") is not { } reference || !TryResolve(node.DocumentId, reference, out var next))
            {
                return null;
            }

            node = next;
        }

        return null;
    }

    /// <summary>Alternatives of the schema of the named object member (empty when the schema does not describe it).</summary>
    public IEnumerable<SchemaNode> Property(SchemaNode node, string name)
    {
        foreach (var alternative in Alternatives(node))
        {
            if (alternative.Node.GetObject("properties")?.Get(name) is ContentJsonObject child)
            {
                foreach (var expanded in Alternatives(new SchemaNode(alternative.DocumentId, child)))
                {
                    yield return expanded;
                }
            }
        }
    }

    /// <summary>Alternatives of the schema of the array element at <paramref name="index"/> (<c>prefixItems</c> first, then <c>items</c>).</summary>
    public IEnumerable<SchemaNode> Item(SchemaNode node, int index)
    {
        foreach (var alternative in Alternatives(node))
        {
            ContentJsonObject? child = null;
            if (alternative.Node.GetArray("prefixItems") is { } prefix && index < prefix.Items.Count)
            {
                child = prefix.Items[index] as ContentJsonObject;
            }
            else if (alternative.Node.Get("items") is ContentJsonObject items)
            {
                child = items;
            }

            if (child is not null)
            {
                foreach (var expanded in Alternatives(new SchemaNode(alternative.DocumentId, child)))
                {
                    yield return expanded;
                }
            }
        }
    }

    private bool TryResolve(string documentId, string reference, out SchemaNode node)
    {
        node = default;
        var hash = reference.IndexOf('#', StringComparison.Ordinal);
        var targetId = hash < 0 ? reference : reference[..hash];
        var fragment = hash < 0 ? string.Empty : reference[(hash + 1)..];
        if (targetId.Length == 0)
        {
            targetId = documentId;
        }

        if (!_documents.TryGetValue(targetId, out var current))
        {
            return false;
        }

        ContentJsonValue value = current;
        if (fragment.Length > 0)
        {
            if (fragment[0] != '/')
            {
                return false;
            }

            foreach (var raw in fragment[1..].Split('/'))
            {
                var token = raw.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
                if (value is not ContentJsonObject container || container.Get(token) is not { } next)
                {
                    return false;
                }

                value = next;
            }
        }

        if (value is not ContentJsonObject result)
        {
            return false;
        }

        node = new SchemaNode(targetId, result);
        return true;
    }
}
