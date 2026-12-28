using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;

namespace StadensFall.Content.Schema;

/// <summary>
/// Schema-aware number tokens (contracts 5.1, Owner clarification B). The reader has already checked the token grammar. This check decides, from the
/// schema, whether a field holds an integer or a decimal:
/// <list type="bullet">
/// <item>a field is integer-only unless its schema declares <c>"x-sf-type": "decimal"</c>, so <c>1.0</c> and <c>2.50</c> are rejected for an integer field
/// (JSON Schema <c>type: integer</c> alone would accept <c>1.0</c>), also where no schema describes the field;</item>
/// <item>a decimal field has an effective scale of at most <c>x-sf-scale</c>. The effective scale is the number of fractional digits after trailing zeros are removed, so
/// <c>1.5</c>, <c>1.50</c> and <c>1.5000</c> are equal for scale 1 and print as <c>1.5</c>, while <c>1.51</c> is rejected and never rounded;</item>
/// </list>
/// Violations are <c>SFC-SCHEMA-010</c>. The check reads tokens as text and never converts to a floating-point type. Ranges (<c>minimum</c>,
/// <c>maximum</c>) stay with the schema library.
/// </summary>
public sealed class SchemaNumbers
{
    private readonly SchemaOrder _schemas;

    public SchemaNumbers(SchemaOrder schemas) => _schemas = schemas;

    /// <summary>Checks a document that is described from its root by <paramref name="schemaId"/> (for example the manifest).</summary>
    public IReadOnlyList<Diagnostic> CheckDocument(ContentJsonObject root, string schemaId, DiagnosticLocation location)
    {
        var findings = new List<Diagnostic>();
        IReadOnlyList<SchemaNode> start = _schemas.Graph.TryGetRoot(schemaId, out var node) ? [node] : [];
        Walk(root, start, string.Empty, location, findings);
        return findings;
    }

    /// <summary>Checks a definition file: each definition is described by the envelope schema and, if the catalogue has one, by the schema of its kind.</summary>
    public IReadOnlyList<Diagnostic> CheckDefinitionFile(ContentJsonObject root, string envelopeSchemaId, DiagnosticLocation location, int schemaVersion = 1)
    {
        var findings = new List<Diagnostic>();
        if (!_schemas.Graph.TryGetRoot(envelopeSchemaId, out var envelope) || root.GetArray("definitions") is not { } definitions)
        {
            return findings;
        }

        for (var i = 0; i < definitions.Items.Count; i++)
        {
            if (definitions.Items[i] is ContentJsonObject definition)
            {
                Walk(definition, _schemas.DefinitionSchemas(envelope, definition, schemaVersion).ToList(), $"/definitions/{i}", location, findings);
            }
        }

        return findings;
    }

    private void Walk(ContentJsonValue value, IReadOnlyList<SchemaNode> schemas, string pointer, DiagnosticLocation location, List<Diagnostic> findings)
    {
        var graph = _schemas.Graph;
        switch (value)
        {
            case ContentJsonObject obj:
                foreach (var (name, child) in obj.Members)
                {
                    var childSchemas = schemas.SelectMany(s => graph.Property(s, name)).ToList();
                    Walk(child, childSchemas, pointer + "/" + ContentJsonReader.EscapePointerToken(name), location, findings);
                }

                break;
            case ContentJsonArray array:
                for (var i = 0; i < array.Items.Count; i++)
                {
                    var index = i;
                    var childSchemas = schemas.SelectMany(s => graph.Item(s, index)).ToList();
                    Walk(array.Items[i], childSchemas, pointer + "/" + i, location, findings);
                }

                break;
            case ContentJsonNumber number:
                CheckNumber(number, schemas, pointer, location, findings);
                break;
        }
    }

    /// <summary>The number of fractional digits after removing trailing zeros (contracts 5.1 rule 1). An integer token and a token such as <c>2.000</c> have scale 0.</summary>
    public static int EffectiveScale(ContentJsonNumber number)
    {
        var point = number.Token.IndexOf('.', StringComparison.Ordinal);
        // TrimEnd('0') never removes the decimal point, so the result is at least point + 1 and the scale is never negative.
        return point < 0 ? 0 : number.Token.TrimEnd('0').Length - point - 1;
    }

    private void CheckNumber(ContentJsonNumber number, IReadOnlyList<SchemaNode> schemas, string pointer, DiagnosticLocation location, List<Diagnostic> findings)
    {
        var graph = _schemas.Graph;
        var scales = new List<int>();
        foreach (var schema in schemas)
        {
            if (graph.Annotation(schema, "x-sf-type") is ContentJsonString { Value: "decimal" }
                && graph.Annotation(schema, "x-sf-scale") is ContentJsonNumber { IsIntegerToken: true } scale)
            {
                scales.Add(checked((int)scale.AsInt64()));
            }
        }

        var where = location with { Pointer = pointer };
        if (scales.Count == 0)
        {
            if (!number.IsIntegerToken)
            {
                findings.Add(Diagnostic.Create(
                    DiagnosticCodes.SchemaNumberForm,
                    $"Number '{number.Token}' has a fractional part, but this field is an integer. A field is integer-only unless its schema declares x-sf-type decimal (contracts 5.1).",
                    where));
            }

            return;
        }

        var allowed = scales.Max();
        var digits = EffectiveScale(number);
        if (digits > allowed)
        {
            findings.Add(Diagnostic.Create(
                DiagnosticCodes.SchemaNumberForm,
                $"Number '{number.Token}' has {digits} significant fractional digits, more than x-sf-scale {allowed} (trailing zeros do not count). A value is rejected, never rounded.",
                where));
        }
    }
}
