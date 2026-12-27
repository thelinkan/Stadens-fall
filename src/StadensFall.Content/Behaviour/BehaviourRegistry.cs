using System.Text;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Schema;

namespace StadensFall.Content.Behaviour;

public enum BehaviourCategory
{
    Condition,
    Trigger,
    Effect,
}

/// <summary>
/// A typed behaviour as data: a type name and parameters validated against the parameter schema that the engine registered for that type.
/// There is no scripting host, no expression language, no delegate and no code in content (R21.1, R21.2): a behaviour is only ever
/// a name plus parameters, and the engine owns what each name means.
/// </summary>
public abstract class TypedBehaviour
{
    private protected TypedBehaviour(string type, ContentJsonObject parameters)
    {
        Type = type;
        Parameters = parameters;
    }

    public string Type { get; }

    public ContentJsonObject Parameters { get; }

    public abstract BehaviourCategory Category { get; }
}

public sealed class TypedCondition(string type, ContentJsonObject parameters) : TypedBehaviour(type, parameters)
{
    public override BehaviourCategory Category => BehaviourCategory.Condition;
}

public sealed class TypedTrigger(string type, ContentJsonObject parameters) : TypedBehaviour(type, parameters)
{
    public override BehaviourCategory Category => BehaviourCategory.Trigger;
}

public sealed class TypedEffect(string type, ContentJsonObject parameters) : TypedBehaviour(type, parameters)
{
    public override BehaviourCategory Category => BehaviourCategory.Effect;
}

/// <summary>
/// The engine-side description of one typed behaviour: its category, name and the closed parameter schema (portable subset). The engine registers
/// descriptors for the mechanics it really implements (later tasks). Nothing is registered by default, so no behaviour is invented here.
/// </summary>
/// <param name="TypeName">Lowercase snake_case name used in content.</param>
/// <param name="ParametersSchemaJson">A closed object schema (<c>additionalProperties: false</c>) whose <c>$id</c> equals <see cref="BehaviourRegistry.SchemaIdOf"/>.</param>
/// <param name="RequiredCapability">Optional engine capability id that must be present for the behaviour to be usable.</param>
public sealed record BehaviourTypeDescriptor(BehaviourCategory Category, string TypeName, string ParametersSchemaJson, string? RequiredCapability = null);

public sealed class BehaviourParseResult
{
    internal BehaviourParseResult(TypedBehaviour? behaviour, IReadOnlyList<Diagnostic> diagnostics)
    {
        Behaviour = behaviour;
        Diagnostics = diagnostics;
    }

    public TypedBehaviour? Behaviour { get; }

    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public bool Succeeded => Behaviour is not null;
}

/// <summary>
/// Registry and parser of typed conditions, triggers and effects (design section 13, R21.1, R21.2). The form in content is exactly
/// <c>{ "type": "&lt;name&gt;", "parameters": { ... } }</c>. An unknown type, an unknown member or parameters that do not satisfy the registered schema
/// are diagnostics. Parameter schemas are validated with the schema-validation abstraction and are linted to the portable subset.
/// </summary>
public sealed class BehaviourRegistry
{
    private readonly Dictionary<(BehaviourCategory, string), BehaviourTypeDescriptor> _descriptors = [];
    private CorvusSchemaValidator? _validator;

    public static string SchemaIdOf(BehaviourCategory category, string typeName) =>
        $"urn:stadensfall:content:v1:behaviour:{category.ToString().ToLowerInvariant()}:{typeName}";

    public IReadOnlyCollection<BehaviourTypeDescriptor> Descriptors => _descriptors.Values;

    public BehaviourRegistry Register(BehaviourTypeDescriptor descriptor)
    {
        if (!IsValidTypeName(descriptor.TypeName))
        {
            throw new ArgumentException($"'{descriptor.TypeName}' is not a lowercase snake_case behaviour name.", nameof(descriptor));
        }

        if (_descriptors.ContainsKey((descriptor.Category, descriptor.TypeName)))
        {
            throw new ArgumentException($"Behaviour {descriptor.Category} '{descriptor.TypeName}' is already registered.", nameof(descriptor));
        }

        var read = ContentJsonReader.Read(Encoding.UTF8.GetBytes(descriptor.ParametersSchemaJson));
        if (read.Root is not ContentJsonObject schema)
        {
            throw new ArgumentException($"The parameter schema of '{descriptor.TypeName}' is not valid content JSON: {read.Error?.Message}", nameof(descriptor));
        }

        var findings = PortableSubsetLint.Check(schema).ToList();
        if (schema.GetString("$id") != SchemaIdOf(descriptor.Category, descriptor.TypeName))
        {
            findings.Add($"$id must be '{SchemaIdOf(descriptor.Category, descriptor.TypeName)}'.");
        }

        if (schema.GetString("type") != "object" || schema.Get("additionalProperties") is not ContentJsonBoolean { Value: false })
        {
            findings.Add("the parameter schema must be an object schema with additionalProperties: false.");
        }

        if (findings.Count > 0)
        {
            throw new ArgumentException($"The parameter schema of '{descriptor.TypeName}' is not acceptable: {string.Join(" ", findings)}", nameof(descriptor));
        }

        _descriptors.Add((descriptor.Category, descriptor.TypeName), descriptor);
        _validator = null;
        return this;
    }

    public bool TryGetDescriptor(BehaviourCategory category, string typeName, out BehaviourTypeDescriptor descriptor) =>
        _descriptors.TryGetValue((category, typeName), out descriptor!);

    /// <summary>Parses one behaviour of the given category. <paramref name="location"/> names where the behaviour sits (its pointer is extended for member diagnostics).</summary>
    public BehaviourParseResult Parse(BehaviourCategory category, ContentJsonValue node, DiagnosticLocation location)
    {
        var diagnostics = new List<Diagnostic>();
        string At(string suffix) => (location.Pointer ?? string.Empty) + suffix;
        void Error(string code, string pointer, string message) => diagnostics.Add(Diagnostic.Create(code, message, location with { Pointer = pointer }));

        if (node is not ContentJsonObject obj)
        {
            Error(DiagnosticCodes.SchemaViolation, At(string.Empty), $"A typed {category.ToString().ToLowerInvariant()} must be an object with 'type' and 'parameters'.");
            return new BehaviourParseResult(null, diagnostics);
        }

        foreach (var (name, _) in obj.Members.Where(m => m.Key is not ("type" or "parameters")))
        {
            Error(DiagnosticCodes.SchemaNullOrUnknownMember, At("/" + ContentJsonReader.EscapePointerToken(name)), $"Unknown member '{name}'. A typed behaviour has only 'type' and 'parameters'.");
        }

        var typeName = obj.GetString("type");
        if (typeName is null)
        {
            Error(DiagnosticCodes.SchemaViolation, At("/type"), "A typed behaviour needs a string member 'type'.");
        }

        if (obj.Get("parameters") is not ContentJsonObject parameters)
        {
            Error(DiagnosticCodes.SchemaViolation, At("/parameters"), "A typed behaviour needs an object member 'parameters' (it may be empty).");
            return new BehaviourParseResult(null, diagnostics);
        }

        if (typeName is null || diagnostics.Count > 0)
        {
            return new BehaviourParseResult(null, diagnostics);
        }

        if (!_descriptors.ContainsKey((category, typeName)))
        {
            Error(DiagnosticCodes.SchemaViolation, At("/type"), $"Unknown typed {category.ToString().ToLowerInvariant()} '{typeName}'. Only behaviours that the engine registers exist. Content cannot define code.");
            return new BehaviourParseResult(null, diagnostics);
        }

        var outcome = Validator().Validate(SchemaIdOf(category, typeName), CanonicalJsonPrinter.Print(parameters));
        foreach (var violation in outcome.Violations)
        {
            Error(DiagnosticCodes.SchemaViolation, At("/parameters" + violation.Pointer), $"{violation.Keyword}: {violation.Message}");
        }

        if (diagnostics.Count > 0)
        {
            return new BehaviourParseResult(null, diagnostics);
        }

        TypedBehaviour behaviour = category switch
        {
            BehaviourCategory.Condition => new TypedCondition(typeName, parameters),
            BehaviourCategory.Trigger => new TypedTrigger(typeName, parameters),
            _ => new TypedEffect(typeName, parameters),
        };
        return new BehaviourParseResult(behaviour, diagnostics);
    }

    private CorvusSchemaValidator Validator() =>
        _validator ??= new CorvusSchemaValidator(SchemaCatalogue.FromDocuments(_descriptors.Values.Select(d => d.ParametersSchemaJson)));

    private static bool IsValidTypeName(string name) =>
        name.Length is > 0 and <= 64 && name[0] is >= 'a' and <= 'z' && name.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_');
}
