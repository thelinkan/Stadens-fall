using System.Collections.Immutable;
using StadensFall.Core.Information;

namespace StadensFall.Core.Dialogue;

/// <summary>Why two applicable disclosing entries of one topic conflict. Internal developer diagnostic text: never Player-facing.</summary>
public enum EntryConflict
{
    /// <summary>The two entries assert the same proposition with opposite polarity.</summary>
    OppositePolarity,

    /// <summary>The same assertion (proposition and polarity) is made in two different assertion modes, so the authored data does not say how the person holds or expresses it.</summary>
    DifferentModes,

    /// <summary>One entry is an authored lie (mode intentionally contrary to belief) and the other is a sincere account (observation, belief or report): the two modes contradict.</summary>
    LieAgainstSincere,

    /// <summary>One entry is contrary to a proposition that the other asserts.</summary>
    ContraryToAsserted,
}

/// <summary>
/// When several entries of one topic apply and all of them disclose, they are either COMPATIBLE (combined, equivalent assertions listed once) or CONFLICTING (nothing is chosen and the topic
/// gets <see cref="NoContentReason.ConflictingEntries"/> with a developer diagnostic). The definition is fixed here and follows from the entry contract (task 3.6, Owner decision 2026-12-31):
/// <list type="bullet">
/// <item>Two entries conflict when they assert the same proposition with opposite polarity (<see cref="EntryConflict.OppositePolarity"/>).</item>
/// <item>Two entries conflict when the same assertion appears in two different assertion modes (<see cref="EntryConflict.DifferentModes"/>).</item>
/// <item>Two entries conflict when exactly one of them is an authored lie (<see cref="EntryConflict.LieAgainstSincere"/>). A sincere account and a lie about one topic are contradicting modes.</item>
/// <item>Two entries conflict when one lists a proposition in <see cref="PniEntry.ContraryTo"/> that the other asserts (<see cref="EntryConflict.ContraryToAsserted"/>).</item>
/// <item>Otherwise they are compatible: distinct assertions that do not contradict each other, in the same sincere mode or both in lie mode, are combined, and an assertion that two
/// entries list identically (same proposition, polarity and mode) is one meaning and is listed once.</item>
/// </list>
/// Nothing here resolves a conflict. The authored resolution (an explicit <see cref="PniEntry.Replaces"/>, task 3.12) removes the replaced entry before this check, so the two are never compared.
/// The result never depends on the order of the entries.
/// </summary>
public static class EntryCompatibility
{
    /// <summary>The first conflict between two entries, or null when they are compatible.</summary>
    public static EntryConflict? Between(PniEntry a, PniEntry b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.IsLie != b.IsLie)
        {
            return EntryConflict.LieAgainstSincere;
        }

        foreach (var x in a.Asserts)
        {
            foreach (var y in b.Asserts)
            {
                if (x.Proposition.Equals(y.Proposition))
                {
                    if (x.Polarity != y.Polarity)
                    {
                        return EntryConflict.OppositePolarity;
                    }

                    if (a.Mode != b.Mode)
                    {
                        return EntryConflict.DifferentModes;
                    }
                }
            }
        }

        if (a.ContraryTo.Any(p => b.Asserts.Any(x => x.Proposition.Equals(p))) || b.ContraryTo.Any(p => a.Asserts.Any(x => x.Proposition.Equals(p))))
        {
            return EntryConflict.ContraryToAsserted;
        }

        return null;
    }

    /// <summary>
    /// The demonstrable contradiction between two accounts of ONE person, whatever their topics (Owner decision 2027-01-01). Both entries must disclose an assertion (a withholding or an
    /// omission asserts nothing), at least one must be an authored lie, and the two must assert the same proposition with opposite polarity or one must be contrary to a proposition that the
    /// other asserts. An entry with an <see cref="PniEntry.AuthorisedChange"/> is separated from the other account by that explicitly authorised change, so no conflict is reported. Whether
    /// two entries can apply at the same time is the caller's question (it depends on their conditions): this rule is symmetric, reads no order and no statement log, so the order of the
    /// questions can never decide which of two incompatible accounts becomes authoritative. Null when there is no such contradiction.
    /// </summary>
    public static EntryConflict? AcrossAccounts(PniEntry a, PniEntry b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (!a.Person.Equals(b.Person)
            || !(a.IsLie || b.IsLie)
            || !Discloses(a)
            || !Discloses(b)
            || a.AuthorisedChange is not null
            || b.AuthorisedChange is not null)
        {
            return null;
        }

        if (a.Asserts.Any(x => b.Asserts.Any(y => x.Proposition.Equals(y.Proposition) && x.Polarity != y.Polarity)))
        {
            return EntryConflict.OppositePolarity;
        }

        return a.ContraryTo.Any(p => b.Asserts.Any(x => x.Proposition.Equals(p))) || b.ContraryTo.Any(p => a.Asserts.Any(x => x.Proposition.Equals(p)))
            ? EntryConflict.ContraryToAsserted
            : null;

        static bool Discloses(PniEntry e) => e.Permission == DisclosurePermission.Disclose && e.Mode != AssertionMode.Omission && !e.Asserts.IsEmpty;
    }

    /// <summary>
    /// The condition-aware contradiction of two accounts of one person (task 3.12, Owner decision 2027-01-01, contracts 3.13, completing <c>SFC-SCEN-038</c>). The pair is a contradiction when
    /// <see cref="AcrossAccounts(PniEntry, PniEntry)"/> finds one AND the two accounts can apply at the same time AND no explicitly authored change of account separates them. Separated
    /// means that one entry explicitly replaces the other with <see cref="PniEntry.Replaces"/> (<see cref="AccountTransitions.Separates"/>). Can apply at the same time is decided conservatively
    /// (<see cref="AccountTransitions.CanApplyTogether"/>): in the closed condition language two conditions exclude each other only when one of them can never be satisfied, so only what is
    /// demonstrable is rejected and the runtime planner fails closed for the rest. <paramref name="entriesOfPerson"/> are all entries of the person (the dependency closure of the package).
    /// It reads no order and no statement log.
    /// </summary>
    public static EntryConflict? AcrossAccounts(PniEntry a, PniEntry b, IEnumerable<PniEntry> entriesOfPerson)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        ArgumentNullException.ThrowIfNull(entriesOfPerson);
        if (AcrossAccounts(a, b) is not { } conflict)
        {
            return null;
        }

        var entries = entriesOfPerson.ToList();
        return AccountTransitions.Separates(a, b, entries) || !AccountTransitions.CanApplyTogether(a, b, entries) ? null : conflict;
    }

    /// <summary>Every conflicting pair among the entries, in a fixed order.</summary>
    public static ImmutableArray<(PniEntry First, PniEntry Second, EntryConflict Conflict)> Conflicts(IReadOnlyList<PniEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var result = new List<(PniEntry, PniEntry, EntryConflict)>();
        for (var i = 0; i < entries.Count; i++)
        {
            for (var j = i + 1; j < entries.Count; j++)
            {
                if (Between(entries[i], entries[j]) is { } conflict)
                {
                    result.Add((entries[i], entries[j], conflict));
                }
            }
        }

        return [.. result];
    }
}
