using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Locking;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Resolution;
using StadensFall.Core.Time;
using StadensFall.Core.World;

namespace StadensFall.Content.Validation;

// Lock-aware validation (task 2.18, requirements R22.1, R22.2, R22.4, R52.1; contracts 4.6, 6 and 8.4).
public sealed partial class ContentValidator
{
    /// <summary>
    /// Validates the <b>exact locked closure</b> of a <see cref="ContentLock"/> against the installed packages and opens it as an <see cref="IContentResolver"/>.
    /// <para>
    /// <b>Isolation.</b> The set that is validated is exactly the installed copies of the locked revisions, nothing else. Installed content outside the lock (a newer or
    /// older revision of a locked package, an unrelated package, an invalid package) is loaded only to find the locked revisions and to report corrections, and never
    /// contributes a finding to the locked set. The all-or-nothing rule of contracts 6 applies to the locked set: it is usable only if it validates without an error,
    /// and then the resolver sees exactly those revisions.
    /// </para>
    /// <para>
    /// A locked revision that is not installed is <c>SFC-DEP-008</c> and is never replaced by another revision (R22.4). An installed revision of the locked id and
    /// revision with another digest is <c>SFC-DEP-007</c>. A locked revision that is installed but does not load reports its own errors.
    /// </para>
    /// <para>
    /// <b>One locked Case, not the whole campaign.</b> The set is validated with the dependency edges that the lock recorded (an optional dependency that is not recorded is not
    /// applied) and with the campaign checks of contracts 8.4a for the lock's active mystery, not the chronology of the whole sequence. A lock whose temporal policy or TZDB
    /// version the running implementation does not support is <c>SFC-DEP-011</c> and is not read.
    /// </para>
    /// </summary>
    public LockedContentResult ValidateLocked(ContentLock contentLock, IEnumerable<IPackageSource> installed)
    {
        ArgumentNullException.ThrowIfNull(contentLock);
        ArgumentNullException.ThrowIfNull(installed);
        var sink = new DiagnosticCollector(_capPerCode);

        // 0. The temporal policy and the TZDB version of the lock must be the ones that this implementation supports. There is no silent fallback: a lock of another policy
        // needs the migration of task 4.2 and is never read under the running policy (contracts 4.6 and 7.9, Owner decision 4 of round 2).
        if (contentLock.TemporalPolicy != _time.PolicyVersion || !string.Equals(contentLock.Tzdb, _time.TzdbVersion, StringComparison.Ordinal))
        {
            sink.Add(Diagnostic.Create(
                DiagnosticCodes.DepUnsupportedTemporalPolicy,
                $"The Content_Lock records temporal policy {contentLock.TemporalPolicy} with TZDB {contentLock.Tzdb}, but this implementation supports temporal policy {_time.PolicyVersion} with TZDB {_time.TzdbVersion}. The lock is not read under another policy.",
                new DiagnosticLocation(contentLock.ActiveMystery.Package.Value, contentLock.ActiveMystery.Revision, "manifest.json")));
            return new LockedContentResult(null, sink.ToSortedList(), []);
        }

        // 1. Find the installed revisions. A package that fails to load is kept only as a source of errors for a locked revision.
        var loaded = new List<LoadedPackage>();
        var rejected = new Dictionary<(string Package, int Revision), List<Diagnostic>>();
        foreach (var source in installed)
        {
            var result = _loader.Load(source);
            if (result.Package is not null)
            {
                loaded.Add(result.Package);
                continue;
            }

            foreach (var diagnostic in result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error && d.Subject.PackageId is not null && d.Subject.Revision is not null))
            {
                var key = (diagnostic.Subject.PackageId!, diagnostic.Subject.Revision!.Value);
                if (!rejected.TryGetValue(key, out var list))
                {
                    rejected[key] = list = [];
                }

                list.Add(diagnostic);
            }
        }

        // 2. Exactly the locked revisions: never a substitute, never a different digest.
        var locked = new List<LoadedPackage>();
        foreach (var entry in contentLock.Packages)
        {
            var at = new DiagnosticLocation(entry.Id.Value, entry.Revision, "manifest.json");
            var copies = loaded.Where(p => p.Manifest.PackageId == entry.Id && p.Manifest.Revision == entry.Revision).ToList();
            if (copies.Count == 0)
            {
                if (rejected.TryGetValue((entry.Id.Value, entry.Revision), out var errors))
                {
                    sink.AddRange(errors);
                }
                else
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.DepRevisionUnavailable,
                        $"Locked revision {entry.Revision} of package '{entry.Id}' is not installed. No other revision is substituted (R22.4).",
                        at));
                }
            }
            else if (copies.Any(p => !string.Equals(p.Manifest.Integrity.PackageDigest, entry.Digest, StringComparison.Ordinal)))
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.DepDigestMismatch,
                    $"Package '{entry.Id}' revision {entry.Revision} is installed with a digest other than the locked one. A revision is immutable.",
                    at));
            }
            else if (copies.Count > 1)
            {
                // The same rule as global validation (contracts 4.3, SFC-REF-004): two identical copies of one revision are an error, and the set is never accepted.
                // Copies of a package outside the lock are never looked at here, so they have no effect.
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.RefDuplicateDefinition,
                    $"Package '{entry.Id}' revision {entry.Revision} is installed {copies.Count} times.",
                    at));
            }
            else
            {
                locked.Add(copies[0]);
            }
        }

        // A recorded applied edge must match a dependency that the locked package declares (a forged or inconsistent lock fails closed), and a recorded optional edge is applied,
        // so the locked revision of its target must satisfy the declared range (contracts 4.3, 4.6). The resolver below ignores an optional dependency that is not satisfied,
        // so the record is checked here. SFC-DEP-002 is a resolution finding ("no installed revision satisfies a constraint") and does not describe an inconsistent record.
        foreach (var package in locked)
        {
            var at = new DiagnosticLocation(package.Manifest.PackageId.Value, package.Manifest.Revision, "manifest.json");
            foreach (var edge in contentLock.AppliedDependencies.Where(e => e.Package == package.Manifest.PackageId))
            {
                var declared = package.Manifest.Dependencies.FirstOrDefault(d => d.Package == edge.Target);
                if (declared is null)
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.DepRecordedEdgeInconsistent,
                        $"The Content_Lock records an applied dependency of '{package.Manifest.PackageId}' on '{edge.Target}', but locked revision {package.Manifest.Revision} of '{package.Manifest.PackageId}' declares no such dependency.",
                        at));
                }
                else if (declared.Optional
                    && locked.FirstOrDefault(p => p.Manifest.PackageId == declared.Package) is { } target
                    && !DependencyResolver.Satisfies(target.Manifest, declared.MinRevision, declared.MaxRevision))
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.DepRecordedEdgeInconsistent,
                        $"The Content_Lock records the optional dependency of '{package.Manifest.PackageId}' on '{declared.Package}' as applied, but locked revision {target.Manifest.Revision} of '{declared.Package}' does not satisfy it (contracts 4.3).",
                        at));
                }
            }
        }

        var corrections = locked.Count == contentLock.Packages.Count ? CorrectionNoticesOf(locked, loaded) : [];
        if (sink.HasErrors)
        {
            return new LockedContentResult(null, sink.ToSortedList(), corrections);
        }

        // 3. Validate exactly this set, with the dependency edges that the lock recorded and the campaign checks of one locked Case. Its dependency resolution, references,
        // scenario rules and chronology see nothing else.
        var validation = ValidateCore(locked.Select(p => p.Source), null, contentLock);
        sink.AddRange(validation.Diagnostics);
        var usable = validation.UsablePackages;
        if (usable.Count != contentLock.Packages.Count || usable.Any(p => !IsLocked(contentLock, p)))
        {
            return new LockedContentResult(null, sink.ToSortedList(), corrections);
        }

        // 4. Historical availability under the lock: the same WorldView path as every other query, fed by the installed manifests and the recorded dependency edges.
        var world = WorldView.Build(contentLock.Packages, [.. loaded.Select(ToInstalled)], null, contentLock.AppliedDependencies);
        if (world.View is null)
        {
            sink.AddRange(world.Errors.Select(e => Diagnostic.Create(e.Code, e.Message, new DiagnosticLocation(e.Subject))));
            return new LockedContentResult(null, sink.ToSortedList(), corrections);
        }

        // The merge order comes from the recorded edges (the usable packages carry only those). The resolver exposes the packages as installed.
        var resolution = DependencyResolver.Resolve(usable.Select(p => p.Manifest), usable.Select(p => p.Manifest.PackageId));
        var content = DefinitionMerger.Merge(resolution, usable, _mergeRules);
        var asInstalled = usable.Select(u => locked.First(p => p.Manifest.PackageId == u.Manifest.PackageId && p.Manifest.Revision == u.Manifest.Revision)).ToList();
        return new LockedContentResult(new LockedContentResolver(contentLock, asInstalled, content, world.View), sink.ToSortedList(), corrections);
    }

    /// <summary>Creation of a lock, called by <see cref="ContentLockFactory"/> (task 2.18, round 2, decisions 1, 3 and 4).</summary>
    internal ContentLockResult CreateLock(
        IEnumerable<IPackageSource> installed,
        ContentLockRequest request,
        string? generatorVersion,
        IEnumerable<GenerationInput>? inputs,
        ResolvedArchiveSet? archiveEntries)
    {
        var findings = new DiagnosticCollector(_capPerCode);

        // 1. Load everything installed. A package that does not load is kept only as a source of errors, and only when it is relevant to the closure (step 4).
        var loaded = new List<LoadedPackage>();
        var rejected = new List<Diagnostic>();
        foreach (var source in installed)
        {
            var result = _loader.Load(source);
            if (result.Package is not null)
            {
                loaded.Add(result.Package);
            }
            else
            {
                rejected.AddRange(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
            }
        }

        ContentLockResult Fail() => new(null, findings.ToSortedList());
        var campaignId = request.CampaignPackage.Value;

        // 2. The campaign revision and the entry of the active mystery. The entry decides which revisions of the mystery package are candidates (contracts 8.6).
        var campaign = loaded
            .Where(p => p.Manifest.PackageType == PackageType.Campaign && p.Manifest.PackageId == request.CampaignPackage && (request.CampaignRevision is not { } pin || p.Manifest.Revision == pin))
            .OrderByDescending(p => p.Manifest.Revision)
            .FirstOrDefault();
        if (campaign is null)
        {
            findings.AddRange(rejected.Where(d => d.Subject.PackageId == campaignId));
            findings.Add(Diagnostic.Create(
                DiagnosticCodes.DepMissing,
                request.CampaignRevision is { } revision
                    ? $"Revision {revision} of campaign package '{request.CampaignPackage}' is not installed."
                    : $"Campaign package '{request.CampaignPackage}' is not installed.",
                new DiagnosticLocation(campaignId)));
            return Fail();
        }

        var entry = SequenceEntries.Read(campaign).FirstOrDefault(e => e.Mystery == request.Mystery.Value && e.Package == request.MysteryPackage.Value);
        if (entry is null)
        {
            findings.Add(Diagnostic.Create(
                DiagnosticCodes.HistActiveMysteryNotInSequence,
                $"The mystery '{request.Mystery}' in package '{request.MysteryPackage}' is not an entry of campaign '{request.CampaignPackage}' revision {campaign.Manifest.Revision}. Order is never guessed.",
                new DiagnosticLocation(campaignId, campaign.Manifest.Revision, "manifest.json")));
            return Fail();
        }

        bool IsCandidate(string package, int revision) =>
            package == campaignId ? revision == campaign.Manifest.Revision
            : package == request.MysteryPackage.Value ? entry.Revisions.Contains(revision) && (request.MysteryRevision is not { } mysteryPin || revision == mysteryPin)
            : true;

        // 3. Resolve the closure of the selected roots over the candidate revisions (contracts 4.3). The result never depends on the installation order.
        var candidates = loaded.Where(p => IsCandidate(p.Manifest.PackageId.Value, p.Manifest.Revision)).ToList();
        var roots = new[] { request.CampaignPackage, request.MysteryPackage }.Concat(request.AdditionalRoots).DistinctBy(r => r.Value).ToList();
        var resolution = DependencyResolver.Resolve(candidates.Select(p => p.Manifest), roots);
        var resolved = resolution.Packages.ToDictionary(m => m.PackageId.Value, m => m.Revision, StringComparer.Ordinal);

        // Relevant: the roots, the resolved packages and the targets of their required dependencies. An unrelated installed package, valid or not, never matters here.
        var relevant = new HashSet<string>(roots.Select(r => r.Value), StringComparer.Ordinal);
        relevant.UnionWith(resolved.Keys);
        relevant.UnionWith(resolution.Packages.SelectMany(m => m.Dependencies.Where(d => !d.Optional).Select(d => d.Package.Value)));
        findings.AddRange(resolution.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error && (d.Subject.PackageId is null || relevant.Contains(d.Subject.PackageId))));

        // A relevant package that did not load is an error. For a package that resolved, only a revision above the chosen one counts (it might have been chosen), and for the
        // mystery package only a revision that the campaign supports.
        bool RejectedMatters(Diagnostic d)
        {
            if (d.Subject.PackageId is not { } id || !relevant.Contains(id))
            {
                return false;
            }

            if (d.Subject.Revision is not { } r)
            {
                return true;
            }

            if (id == campaignId)
            {
                return request.CampaignRevision is null && r > campaign.Manifest.Revision;
            }

            if (id == request.MysteryPackage.Value && !IsCandidate(id, r))
            {
                return false;
            }

            return !resolved.TryGetValue(id, out var chosenRevision) || r > chosenRevision;
        }

        findings.AddRange(rejected.Where(RejectedMatters));
        if (findings.HasErrors)
        {
            // Only the findings that concern the closure count. The resolver also reports unrelated installed packages (a revision installed twice, say), which never matter here.
            return Fail();
        }

        // 4. The lock: exact revisions, the active mystery and the dependency edges that resolution applied.
        var chosen = resolution.Packages
            .Select(m => candidates.First(p => p.Manifest.PackageId == m.PackageId && p.Manifest.Revision == m.Revision))
            .ToList();
        var packages = chosen.Select(p => new LockedPackage(p.Manifest.PackageId, p.Manifest.Revision, p.Manifest.Integrity.PackageDigest)).ToList();
        var catalogues = chosen
            .Where(p => p.Manifest.PackageType is PackageType.Catalogue or PackageType.AssetBundle)
            .Select(p => new LockedPackage(p.Manifest.PackageId, p.Manifest.Revision, p.Manifest.Integrity.PackageDigest))
            .ToList();
        var edges = new List<AppliedDependency>();
        foreach (var package in chosen)
        {
            foreach (var dependency in package.Manifest.Dependencies)
            {
                if (chosen.FirstOrDefault(p => p.Manifest.PackageId == dependency.Package) is { } target
                    && (!dependency.Optional || DependencyResolver.Satisfies(target.Manifest, dependency.MinRevision, dependency.MaxRevision)))
                {
                    edges.Add(new AppliedDependency(package.Manifest.PackageId, dependency.Package, target.Manifest.Revision, dependency.Optional));
                }
            }
        }

        var mystery = chosen.First(p => p.Manifest.PackageId == request.MysteryPackage);
        var contentLock = ContentLock.Create(
            packages,
            catalogues,
            new LockedMystery(request.Mystery, request.MysteryPackage, mystery.Manifest.Revision),
            edges,
            generatorVersion,
            inputs,
            archiveEntries,
            _time.PolicyVersion,
            _time.TzdbVersion);

        // 5. The same validation that every later use applies, over exactly the selected closure.
        var validated = ValidateLocked(contentLock, chosen.Select(p => p.Source));
        if (!validated.Succeeded)
        {
            findings.AddRange(validated.Diagnostics);
            return Fail();
        }

        return new ContentLockResult(contentLock, []);
    }

    private static bool IsLocked(ContentLock contentLock, LoadedPackage package) =>
        contentLock.Find(package.Manifest.PackageId) is { } entry
        && entry.Revision == package.Manifest.Revision
        && string.Equals(entry.Digest, package.Manifest.Integrity.PackageDigest, StringComparison.Ordinal);

    // The manifest-level view of an installed package for the world view. Dated content kinds (entities, life records, relationships, interiors) do not exist as
    // content yet (tasks 9.1 to 9.3), so none is mapped; the dependency declarations are mapped whole, with the optional flag and the range.
    private static InstalledPackage ToInstalled(LoadedPackage package) =>
        new(
            package.Manifest.PackageId,
            package.Manifest.Revision,
            package.Manifest.Integrity.PackageDigest,
            [.. package.Manifest.Dependencies.Select(d => new PackageDependencyRef(d.Package, d.MinRevision, d.MaxRevision, d.Optional))],
            new WorldInstant(0))
        {
            BackwardCompatibleSince = package.Manifest.BackwardCompatibleSince,
        };

    // R20.6, contracts 8.4 rule 7: an installed newer revision that declares compatibility with a locked mystery revision (backward_compatible_since not above it)
    // and defines the same mystery with another deadline is a correction that must not change what the case has locked.
    private List<Diagnostic> CorrectionNoticesOf(IReadOnlyList<LoadedPackage> locked, IReadOnlyList<LoadedPackage> installed)
    {
        var notices = new List<Diagnostic>();
        foreach (var package in locked.Where(p => p.Manifest.PackageType == PackageType.Mystery))
        {
            foreach (var definition in package.Definitions.Where(d => d.Kind == "mystery"))
            {
                if (DeadlineOf(definition) is not { } lockedDeadline)
                {
                    continue;
                }

                var corrections = installed.Where(p => p.Manifest.PackageId == package.Manifest.PackageId
                    && p.Manifest.Revision > package.Manifest.Revision
                    && p.Manifest.BackwardCompatibleSince <= package.Manifest.Revision);
                foreach (var correction in corrections.OrderBy(p => p.Manifest.Revision))
                {
                    foreach (var changed in correction.Definitions.Where(d => d.Kind == "mystery" && d.Id == definition.Id))
                    {
                        if (DeadlineOf(changed) is { } newDeadline && newDeadline != lockedDeadline)
                        {
                            notices.Add(Diagnostic.Create(
                                DiagnosticCodes.HistLockedDeadlineChanged,
                                $"Revision {correction.Manifest.Revision} of package '{package.Manifest.PackageId}' changes the deadline of mystery '{definition.Id}' ({changed.Body.GetString("deadline")}) that revision {package.Manifest.Revision} has locked ({definition.Body.GetString("deadline")}). The locked revision and deadline are kept (R20.6).",
                                new DiagnosticLocation(correction.Manifest.PackageId.Value, correction.Manifest.Revision, changed.File, changed.Pointer + "/deadline", changed.Id.Value),
                                [new RelatedLocation("locked", new DiagnosticLocation(package.Manifest.PackageId.Value, package.Manifest.Revision, definition.File, definition.Pointer + "/deadline", definition.Id.Value))]));
                        }
                    }
                }
            }
        }

        return [.. DiagnosticCollector.Sort(notices)];
    }

    private WorldInstant? DeadlineOf(LoadedDefinition definition) =>
        definition.Body.GetString("deadline") is { } text && InstantParser.Parse(text, _time) is { Succeeded: true } parsed ? parsed.Instant : null;
}
