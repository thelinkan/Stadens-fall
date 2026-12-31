using System.Text.Json;
using StadensFall.Core.Dialogue;

namespace StadensFall.Application.Dialogue;

/// <summary>The outcome of reading the raw model text as a proposal.</summary>
/// <param name="Proposal">The proposal, or null when the text was not usable.</param>
/// <param name="Problem">A developer diagnostic for an unusable text. Never player-facing.</param>
public sealed record ProposalParse(ProposedInterpretation? Proposal, string? Problem)
{
    public bool IsSuccess => Proposal is not null;
}

/// <summary>
/// Reads the raw model text of an interpretation (<see cref="InterpretedQuestion.ModelOutput"/>) into a <see cref="ProposedInterpretation"/> (task 3.5). The text is untrusted.
/// The reader is strict about the shape and bounded in size and depth: one JSON object, optionally wrapped in a Markdown code fence, with a <c>units</c> array. Members it
/// does not know are ignored, because an unknown member can carry no meaning for the engine. Anything else is a failure and nothing is guessed in its place.
/// A syntactically valid proposal is still only a proposal: <see cref="InterpretationValidator"/> decides what is accepted.
/// </summary>
public static class InterpretationProposalParser
{
    /// <summary>The longest model text that is read. A technical bound on parsing work.</summary>
    public const int MaxOutputLength = 32_768;

    private const int MaxCandidates = 8;

    public static ProposalParse Parse(string? modelOutput)
    {
        if (string.IsNullOrWhiteSpace(modelOutput))
        {
            return Fail("The model output is empty.");
        }

        if (modelOutput.Length > MaxOutputLength)
        {
            return Fail("The model output is longer than the limit.");
        }

        var json = StripFence(modelOutput.Trim());
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("units", out var units) || units.ValueKind != JsonValueKind.Array)
            {
                return Fail("The model output has no units array.");
            }

            var parsed = new List<ProposedUnit>();
            foreach (var element in units.EnumerateArray())
            {
                var unit = ReadUnit(element, out var problem);
                if (unit is null)
                {
                    return Fail(problem!);
                }

                parsed.Add(unit);
            }

            return new ProposalParse(new ProposedInterpretation(parsed), null);
        }
        catch (JsonException)
        {
            return Fail("The model output is not valid JSON.");
        }
    }

    private static string StripFence(string text)
    {
        if (!text.StartsWith("```", StringComparison.Ordinal))
        {
            return text;
        }

        var firstLineEnd = text.IndexOf('\n', StringComparison.Ordinal);
        var body = firstLineEnd < 0 ? string.Empty : text[(firstLineEnd + 1)..];
        body = body.TrimEnd();
        return body.EndsWith("```", StringComparison.Ordinal) ? body[..^3].TrimEnd() : body;
    }

    private static ProposalParse Fail(string problem) => new(null, problem);

    private static ProposedUnit? ReadUnit(JsonElement element, out string? problem)
    {
        problem = null;
        if (element.ValueKind != JsonValueKind.Object)
        {
            problem = "A unit is not an object.";
            return null;
        }

        if (!TryString(element, "span", required: true, out var span, out problem)
            || !TryString(element, "intent", required: true, out var intentText, out problem)
            || !TryString(element, "time", required: false, out var time, out problem)
            || !TryBool(element, "clear", defaultValue: true, out var clear, out problem)
            || !TryBool(element, "continues", defaultValue: false, out var continues, out problem))
        {
            return null;
        }

        var intent = intentText switch
        {
            "question" => UnitIntent.Question,
            "assertion" => UnitIntent.Assertion,
            "other" => UnitIntent.Other,
            _ => (UnitIntent?)null,
        };
        if (intent is null)
        {
            problem = "A unit has an unknown intent.";
            return null;
        }

        var references = new List<ProposedReference>();
        if (element.TryGetProperty("refs", out var refs) && refs.ValueKind != JsonValueKind.Null)
        {
            if (refs.ValueKind != JsonValueKind.Array)
            {
                problem = "refs is not an array.";
                return null;
            }

            foreach (var item in refs.EnumerateArray())
            {
                var reference = ReadReference(item, out problem);
                if (reference is null)
                {
                    return null;
                }

                references.Add(reference);
            }
        }

        return new ProposedUnit(span!, intent.Value, clear, continues, time, references);
    }

    private static ProposedReference? ReadReference(JsonElement element, out string? problem)
    {
        problem = null;
        if (element.ValueKind != JsonValueKind.Object)
        {
            problem = "A reference is not an object.";
            return null;
        }

        if (!TryString(element, "mention", required: false, out var mention, out problem)
            || !TryString(element, "how", required: true, out var howText, out problem)
            || !TryString(element, "handle", required: false, out var handle, out problem))
        {
            return null;
        }

        var how = howText switch
        {
            "named" => ReferenceHow.Named,
            "descriptive" => ReferenceHow.Descriptive,
            "pronoun" => ReferenceHow.Pronoun,
            "addressee" => ReferenceHow.Addressee,
            "elided" => ReferenceHow.Elided,
            _ => (ReferenceHow?)null,
        };
        if (how is null)
        {
            problem = "A reference has an unknown how.";
            return null;
        }

        var candidates = new List<string>();
        if (element.TryGetProperty("candidates", out var list) && list.ValueKind != JsonValueKind.Null)
        {
            if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() > MaxCandidates)
            {
                problem = "candidates is not a short array.";
                return null;
            }

            foreach (var item in list.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String)
                {
                    problem = "A candidate is not a string.";
                    return null;
                }

                candidates.Add(item.GetString()!);
            }
        }

        return new ProposedReference(mention, how.Value, handle, candidates);
    }

    private static bool TryString(JsonElement element, string name, bool required, out string? value, out string? problem)
    {
        value = null;
        problem = null;
        if (!element.TryGetProperty(name, out var property) || property.ValueKind == JsonValueKind.Null)
        {
            if (required)
            {
                problem = $"{name} is missing.";
                return false;
            }

            return true;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            problem = $"{name} is not a string.";
            return false;
        }

        value = property.GetString();
        return true;
    }

    private static bool TryBool(JsonElement element, string name, bool defaultValue, out bool value, out string? problem)
    {
        value = defaultValue;
        problem = null;
        if (!element.TryGetProperty(name, out var property) || property.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (property.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            value = property.GetBoolean();
            return true;
        }

        problem = $"{name} is not a boolean.";
        return false;
    }
}
