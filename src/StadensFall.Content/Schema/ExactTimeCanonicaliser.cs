using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Validation;
using StadensFall.Core.Time;

namespace StadensFall.Content.Schema;

/// <summary>
/// The canonical print of exact times (content contracts 5.2 rule 7 and 7.4, implemented at task 2.14, Owner decision 2026-12-29).
/// An exact time is written as Stockholm local time with the offset in force at that instant, never <c>Z</c>: seconds are always present, the fraction is omitted
/// when it is zero and otherwise has exactly three digits. Equivalent valid spellings of one instant (<c>Z</c>, the Stockholm offset, a fraction with or without
/// trailing zeros) therefore give byte-identical output. An ambiguous local time (the repeated autumn hour) keeps the offset that belongs to its instant.
/// <para>
/// Only <b>schema-identified</b> exact time values are changed: a string whose schema carries <c>x-sf-type</c> <c>instant</c> (also inside the <c>exact</c>, <c>approx.center</c> and
/// <c>between</c> forms of a <c>time_value</c>) and a <c>time_bound</c> in its instant form. Ordinary text, the <c>date</c>, <c>month</c> and <c>year</c> forms, a date-form
/// <c>time_bound</c>, <c>tolerance_minutes</c> and any text that merely looks like a timestamp are never touched.
/// </para>
/// <para>
/// An invalid authored value is never corrected: it is reported with the code of <see cref="InstantParser"/> (<c>SFC-SCHEMA-005</c> to <c>SFC-SCHEMA-008</c>) and stays as it is,
/// and the caller produces no canonical output for a file with a finding.
/// </para>
/// </summary>
internal sealed class ExactTimeCanonicaliser(SchemaOrder schemas, ICivilTimeRules time)
{
    private readonly SchemaGraph _graph = schemas.Graph;

    /// <summary>
    /// Returns a copy of the definition file <paramref name="root"/> (<c>{ "definitions": [...] }</c>) in which every schema-identified exact time is canonical.
    /// Findings of invalid values are added to <paramref name="findings"/> and the value is left as authored.
    /// </summary>
    public ContentJsonObject Rewrite(ContentJsonObject root, string envelopeSchemaId, DiagnosticLocation location, List<Diagnostic> findings, int schemaVersion = 1)
    {
        if (!_graph.TryGetRoot(envelopeSchemaId, out var envelope))
        {
            return root;
        }

        var members = new List<KeyValuePair<string, ContentJsonValue>>();
        foreach (var (name, value) in root.Members)
        {
            if (name == "definitions" && value is ContentJsonArray definitions)
            {
                var items = new List<ContentJsonValue>();
                for (var i = 0; i < definitions.Items.Count; i++)
                {
                    items.Add(definitions.Items[i] is ContentJsonObject definition
                        ? Walk(definition, schemas.DefinitionSchemas(envelope, definition, schemaVersion).ToList(), $"/definitions/{i}", location, findings)
                        : definitions.Items[i]);
                }

                members.Add(new(name, new ContentJsonArray(items)));
            }
            else
            {
                members.Add(new(name, value));
            }
        }

        return new ContentJsonObject(members);
    }

    private ContentJsonValue Walk(ContentJsonValue value, IReadOnlyList<SchemaNode> nodes, string pointer, DiagnosticLocation location, List<Diagnostic> findings)
    {
        switch (value)
        {
            case ContentJsonObject obj:
                return new ContentJsonObject(obj.Members.Select(member => new KeyValuePair<string, ContentJsonValue>(
                    member.Key,
                    Walk(member.Value, nodes.SelectMany(n => _graph.Property(n, member.Key)).ToList(), pointer + "/" + ContentJsonReader.EscapePointerToken(member.Key), location, findings))));
            case ContentJsonArray array:
                var items = new List<ContentJsonValue>(array.Items.Count);
                for (var i = 0; i < array.Items.Count; i++)
                {
                    var index = i;
                    items.Add(Walk(array.Items[i], nodes.SelectMany(n => _graph.Item(n, index)).ToList(), pointer + "/" + i, location, findings));
                }

                return new ContentJsonArray(items);
            case ContentJsonString text when IsExactTime(text.Value, nodes):
                return Canonical(text, pointer, location, findings);
            default:
                return value;
        }
    }

    private bool IsExactTime(string text, IReadOnlyList<SchemaNode> nodes)
    {
        var types = nodes.Select(n => _graph.Annotation(n, "x-sf-type")).OfType<ContentJsonString>().Select(s => s.Value).ToList();
        // A time_bound is a date (ten characters, the start of that local day) or an instant. Only the instant form is an exact time.
        return types.Contains("instant", StringComparer.Ordinal) || (types.Contains("time_bound", StringComparer.Ordinal) && text.Length != 10);
    }

    private ContentJsonValue Canonical(ContentJsonString text, string pointer, DiagnosticLocation location, List<Diagnostic> findings)
    {
        var parsed = InstantParser.Parse(text.Value, time);
        if (!parsed.Succeeded)
        {
            findings.Add(Diagnostic.Create(parsed.Code!, parsed.Message!, location with { Pointer = pointer }));
            return text;
        }

        return new ContentJsonString(Print(parsed.Instant!.Value, time));
    }

    /// <summary>The canonical text of an instant: Stockholm local time of the pinned rules and its offset (contracts 7.4).</summary>
    public static string Print(WorldInstant instant, ICivilTimeRules rules) =>
        rules.ToLocal(instant) + rules.OffsetAt(instant).ToString();
}
