using System.Collections.Immutable;
using StadensFall.Content.Json;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Content.Loading;

/// <summary>
/// Reads the dialogue members of validated content into Core types (task 3.6, Owner decision 2026-12-31, contracts 3.13): the topic of a <c>proposition</c> (<c>terms</c>, <c>referents</c>), the
/// authored <c>surface</c> fragments of a <c>narrative_entry</c> and the <c>initial_state</c> of a <c>person</c>. It reads only what the schema and the scenario layer have already accepted, so
/// an element that does not parse is skipped and never repaired. It adds nothing that the content does not say, and it decides no disclosure.
/// </summary>
public static class DialogueContentReader
{
    /// <summary>
    /// The topic definition of a proposition, or null when the proposition has no terms (it then cannot be matched by words). <paramref name="kindOf"/> gives the entity kind of a referent
    /// identifier, or null when it is not an entity of a kind a question can refer to.
    /// </summary>
    public static TopicDefinition? ReadTopic(AuthoredId proposition, ContentJsonObject body, Func<string, EntityKind?> kindOf)
    {
        ArgumentNullException.ThrowIfNull(proposition);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(kindOf);
        var terms = (body.GetArray("terms")?.Items.OfType<ContentJsonString>() ?? [])
            .Select(t => t.Value)
            .Where(t => !SwedishText.Words(t).IsEmpty)
            .ToList();
        if (terms.Count == 0)
        {
            return null;
        }

        var referents = new List<EntityId>();
        foreach (var item in body.GetArray("referents")?.Items.OfType<ContentJsonString>() ?? [])
        {
            if (AuthoredId.Parse(item.Value) is { IsSuccess: true } id && kindOf(item.Value) is { } kind)
            {
                referents.Add(EntityId.Authored(kind, id.Value));
            }
        }

        return new TopicDefinition(new PropositionId(proposition), terms, referents, body.GetString("visibility") == "protected");
    }

    /// <summary>The authored surface fragments of a narrative entry, in their authored order. Fragments that do not parse are skipped.</summary>
    public static ImmutableArray<SurfaceFragment> ReadSurface(ContentJsonObject entryBody)
    {
        ArgumentNullException.ThrowIfNull(entryBody);
        var result = new List<SurfaceFragment>();
        foreach (var item in entryBody.GetArray("surface")?.Items.OfType<ContentJsonObject>() ?? [])
        {
            if (AuthoredId.Parse(item.GetString("proposition")) is { IsSuccess: true } proposition
                && item.GetString("text") is { } text
                && !string.IsNullOrWhiteSpace(text))
            {
                result.Add(new SurfaceFragment(
                    new Assertion(new PropositionId(proposition.Value), item.GetString("polarity") == "denies" ? Polarity.Denies : Polarity.Affirms),
                    text,
                    item.Get("optional") is ContentJsonBoolean { Value: true }));
            }
        }

        return [.. result];
    }

    /// <summary>
    /// The certainty that the speaker expresses in the statement of a narrative entry (<c>stated_certainty</c>, Owner decision 2027-01-01, contracts 3.13), or null when none is authored (the recorded
    /// default applies). A value that is not one of the four levels is skipped and never repaired: the schema has already refused it. It reads nothing else of the entry, so it can never be derived
    /// from the mode or the truth of the assertion.
    /// </summary>
    public static Certainty? ReadStatedCertainty(ContentJsonObject entryBody)
    {
        ArgumentNullException.ThrowIfNull(entryBody);
        return entryBody.GetString("stated_certainty") switch
        {
            "low" => Certainty.Low,
            "medium" => Certainty.Medium,
            "high" => Certainty.High,
            "certain" => Certainty.Certain,
            _ => null,
        };
    }

    /// <summary>
    /// The typed disclosure condition of a narrative entry (task 3.12, Owner decision 2027-01-01, contracts 3.13), or null when the entry has no <c>condition</c> member. It is FAIL CLOSED:
    /// a condition that does not read (an unknown type, a missing member, an unparseable identifier, an unknown kind, more than the depth limit) becomes
    /// <see cref="DisclosureCondition.Unevaluable"/>, never null, because null would make the entry unconditional and open it. The schema and the scenario layer have already refused such a condition,
    /// so this only guards what they did not see. <paramref name="kindOf"/> gives the entity kind of an evidence source identifier.
    /// </summary>
    public static DisclosureCondition? ReadCondition(ContentJsonObject entryBody, Func<string, EntityKind?> kindOf)
    {
        ArgumentNullException.ThrowIfNull(entryBody);
        ArgumentNullException.ThrowIfNull(kindOf);
        return entryBody.Get("condition") is not { } node ? null : Read(node, kindOf, 1);
    }

    /// <summary>
    /// The earlier account that a narrative entry explicitly replaces (<c>replaces</c>, task 3.12, Owner decision 2027-01-01, contracts 3.13), or null when the member is absent or is not an
    /// identifier (the schema refuses the latter). Null means that the entry replaces nothing, so it never removes another entry.
    /// </summary>
    public static PniEntryId? ReadReplaces(ContentJsonObject entryBody)
    {
        ArgumentNullException.ThrowIfNull(entryBody);
        return AuthoredId.Parse(entryBody.GetString("replaces")) is { IsSuccess: true } id ? new PniEntryId(id.Value) : null;
    }

    private static DisclosureCondition Read(ContentJsonValue node, Func<string, EntityKind?> kindOf, int depth)
    {
        var unreadable = new DisclosureCondition.Unevaluable("The condition does not read.");
        if (depth > DisclosureCondition.MaxDepth || node is not ContentJsonObject obj || obj.GetObject("parameters") is not { } parameters)
        {
            return unreadable;
        }

        switch (obj.GetString("type"))
        {
            case "presented_evidence":
                if (parameters.GetObject("origin") is not { } origin)
                {
                    return unreadable;
                }

                EvidenceOrigin? read = null;
                if (origin.GetString("source") is { } source && AuthoredId.Parse(source) is { IsSuccess: true } sourceId && kindOf(source) is { } kind)
                {
                    read = new EvidenceOrigin.Source(EntityId.Authored(kind, sourceId.Value));
                }
                else if (origin.GetString("archive_entry") is { } archive && AuthoredId.Parse(archive) is { IsSuccess: true } archiveId)
                {
                    read = new EvidenceOrigin.ArchiveEntry(Core.Archive.ArchiveEntryId.Authored(archiveId.Value));
                }

                if (read is null)
                {
                    return unreadable;
                }

                if (parameters.Get("area") is null)
                {
                    return new DisclosureCondition.PresentedEvidence(read);
                }

                return AuthoredId.Parse(parameters.GetString("area")) is { IsSuccess: true } area
                    ? new DisclosureCondition.PresentedEvidence(read, new Core.Investigation.CaptureAreaId(area.Value))
                    : unreadable;
            case "event_occurred":
                return AuthoredId.Parse(parameters.GetString("event")) is { IsSuccess: true } eventId
                    ? new DisclosureCondition.EventOccurred(new EventId(EntityIdentity.From(eventId.Value)))
                    : unreadable;
            case "prior_statement":
                return AuthoredId.Parse(parameters.GetString("entry")) is { IsSuccess: true } entryId
                    ? new DisclosureCondition.PriorStatement(new PniEntryId(entryId.Value))
                    : unreadable;
            case "presented_statement":
                return AuthoredId.Parse(parameters.GetString("entry")) is { IsSuccess: true } shownId
                    ? new DisclosureCondition.PresentedStatement(new PniEntryId(shownId.Value))
                    : unreadable;
            case "all" or "any":
                if (parameters.GetArray("operands") is not { } operands)
                {
                    return unreadable;
                }

                var children = ImmutableArray.CreateBuilder<DisclosureCondition>();
                foreach (var item in operands.Items)
                {
                    children.Add(Read(item, kindOf, depth + 1));
                }

                return obj.GetString("type") == "all"
                    ? new DisclosureCondition.AllOf(children.ToImmutable())
                    : new DisclosureCondition.AnyOf(children.ToImmutable());
            default:
                return unreadable;
        }
    }

    /// <summary>The authored starting levels of a person, or null when the person has none (the neutral default applies).</summary>
    public static AuthoredInitialState? ReadInitialState(ContentJsonObject personBody)
    {
        ArgumentNullException.ThrowIfNull(personBody);
        if (personBody.GetObject("initial_state") is not { } state)
        {
            return null;
        }

        int? Level(string name) => state.Get(name) is ContentJsonNumber number && number.AsInt64() is >= 0 and <= 4 ? (int)number.AsInt64() : null;
        return new AuthoredInitialState(Level("mood"), Level("trust"), Level("cooperation"));
    }
}
