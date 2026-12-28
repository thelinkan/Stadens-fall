namespace StadensFall.Content.Schema;

/// <summary>
/// One schema failure, expressed without any library type (contracts section 6, "Validation boundary").
/// The loader maps it to an <c>SFC-SCHEMA-001</c> diagnostic naming the keyword and the pointer.
/// </summary>
/// <param name="Pointer">RFC 6901 JSON Pointer of the failing instance location. For <c>required</c> it is the pointer of the absent member.</param>
/// <param name="Keyword">The failing keyword, for example <c>additionalProperties</c> or <c>pattern</c>.</param>
/// <param name="Message">English, developer-facing message.</param>
/// <param name="SchemaLocation">JSON Pointer of the failing keyword inside the schema document.</param>
public sealed record SchemaViolation(string Pointer, string Keyword, string Message, string SchemaLocation);

/// <summary>Result of validating one document. Violations are sorted by (pointer, keyword, schema location), ordinal, and contain no duplicates.</summary>
public sealed class SchemaValidationOutcome
{
    public SchemaValidationOutcome(IReadOnlyList<SchemaViolation> violations) => Violations = violations;

    public IReadOnlyList<SchemaViolation> Violations { get; }

    public bool IsValid => Violations.Count == 0;

    public static SchemaValidationOutcome Valid { get; } = new([]);
}

/// <summary>
/// The schema-validation abstraction (OD-05 Q7). Only the shape of a document is checked here. Identifier existence, kinds, dependencies,
/// time, chronology and the <c>x-sf-*</c> annotations are semantic validation and stay outside (task 2.9). No library type appears in this
/// interface, so the library can be replaced without touching the semantic validators.
/// </summary>
public interface ISchemaValidator
{
    /// <summary>
    /// Validates a document against the schema with the given <c>$id</c>. The document must already have passed the bounded reader
    /// (contracts 5.1). An unknown schema id is a programming error and throws <see cref="ArgumentException"/>.
    /// </summary>
    SchemaValidationOutcome Validate(string schemaId, ReadOnlyMemory<byte> utf8Json);

    /// <summary>True when the validator holds a schema with this <c>$id</c> (for example the schema of a definition kind, <see cref="SchemaIds.ForKind"/>).</summary>
    bool HasSchema(string schemaId);
}
