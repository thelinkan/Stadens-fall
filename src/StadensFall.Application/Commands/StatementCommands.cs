using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Application.Commands;

/// <summary>
/// The authored Permitted_Narrative_Information of the active Mystery as the session may read it (task 2.34, Owner decision 2026-12-30). It is a read-only snapshot of values
/// that the caller builds from the locked content, in the same way as <see cref="CaseEvaluationAccess"/> and <see cref="ArchiveAccess"/> are supplied. A handler can look an
/// entry up by identity. It cannot add, change or remove one, and it never holds anything that dialogue generated (R40.10).
/// <para>
/// Task 3.10: the M01 stand-in command <c>RecordAuthoredStatement</c> that used this access is replaced by the interview commit (<see cref="CommitInterviewTurn"/>), which reads it the same way.
/// </para>
/// </summary>
public sealed class AuthoredNarrativeAccess
{
    private readonly ImmutableArray<PniEntry> _entries;

    public AuthoredNarrativeAccess(IEnumerable<PniEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        _entries = [.. entries];
    }

    internal IReadOnlyList<PniEntry> For(Reference<PersonKind> person, PropositionId topic) =>
        [.. _entries.Where(e => e.Person.Equals(person) && e.Topic.Equals(topic))];

    internal PniEntry? Find(PniEntryId id) => _entries.FirstOrDefault(e => e.Id.Equals(id));
}
