using System.Reflection;
using System.Text;
using StadensFall.Content.Json;

namespace StadensFall.Content.Schema;

/// <summary>Schema identifiers of content schema version 1 (contracts section 6: <c>urn:stadensfall:content:v1:&lt;name&gt;</c>).</summary>
public static class SchemaIds
{
    public const string Draft202012 = "https://json-schema.org/draft/2020-12/schema";
    public const string Defs = "urn:stadensfall:content:v1:defs";
    public const string Manifest = "urn:stadensfall:content:v1:manifest";
    public const string Definitions = "urn:stadensfall:content:v1:definitions";

    /// <summary>
    /// The id under which the schema of one definition kind is registered (<c>urn:stadensfall:content:v1:kind:person</c>). The schema walkers
    /// (<c>x-sf-array</c> order, integer and decimal tokens) use it when the catalogue has such a schema. The kind-specific closed schemas
    /// themselves are task 2.9, which may refine this naming.
    /// </summary>
    public static string ForKind(string kind, int schemaVersion = 1) => Prefix(schemaVersion) + "kind:" + kind;

    /// <summary>The prefix every content schema id carries for the given schema version.</summary>
    public static string Prefix(int schemaVersion) => $"urn:stadensfall:content:v{schemaVersion}:";
}

/// <summary>
/// An immutable set of schema documents keyed by <c>$id</c>. The loader never reads schemas from the content directory or from the repository:
/// the engine embeds the schemas of the schema versions it supports as assembly resources (contracts section 1, rule 5), and a package never
/// carries its own schema.
/// </summary>
public sealed class SchemaCatalogue
{
    private const string ResourcePrefix = "StadensFall.Content.Schemas.v";

    private readonly Dictionary<string, byte[]> _documents;

    private SchemaCatalogue(Dictionary<string, byte[]> documents) => _documents = documents;

    public IReadOnlyCollection<string> Ids => _documents.Keys;

    public bool TryGetDocument(string id, out ReadOnlyMemory<byte> utf8)
    {
        if (_documents.TryGetValue(id, out var bytes))
        {
            utf8 = bytes;
            return true;
        }

        utf8 = default;
        return false;
    }

    /// <summary>Loads the schema documents of one schema version from the assembly resources of this project.</summary>
    public static SchemaCatalogue FromEmbedded(int schemaVersion)
    {
        var assembly = typeof(SchemaCatalogue).Assembly;
        var prefix = ResourcePrefix + schemaVersion + ".";
        var documents = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            Add(documents, buffer.ToArray(), name);
        }

        if (documents.Count == 0)
        {
            throw new InvalidOperationException($"No embedded content schemas exist for schema version {schemaVersion}.");
        }

        return new SchemaCatalogue(documents);
    }

    /// <summary>Creates a catalogue from schema texts (tests and typed-behaviour parameter schemas). Each text must declare its <c>$id</c>.</summary>
    public static SchemaCatalogue FromDocuments(IEnumerable<string> schemaTexts)
    {
        var documents = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var text in schemaTexts)
        {
            Add(documents, Encoding.UTF8.GetBytes(text), "an inline schema");
        }

        return new SchemaCatalogue(documents);
    }

    /// <summary>Returns a catalogue holding the documents of both catalogues. Ids must be distinct.</summary>
    public SchemaCatalogue Combine(SchemaCatalogue other)
    {
        var documents = new Dictionary<string, byte[]>(_documents, StringComparer.Ordinal);
        foreach (var (id, bytes) in other._documents)
        {
            if (!documents.TryAdd(id, bytes))
            {
                throw new InvalidOperationException($"Schema id '{id}' exists in both catalogues.");
            }
        }

        return new SchemaCatalogue(documents);
    }

    /// <summary>The parsed schema documents by id, for the portable-subset lint.</summary>
    public IEnumerable<KeyValuePair<string, ContentJsonObject>> Parsed() =>
        _documents.OrderBy(d => d.Key, StringComparer.Ordinal)
            .Select(d => new KeyValuePair<string, ContentJsonObject>(d.Key, (ContentJsonObject)ContentJsonReader.Read(d.Value).Root!));

    private static void Add(Dictionary<string, byte[]> documents, byte[] bytes, string origin)
    {
        var read = ContentJsonReader.Read(bytes);
        if (read.Root is not ContentJsonObject root)
        {
            throw new InvalidOperationException($"{origin} is not a valid schema document: {read.Error?.Message ?? "the root is not an object"}");
        }

        var id = root.GetString("$id") ?? throw new InvalidOperationException($"{origin} declares no $id.");
        if (!documents.TryAdd(id, bytes))
        {
            throw new InvalidOperationException($"Schema id '{id}' is declared twice ({origin}).");
        }
    }
}
