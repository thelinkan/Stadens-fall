using System.Text.RegularExpressions;
using Corvus.Text.Json;
using Corvus.Text.Json.RuntimeEvaluator;
using Corvus.Text.Json.Validator;

namespace StadensFall.Content.Schema;

/// <summary>
/// <see cref="ISchemaValidator"/> backed by Corvus.Text.Json.Validator (docs/dependency-register.md 2.2). This is the only class that uses the library.
/// Configuration is fixed: draft 2020-12, no file system or network resolution (every referenced document comes from the
/// <see cref="SchemaCatalogue"/>), no run-time IL generation, and a 1 second regular-expression timeout. A timeout or any evaluation failure
/// is reported as a violation and never as "valid".
/// </summary>
public sealed class CorvusSchemaValidator : ISchemaValidator
{
    /// <summary>Keywords of the portable subset (contracts section 6). Only these can name a failing keyword in a violation.</summary>
    public static IReadOnlySet<string> PortableKeywords { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "type", "properties", "required", "additionalProperties", "enum", "const", "pattern", "minimum", "maximum",
        "minLength", "maxLength", "items", "prefixItems", "minItems", "maxItems", "uniqueItems", "oneOf", "$ref", "$defs",
    };

    // The keywords whose failure is a leaf failure. "properties", "$ref" and "$defs" only wrap other failures.
    private static readonly HashSet<string> LeafKeywords = new(PortableKeywords.Except(["properties", "$ref", "$defs"]), StringComparer.Ordinal);

    private readonly SchemaCatalogue _catalogue;
    private readonly JsonSchema.Options _options;
    private readonly Dictionary<string, JsonSchema> _compiled = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public CorvusSchemaValidator(SchemaCatalogue catalogue)
    {
        _catalogue = catalogue;
        JsonSchemaDocumentResolver resolver = (string uri, out ReadOnlyMemory<byte> utf8) =>
        {
            var hash = uri.IndexOf('#', StringComparison.Ordinal);
            return catalogue.TryGetDocument(hash >= 0 ? uri[..hash] : uri, out utf8);
        };

        _options = new JsonSchema.Options(
            additionalSchemaFiles: null,
            alwaysAssertFormat: true,
            defaultDialect: JsonSchemaDialect.Draft202012,
            allowFileSystemAndHttpResolution: false,
            additionalDocumentResolver: resolver,
            codeGeneration: JsonSchemaCodeGeneration.Disabled,
            regexMatchTimeout: TimeSpan.FromSeconds(1));
    }

    /// <summary>The configured run-time code generation mode name, for tests that assert the fixed configuration.</summary>
    public string CodeGenerationMode => _options.CodeGeneration.ToString();

    /// <summary>True when file system and network resolution of referenced schemas is allowed. Always false.</summary>
    public bool AllowsExternalResolution => _options.AllowFileSystemAndHttpResolution;

    public bool HasSchema(string schemaId) => _catalogue.TryGetDocument(schemaId, out _);

    public SchemaValidationOutcome Validate(string schemaId, ReadOnlyMemory<byte> utf8Json)
    {
        var schema = Compile(schemaId);
        using var collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Detailed);
        bool valid;
        try
        {
            valid = schema.Validate(utf8Json, collector);
        }
        catch (RegexMatchTimeoutException)
        {
            return OneViolation("", "pattern", "Evaluating a regular expression of the schema exceeded the time limit.", "");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return OneViolation("", "$document", $"The document could not be evaluated: {exception.GetType().Name}.", "");
        }

        if (valid)
        {
            return SchemaValidationOutcome.Valid;
        }

        var violations = new SortedDictionary<(string Pointer, string Keyword, string SchemaLocation), SchemaViolation>(
            Comparer<(string, string, string)>.Create(static (a, b) =>
            {
                var c = string.CompareOrdinal(a.Item1, b.Item1);
                if (c != 0)
                {
                    return c;
                }

                c = string.CompareOrdinal(a.Item2, b.Item2);
                return c != 0 ? c : string.CompareOrdinal(a.Item3, b.Item3);
            }));
        foreach (var result in collector.EnumerateResults())
        {
            if (result.IsMatch)
            {
                continue;
            }

            var schemaLocation = result.GetSchemaEvaluationLocationText();
            var keyword = LeafKeywordOf(schemaLocation);
            if (keyword is null)
            {
                continue;
            }

            var pointer = result.GetDocumentEvaluationLocationText();
            var message = result.GetMessageText();
            var key = (pointer, keyword, schemaLocation);
            if (!violations.TryGetValue(key, out var existing) || (existing.Message.Length == 0 && message.Length > 0))
            {
                violations[key] = new SchemaViolation(pointer, keyword, message.Length > 0 ? message : $"The keyword '{keyword}' failed.", schemaLocation);
            }
        }

        // A failure that no portable keyword explains must still never read as valid.
        return violations.Count > 0
            ? new SchemaValidationOutcome(violations.Values.ToList())
            : OneViolation("", "$schema", "The document does not match the schema.", "");
    }

    private JsonSchema Compile(string schemaId)
    {
        lock (_gate)
        {
            if (_compiled.TryGetValue(schemaId, out var cached))
            {
                return cached;
            }

            if (!_catalogue.TryGetDocument(schemaId, out _))
            {
                throw new ArgumentException($"Unknown schema id '{schemaId}'.", nameof(schemaId));
            }

            try
            {
                // refreshCache: the library cache is process-wide and keyed by URI, so a catalogue with other content under the same id must win.
                var compiled = JsonSchema.FromUri(schemaId, _options, refreshCache: true);
                _compiled[schemaId] = compiled;
                return compiled;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                throw new InvalidOperationException($"Schema '{schemaId}' could not be compiled: {exception.Message}", exception);
            }
        }
    }

    /// <summary>
    /// The failing keyword of a schema location, or null when the location ends in a wrapper (a property name, an index, <c>$ref</c> or the root).
    /// The walk skips the name after <c>properties</c> and <c>$defs</c> and the index after <c>prefixItems</c> and <c>oneOf</c>, so a property that
    /// happens to be called <c>type</c> is never mistaken for the keyword.
    /// </summary>
    internal static string? LeafKeywordOf(string schemaLocation)
    {
        if (schemaLocation.Length == 0)
        {
            return null;
        }

        var segments = schemaLocation.TrimStart('/').Split('/');
        var i = 0;
        string? last = null;
        while (i < segments.Length)
        {
            var segment = segments[i];
            if (segment is "prefixItems" or "oneOf" && i == segments.Length - 1)
            {
                last = segment;
                i++;
            }
            else if (segment is "properties" or "$defs" or "prefixItems" or "oneOf")
            {
                i += 2;
                last = null;
            }
            else
            {
                last = segment;
                i++;
            }
        }

        return last is not null && LeafKeywords.Contains(last) ? last : null;
    }

    private static SchemaValidationOutcome OneViolation(string pointer, string keyword, string message, string schemaLocation) =>
        new([new SchemaViolation(pointer, keyword, message, schemaLocation)]);
}
