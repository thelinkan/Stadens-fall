using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Core.World;

/// <summary>One named input of content generation (opaque until the generator task 4.9 defines the inputs).</summary>
[NotForPlayerProjection]
public sealed record GenerationInput(string Name, string Value);

/// <summary>
/// The mystery that a Case is about (Owner decision 4 of task 2.18, contracts 4.6): its identifier and the exact package revision that defines it. The package is one
/// of the locked packages, at this revision. Naming it in the lock makes the active mystery unambiguous when the lock is created and when it is validated.
/// </summary>
[NotForPlayerProjection]
public sealed record LockedMystery(AuthoredId Mystery, AuthoredId Package, int Revision);

/// <summary>
/// The basis on which an authored historical file entered the resolved archive set of a Case (design section 7, R28.6, R28.7, R28.10). Both bases are
/// explicit availability rules. A file is never in the set only because its fictional date precedes the Case or because its package is installed.
/// </summary>
public enum ArchiveAdmission
{
    /// <summary>The file's explicit visibility rule is met by the start of the Case (R28.10, a later Case). The rule is evaluated again at every search and opening.</summary>
    LaterCaseRule,

    /// <summary>The file explicitly permits this earlier Case and its spoiler validation passed for it (R28.7). The permission is the rule, so no date rule is applied again.</summary>
    EarlierCasePermission,
}

/// <summary>
/// One authored historical file of the resolved archive set recorded in a <see cref="ContentLock"/> (R28.8, R28.9): the entry identifier, the digest of the
/// exact content that was resolved, and the basis of its admission. A later correction of the file has another digest and never replaces the locked one.
/// </summary>
[NotForPlayerProjection]
public sealed record LockedArchiveEntry(AuthoredId Entry, string Digest, ArchiveAdmission Admission);

/// <summary>
/// The archive set that was resolved for one Case (task 2.23): the Case it was resolved for, and its entries. A <see cref="ContentLock"/> accepts a set only for its own
/// <see cref="LockedMystery"/> (Owner decision 7, 2026-12-30: the lock's mystery is the authoritative Case identity), so a set resolved for another Case can never be locked
/// under this one. Produced by <c>ArchiveSetResolver.Resolve</c>. The entries are sorted by identifier.
/// </summary>
[NotForPlayerProjection]
public sealed class ResolvedArchiveSet : IReadOnlyList<LockedArchiveEntry>, IEquatable<ResolvedArchiveSet>
{
    private readonly LockedArchiveEntry[] _entries;

    public ResolvedArchiveSet(AuthoredId forCase, IEnumerable<LockedArchiveEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(forCase);
        ArgumentNullException.ThrowIfNull(entries);
        ForCase = forCase;
        _entries = [.. entries.OrderBy(e => e?.Entry.Value, StringComparer.Ordinal)];
    }

    /// <summary>The Case (mystery) that the set was resolved for.</summary>
    public AuthoredId ForCase { get; }

    public int Count => _entries.Length;

    public LockedArchiveEntry this[int index] => _entries[index];

    public IEnumerator<LockedArchiveEntry> GetEnumerator() => ((IEnumerable<LockedArchiveEntry>)_entries).GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(ResolvedArchiveSet? other) => other is not null && ForCase == other.ForCase && _entries.SequenceEqual(other._entries);

    public override bool Equals(object? obj) => obj is ResolvedArchiveSet other && Equals(other);

    public override int GetHashCode() => _entries.Aggregate(ForCase.GetHashCode(), (hash, e) => HashCode.Combine(hash, e));
}

/// <summary>
/// The Content_Lock of one Case (requirements R22.1 and R22.2, design section 13, contracts 4.6): an immutable, engine-independent value. It records the
/// <b>exact</b> package revisions and digests of the resolved case content set, the active mystery, the dependency edges that were applied when the lock was
/// created, the catalogue revisions, and, as far as the owning tasks define them, the generator version, the generation inputs and the resolved archive set,
/// together with the temporal policy version and the pinned TZDB version.
/// <para>
/// Every content consumer resolves content through a lock and never through "the newest installed revision" (R22.2, R52.1). A lock is created only from a
/// validated, usable closure of the Case's content (<c>ContentLockFactory</c> in the content project), never from candidate data. In-memory only at task 2.18:
/// durable storage, retention and migration belong to task 4.2.
/// </para>
/// <para>
/// <b>Fields whose content is defined later are explicit and empty, not invented.</b> <see cref="GeneratorVersion"/> is <c>null</c> and
/// <see cref="GenerationInputs"/> is empty until the generator exists (task 4.9, contracts 2.1 reserves <c>required_generator_version</c>);
/// <see cref="ArchiveEntries"/> is the resolved set of authored historical files (task 2.23: entry, content digest and admission basis, see <see cref="LockedArchiveEntry"/>;
/// empty when none is resolved). The shape of <see cref="GenerationInputs"/> is opaque here and is replaced by task 4.9. The Case identity and the resolved historical set of design section 13 are not part of this value yet (task 4.17).
/// </para>
/// </summary>
[NotForPlayerProjection]
public sealed class ContentLock : IEquatable<ContentLock>
{
    private readonly string _canonical;

    private ContentLock(
        IReadOnlyList<LockedPackage> packages,
        IReadOnlyList<LockedPackage> catalogues,
        LockedMystery activeMystery,
        IReadOnlyList<AppliedDependency> applied,
        string? generatorVersion,
        IReadOnlyList<GenerationInput> inputs,
        IReadOnlyList<LockedArchiveEntry> archive,
        int temporalPolicy,
        string tzdb)
    {
        // Immutable arrays (copies), so that no caller can cast an exposed collection back to a list and change the lock (M01 post-gate review, 2026-12-30).
        Packages = ImmutableArray.CreateRange(packages);
        Catalogues = ImmutableArray.CreateRange(catalogues);
        ActiveMystery = activeMystery;
        AppliedDependencies = ImmutableArray.CreateRange(applied);
        GeneratorVersion = generatorVersion;
        GenerationInputs = ImmutableArray.CreateRange(inputs);
        ArchiveEntries = ImmutableArray.CreateRange(archive);
        TemporalPolicy = temporalPolicy;
        Tzdb = tzdb;
        _canonical = BuildCanonical();
    }

    /// <summary>Every package of the resolved case content set, including the campaign package: id, revision and package digest, sorted by package id (ordinal), one revision per package.</summary>
    public IReadOnlyList<LockedPackage> Packages { get; }

    /// <summary>The catalogue and asset-bundle revisions of the lock (contracts 2.1), a subset of <see cref="Packages"/>.</summary>
    public IReadOnlyList<LockedPackage> Catalogues { get; }

    /// <summary>The mystery of the Case and the exact revision of the package that defines it.</summary>
    public LockedMystery ActiveMystery { get; }

    /// <summary>
    /// The dependency edges that were <b>applied</b> when the lock was created, sorted by package and target: every required dependency and every optional dependency that
    /// the resolution selected. Package revisions alone cannot say which optional dependencies were applied (an optional target installed later would look applied), so the
    /// edges are recorded. An optional dependency that is not recorded here is never applied under this lock, whatever is installed later (Owner decision 2 of task 2.18).
    /// </summary>
    public IReadOnlyList<AppliedDependency> AppliedDependencies { get; }

    /// <summary>The generator version the Case uses, or <c>null</c> until a generator exists (task 4.9).</summary>
    public string? GeneratorVersion { get; }

    /// <summary>The generation inputs, sorted by name. Empty until task 4.9.</summary>
    public IReadOnlyList<GenerationInput> GenerationInputs { get; }

    /// <summary>
    /// The resolved archive set (authored historical files only), sorted by entry identifier, one revision per entry. Played-case records are not part of the lock: they
    /// belong to the career timeline (R28.5). Empty when the Case resolves no authored file.
    /// </summary>
    public IReadOnlyList<LockedArchiveEntry> ArchiveEntries { get; }

    /// <summary>The temporal policy version (contracts 7.9, <c>temporal_policy</c>).</summary>
    public int TemporalPolicy { get; }

    /// <summary>The pinned TZDB version (contracts 7.9, <c>tzdb</c>).</summary>
    public string Tzdb { get; }

    /// <summary>The exact locked revision of a package, or <c>null</c> when the package is not in the lock. Never another revision.</summary>
    public LockedPackage? Find(AuthoredId package) => Packages.FirstOrDefault(p => p.Id == package);

    /// <summary>
    /// Creates a lock. Packages and the other lists are sorted into their canonical order, so the lock never depends on the order of the input.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The lock has no package, lists a package twice, has a revision below 1 or a digest that is not 64 lowercase hexadecimal characters, lists a catalogue that is not
    /// a locked package (or with another revision or digest), names an active mystery whose package is not locked at the stated revision, records an applied dependency twice
    /// or with a revision below 1, repeats a generation input name, has an archive set that was resolved for another Case than the active mystery, has an invalid archive entry (no digest of 64 lowercase hexadecimal characters, an unknown admission basis, or an entry with two revisions), or has no valid temporal policy.
    /// An applied dependency whose package or target is not in the lock is <b>not</b> rejected here: it is the finding <c>SFC-WORLD-012</c> of the world view and of lock validation.
    /// </exception>
    public static ContentLock Create(
        IEnumerable<LockedPackage> packages,
        IEnumerable<LockedPackage>? catalogues,
        LockedMystery activeMystery,
        IEnumerable<AppliedDependency>? appliedDependencies,
        string? generatorVersion,
        IEnumerable<GenerationInput>? inputs,
        ResolvedArchiveSet? archiveEntries,
        int temporalPolicy,
        string tzdb)
    {
        ArgumentNullException.ThrowIfNull(packages);
        var sorted = Sorted(packages);
        if (sorted.Count == 0)
        {
            throw new ArgumentException("A Content_Lock records at least one package.", nameof(packages));
        }

        foreach (var package in sorted)
        {
            if (package.Revision < 1)
            {
                throw new ArgumentException($"Locked revision of '{package.Id}' must be a positive integer.", nameof(packages));
            }

            if (!IsDigest(package.Digest))
            {
                throw new ArgumentException($"The digest of locked package '{package.Id}' is not 64 lowercase hexadecimal characters.", nameof(packages));
            }
        }

        if (sorted.Zip(sorted.Skip(1)).Any(pair => pair.First.Id == pair.Second.Id))
        {
            throw new ArgumentException("A package occurs more than once in a Content_Lock.", nameof(packages));
        }

        var sortedCatalogues = Sorted(catalogues ?? []);
        if (sortedCatalogues.Any(c => !sorted.Contains(c)) || sortedCatalogues.Zip(sortedCatalogues.Skip(1)).Any(pair => pair.First.Id == pair.Second.Id))
        {
            throw new ArgumentException("A catalogue revision must be one of the locked packages, listed once.", nameof(catalogues));
        }

        ArgumentNullException.ThrowIfNull(activeMystery);
        if (!sorted.Any(p => p.Id == activeMystery.Package && p.Revision == activeMystery.Revision))
        {
            throw new ArgumentException("The package of the active mystery must be one of the locked packages, at the stated revision.", nameof(activeMystery));
        }

        var sortedEdges = (appliedDependencies ?? [])
            .OrderBy(e => e.Package.Value, StringComparer.Ordinal).ThenBy(e => e.Target.Value, StringComparer.Ordinal).ToList();
        if (sortedEdges.Any(e => e.TargetRevision < 1) || sortedEdges.Zip(sortedEdges.Skip(1)).Any(pair => pair.First.Package == pair.Second.Package && pair.First.Target == pair.Second.Target))
        {
            throw new ArgumentException("An applied dependency has a positive target revision and is recorded once.", nameof(appliedDependencies));
        }

        var sortedInputs = (inputs ?? []).OrderBy(i => i.Name, StringComparer.Ordinal).ToList();
        if (sortedInputs.Any(i => string.IsNullOrEmpty(i.Name)) || sortedInputs.Zip(sortedInputs.Skip(1)).Any(pair => pair.First.Name == pair.Second.Name))
        {
            throw new ArgumentException("A generation input has a non-empty name that occurs once.", nameof(inputs));
        }

        // The lock's mystery is the authoritative Case identity (Owner decision 7, 2026-12-30): a set that was resolved for another Case is never locked here.
        if (archiveEntries is not null && archiveEntries.ForCase != activeMystery.Mystery)
        {
            throw new ArgumentException($"The archive set was resolved for '{archiveEntries.ForCase}', not for the active mystery '{activeMystery.Mystery}'.", nameof(archiveEntries));
        }

        var sortedArchive = (archiveEntries ?? Enumerable.Empty<LockedArchiveEntry>()).ToList();
        if (sortedArchive.Any(a => a is null || a.Entry is null || !IsDigest(a.Digest) || !Enum.IsDefined(a.Admission)))
        {
            throw new ArgumentException("An archive entry is present, has a digest of 64 lowercase hexadecimal characters and a known admission basis.", nameof(archiveEntries));
        }

        // An exactly repeated entry is recorded once. One entry identifier has one revision (one digest and one basis) in a lock.
        sortedArchive = [.. sortedArchive.Distinct().OrderBy(a => a.Entry.Value, StringComparer.Ordinal)];
        if (sortedArchive.Zip(sortedArchive.Skip(1)).Any(pair => pair.First.Entry == pair.Second.Entry))
        {
            throw new ArgumentException("An archive entry occurs with more than one revision or admission basis in a Content_Lock.", nameof(archiveEntries));
        }

        if (temporalPolicy < 1 || string.IsNullOrEmpty(tzdb))
        {
            throw new ArgumentException("The temporal policy version is positive and the TZDB version is not empty.", nameof(tzdb));
        }

        return new ContentLock(sorted, sortedCatalogues, activeMystery, sortedEdges, generatorVersion, sortedInputs, sortedArchive, temporalPolicy, tzdb);
    }

    public bool Equals(ContentLock? other) => other is not null && string.Equals(_canonical, other._canonical, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is ContentLock other && Equals(other);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(_canonical);

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"ContentLock({Packages.Count} packages, temporal_policy {TemporalPolicy}, tzdb {Tzdb})");

    private static List<LockedPackage> Sorted(IEnumerable<LockedPackage> packages) =>
        [.. packages.OrderBy(p => p.Id.Value, StringComparer.Ordinal).ThenBy(p => p.Revision)];

    private static bool IsDigest(string? text) =>
        text is { Length: 64 } && text.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private string BuildCanonical()
    {
        var text = new StringBuilder();
        foreach (var p in Packages)
        {
            text.Append("P|").Append(p.Id.Value).Append('|').Append(p.Revision.ToString(CultureInfo.InvariantCulture)).Append('|').Append(p.Digest).Append('\n');
        }

        foreach (var c in Catalogues)
        {
            text.Append("C|").Append(c.Id.Value).Append('\n');
        }

        text.Append("M|").Append(ActiveMystery.Mystery.Value).Append('|').Append(ActiveMystery.Package.Value).Append('|').Append(ActiveMystery.Revision.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var e in AppliedDependencies)
        {
            text.Append("D|").Append(e.Package.Value).Append('|').Append(e.Target.Value).Append('|').Append(e.TargetRevision.ToString(CultureInfo.InvariantCulture)).Append('|').Append(e.Optional ? 'o' : 'r').Append('\n');
        }

        text.Append("G|").Append(GeneratorVersion is null ? "-" : "+" + GeneratorVersion).Append('\n');
        foreach (var i in GenerationInputs)
        {
            text.Append("I|").Append(i.Name).Append('=').Append(i.Value).Append('\n');
        }

        foreach (var a in ArchiveEntries)
        {
            text.Append("A|").Append(a.Entry.Value).Append('|').Append(a.Digest).Append('|').Append((int)a.Admission).Append('\n');
        }

        return text.Append("T|").Append(TemporalPolicy.ToString(CultureInfo.InvariantCulture)).Append('|').Append(Tzdb).ToString();
    }
}
