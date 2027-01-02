using System.Collections.Immutable;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;

namespace StadensFall.Core.Information;

/// <summary>Whether the character may disclose the content or must withhold it.</summary>
public enum DisclosurePermission
{
    Disclose,
    Withhold,
}

/// <summary>Who authorised the entry. A lie must be authored by the Mystery or explicitly allowed by it (R9.9, R40.10).</summary>
public enum PniAuthorship
{
    AuthoredByMystery,
    ExplicitlyAllowedByMystery,
}

/// <summary>
/// An authored, Player-safe Swedish surface meaning of one assertion of a narrative entry (task 3.6, Owner decision 2026-12-31, contracts 3.13). It is the only wording that a response may be
/// built from: an opaque proposition identifier and an internal author note are never answer wording. It is authored for the assertion it belongs to, so it says exactly what that
/// assertion permits and nothing more. A required fragment is part of what the answer must convey. An optional fragment is elaboration that a low cooperation level may drop (R39.2).
/// </summary>
/// <param name="About">The assertion of the entry that this fragment words.</param>
/// <param name="Text">Swedish, Player-safe, never an identifier and never a note to the author.</param>
/// <param name="IsOptional">True for elaboration. False for the surface meaning of the assertion itself.</param>
[NotForPlayerProjection]
public sealed record SurfaceFragment
{
    public SurfaceFragment(Assertion about, string text, bool isOptional = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        About = about;
        Text = text.Trim();
        IsOptional = isOptional;
    }

    public Assertion About { get; }

    public string Text { get; }

    public bool IsOptional { get; }
}

/// <summary>
/// One authored permission of Permitted_Narrative_Information (design section 2): what a person may disclose, withhold or
/// assert about a topic under a condition, tagged with its assertion mode. An entry with mode
/// <see cref="AssertionMode.IntentionallyContraryToBelief"/> is an authored lie or cover story. It lives only here and in
/// the statements delivered from it. It never changes <see cref="WorldFacts"/>.
/// </summary>
[NotForPlayerProjection]
public sealed record PniEntry
{
    public PniEntry(
        PniEntryId id,
        Reference<PersonKind> person,
        PropositionId topic,
        AssertionMode mode,
        DisclosurePermission permission,
        PniAuthorship authorship,
        IEnumerable<Assertion> asserts,
        DisclosureCondition? condition = null,
        IEnumerable<PropositionId>? contraryTo = null,
        AuthoredId? knowledgeExemption = null,
        EventId? authorisedChange = null,
        IEnumerable<SurfaceFragment>? surface = null,
        Known<TimeInterval>? appliesDuring = null,
        Certainty? statedCertainty = null,
        PniEntryId? replaces = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(topic);
        ArgumentNullException.ThrowIfNull(asserts);
        if (statedCertainty is { } certainty && !Enum.IsDefined(certainty))
        {
            throw new ArgumentOutOfRangeException(nameof(statedCertainty), statedCertainty, "Unknown certainty.");
        }

        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown assertion mode.");
        }

        if (!Enum.IsDefined(permission))
        {
            throw new ArgumentOutOfRangeException(nameof(permission), permission, "Unknown disclosure permission.");
        }

        if (!Enum.IsDefined(authorship))
        {
            throw new ArgumentOutOfRangeException(nameof(authorship), authorship, "Unknown authorship.");
        }

        if (replaces is not null && replaces.Equals(id))
        {
            throw new ArgumentException("An entry cannot replace itself.", nameof(replaces));
        }

        Replaces = replaces;
        Id = id;
        Person = person;
        Topic = topic;
        Mode = mode;
        Permission = permission;
        Authorship = authorship;
        Asserts = [.. asserts];
        Condition = condition;
        ContraryTo = contraryTo is null ? [] : [.. contraryTo];
        KnowledgeExemption = knowledgeExemption;
        AuthorisedChange = authorisedChange;
        Surface = surface is null ? [] : [.. surface];
        AppliesDuring = appliesDuring;
        StatedCertainty = statedCertainty;
    }

    /// <summary>
    /// The one earlier account of the same person and the same topic that this entry explicitly replaces (task 3.12, Owner decision 2027-01-01, contracts 3.13): a change of account, or the
    /// authorised lifting of a specific withholding entry. It is authored, never inferred. The replacement takes effect only while THIS entry's own condition is satisfied, it lifts only the
    /// entry that it names (every other withholding of the topic still applies) and it is not a negation of anything. Null when the entry replaces nothing. Internal: never Player-facing.
    /// </summary>
    public PniEntryId? Replaces { get; }

    /// <summary>
    /// The certainty that the SPEAKER expresses when making the statement of this entry (Owner decision 2027-01-01, option B; contracts 3.13). Optional. It describes the certainty expressed by the
    /// speaker and never the objective truth of the assertion, so a lie, a belief and an observation may each express any level, and nothing derives it from truth, falsity or the assertion mode. Null
    /// means that nothing is authored: the recorded default applies (<c>IStatedCertaintySource</c>). It is internal, is read by no consistency or permission rule and never reaches a Player projection.
    /// </summary>
    public Certainty? StatedCertainty { get; }

    /// <summary>
    /// The period that the entry's assertions are about (when the described fact or activity applied). Null means the entry is not period-qualified (the form used until now), so it cannot be
    /// shown to be about an asked period and a question that names a period fails closed for it (task 3.9 follow-up B, <see cref="PeriodOfReference"/>). It grants no permission by itself.
    /// </summary>
    public Known<TimeInterval>? AppliesDuring { get; }

    /// <summary>The authored Swedish surface meanings of the entry's assertions (task 3.6). Empty when none are authored. Never read by any consistency or permission rule.</summary>
    public ImmutableArray<SurfaceFragment> Surface { get; }

    public PniEntryId Id { get; }

    public Reference<PersonKind> Person { get; }

    /// <summary>The subject the entry is about.</summary>
    public PropositionId Topic { get; }

    public AssertionMode Mode { get; }

    public DisclosurePermission Permission { get; }

    public PniAuthorship Authorship { get; }

    /// <summary>What the character may assert. Empty for an omission or a withholding.</summary>
    public ImmutableArray<Assertion> Asserts { get; }

    /// <summary>
    /// The authored typed condition under which the entry applies, or null when unconditional (task 3.12, Owner decision 2027-01-01, contracts 3.13). The language is closed
    /// (<see cref="DisclosureCondition"/>). This type only carries it: the evaluation is <see cref="IDisclosureConditionEvaluator"/>, and a condition grants nothing beyond opening THIS entry.
    /// </summary>
    public DisclosureCondition? Condition { get; }

    /// <summary>For a lie: the propositions the person knows or believes that the lie is contrary to.</summary>
    public ImmutableArray<PropositionId> ContraryTo { get; }

    /// <summary>
    /// The authored constraint that permits asserting something the character does not know or believe (for example the
    /// invented details of a cover story). Null means no such permission exists (R9.10).
    /// </summary>
    public AuthoredId? KnowledgeExemption { get; }

    /// <summary>The authored change event after which the entry no longer has to stay consistent with earlier statements, knowledge and beliefs (R9.10).</summary>
    public EventId? AuthorisedChange { get; }

    public bool IsLie => Mode == AssertionMode.IntentionallyContraryToBelief;

    /// <summary>
    /// True when the statement stays within this entry (R9.9): same speaker, same mode, the entry permits disclosure, and
    /// every asserted proposition with its polarity is one the entry permits.
    /// </summary>
    public bool Permits(Statement statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        return Permission == DisclosurePermission.Disclose
            && statement.Kind == StatementKind.Assertion
            && statement.Speaker.Equals(Person)
            && statement.AssertionMode == Mode
            && statement.Content.All(a => Asserts.Contains(a));
    }
}

/// <summary>
/// The authored Permitted_Narrative_Information of a Mystery: entries by person and topic. Entries are authored data,
/// added at load time. Nothing here is generated by dialogue (R40.10).
/// </summary>
public sealed class PermittedNarrativeInformation
{
    private readonly List<PniEntry> _entries = [];

    public IReadOnlyList<PniEntry> Entries => _entries.AsReadOnly();

    /// <summary>Adds an entry. Returns false and adds nothing when the entry id already exists.</summary>
    public bool Add(PniEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (_entries.Any(e => e.Id.Equals(entry.Id)))
        {
            return false;
        }

        _entries.Add(entry);
        return true;
    }

    public PniEntry? Find(PniEntryId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _entries.FirstOrDefault(e => e.Id.Equals(id));
    }

    public IReadOnlyList<PniEntry> For(Reference<PersonKind> person) =>
        _entries.Where(e => e.Person.Equals(person)).ToArray();

    public IReadOnlyList<PniEntry> For(Reference<PersonKind> person, PropositionId topic) =>
        _entries.Where(e => e.Person.Equals(person) && e.Topic.Equals(topic)).ToArray();
}
