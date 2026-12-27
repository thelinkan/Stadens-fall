using StadensFall.Content.Json;

namespace StadensFall.Content.Schema;

/// <summary>
/// Checks that a schema document uses only the portable subset of content contracts section 6 and the schema-lint rules of section 5.1:
/// the 2020-12 dialect declaration, <c>urn:stadensfall:content:v&lt;n&gt;:</c> ids, no remote <c>$ref</c>, every object schema deciding
/// <c>additionalProperties</c> explicitly, and decimal fields declaring <c>x-sf-scale</c> without integer types.
/// The <c>x-sf-*</c> annotations carry no validation power here. The semantic layers implement them (task 2.9).
/// </summary>
public static class PortableSubsetLint
{
    private static readonly HashSet<string> Annotations = new(StringComparer.Ordinal)
    {
        "$schema", "$id", "$comment", "title", "description",
    };

    /// <returns>One English message per finding. Empty when the schema is clean.</returns>
    public static IReadOnlyList<string> Check(ContentJsonObject schema)
    {
        var findings = new List<string>();
        if (schema.GetString("$schema") != SchemaIds.Draft202012)
        {
            findings.Add($"/$schema must be '{SchemaIds.Draft202012}'.");
        }

        var id = schema.GetString("$id");
        if (id is null || !id.StartsWith("urn:stadensfall:content:v", StringComparison.Ordinal))
        {
            findings.Add("/$id must be a urn:stadensfall:content:v<n>:<name> URN.");
        }

        Walk(schema, string.Empty, findings);
        return findings;
    }

    // Contracts 5.2 rule 4: the schema marks each array ordered or set. A set of objects names the member that sorts it (x-sf-key).
    private static void CheckArrayOrder(ContentJsonObject schema, string pointer, List<string> findings)
    {
        var order = schema.Get("x-sf-array");
        var key = schema.Get("x-sf-key");
        if (schema.GetString("type") == "array")
        {
            switch (order)
            {
                case null:
                    findings.Add($"{pointer}: an array schema must declare x-sf-array, \"ordered\" or \"set\" (contracts 5.2).");
                    break;
                case ContentJsonString { Value: "ordered" }:
                    break;
                case ContentJsonString { Value: "set" }:
                    if (schema.GetObject("items") is { } items && items.GetString("type") == "object" && key is not ContentJsonString)
                    {
                        findings.Add($"{pointer}: a set of objects must name its sort member with x-sf-key.");
                    }

                    break;
                default:
                    findings.Add($"{pointer}: x-sf-array must be \"ordered\" or \"set\".");
                    break;
            }
        }
        else if (order is not null)
        {
            findings.Add($"{pointer}: x-sf-array is only allowed on an array schema.");
        }

        if (key is not null && (key is not ContentJsonString || order is not ContentJsonString { Value: "set" }))
        {
            findings.Add($"{pointer}: x-sf-key must be a member name and is only allowed together with x-sf-array \"set\".");
        }
    }

    private static void Walk(ContentJsonValue node, string pointer, List<string> findings)
    {
        if (node is ContentJsonBoolean)
        {
            return;
        }

        if (node is not ContentJsonObject schema)
        {
            findings.Add($"{pointer}: a subschema must be an object or a boolean.");
            return;
        }

        foreach (var (keyword, value) in schema.Members)
        {
            var here = pointer + "/" + keyword;
            if (Annotations.Contains(keyword) || keyword.StartsWith("x-sf-", StringComparison.Ordinal))
            {
                continue;
            }

            if (!CorvusSchemaValidator.PortableKeywords.Contains(keyword))
            {
                findings.Add($"{here}: keyword '{keyword}' is outside the portable subset.");
                continue;
            }

            switch (keyword)
            {
                case "properties" or "$defs":
                    if (value is ContentJsonObject named)
                    {
                        foreach (var (name, child) in named.Members)
                        {
                            Walk(child, here + "/" + name, findings);
                        }
                    }
                    else
                    {
                        findings.Add($"{here}: must be an object.");
                    }

                    break;
                case "items" or "additionalProperties":
                    Walk(value, here, findings);
                    break;
                case "prefixItems" or "oneOf":
                    if (value is ContentJsonArray list)
                    {
                        for (var i = 0; i < list.Items.Count; i++)
                        {
                            Walk(list.Items[i], here + "/" + i, findings);
                        }
                    }
                    else
                    {
                        findings.Add($"{here}: must be an array.");
                    }

                    break;
                case "$ref":
                    if (value is not ContentJsonString reference
                        || !(reference.Value.StartsWith('#') || reference.Value.StartsWith("urn:stadensfall:content:v", StringComparison.Ordinal)))
                    {
                        findings.Add($"{here}: only local and urn:stadensfall:content references are allowed (no network or file references).");
                    }

                    break;
            }
        }

        if ((schema.Get("properties") is not null || schema.GetString("type") == "object") && schema.Get("additionalProperties") is null)
        {
            findings.Add($"{pointer}: an object schema must set additionalProperties explicitly (false unless it is deliberately open).");
        }

        CheckArrayOrder(schema, pointer, findings);

        if (schema.GetString("x-sf-type") == "decimal")
        {
            if (schema.Get("x-sf-scale") is not ContentJsonNumber { IsIntegerToken: true } scale || scale.AsInt64() is < 1 or > ContentJsonNumber.MaxFractionDigits)
            {
                findings.Add($"{pointer}: a decimal field needs x-sf-scale, an integer from 1 to {ContentJsonNumber.MaxFractionDigits}.");
            }

            if (schema.GetString("type") == "integer")
            {
                findings.Add($"{pointer}: x-sf-type decimal must not be combined with type integer.");
            }
        }
    }
}
