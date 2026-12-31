using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.World;

/// <summary>The result of <see cref="WorldView.Build"/>: a complete view, or diagnostics and no view at all (never a partial view).</summary>
[NotForPlayerProjection]
public sealed record WorldViewResult(WorldView? View, IReadOnlyList<WorldDiagnostic> Diagnostics)
{
    /// <summary>Every finding, as a copy (a later change of the caller's list cannot change the result).</summary>
    public IReadOnlyList<WorldDiagnostic> Diagnostics { get; } = ImmutableArray.CreateRange(Diagnostics);

    /// <summary>True when a view was built. A view is built when there is no error. Warnings do not prevent it.</summary>
    public bool IsSuccess => View is not null;

    /// <summary>The findings that prevent a view (empty for a successful result).</summary>
    public IReadOnlyList<WorldDiagnostic> Errors => Diagnostics.Where(d => d.Severity == WorldSeverity.Error).ToList();

    /// <summary>The findings that do not prevent a view. A successful result carries them next to the view.</summary>
    public IReadOnlyList<WorldDiagnostic> Warnings => Diagnostics.Where(d => d.Severity == WorldSeverity.Warning).ToList();
}

/// <summary>
/// The content that a Case sees (Property 6, contracts 14). It is built from a Content_Lock and the installed packages, and answers
/// "what is available at this world date" from the locked content and the date only. Installed content outside the lock and the release
/// date of any content have no effect. Pure and immutable.
/// </summary>
[NotForPlayerProjection]
public sealed class WorldView
{
    private sealed record Resolved(EntityDefinition Definition, IReadOnlySet<AuthoredId> Packages);

    private readonly Dictionary<EntityId, Resolved> _entities;
    private readonly HashSet<EntityId> _outsideLock;
    private readonly Dictionary<EntityId, PersonLife> _lives;
    private readonly List<EffectiveRelationship> _relationships;
    private readonly List<InteriorBinding> _interiors;

    private WorldView(
        Dictionary<EntityId, Resolved> entities,
        HashSet<EntityId> outsideLock,
        Dictionary<EntityId, PersonLife> lives,
        List<EffectiveRelationship> relationships,
        List<InteriorBinding> interiors)
    {
        _entities = entities;
        _outsideLock = outsideLock;
        _lives = lives;
        _relationships = relationships;
        Relationships = ImmutableArray.CreateRange(relationships);
        _interiors = interiors;
    }

    /// <summary>Every entity of the locked content, in a deterministic order.</summary>
    public IReadOnlyList<EntityId> Entities => Sorted(_entities.Keys);

    /// <summary>Every relationship with its effective validity. The original records are unchanged.</summary>
    public IReadOnlyList<EffectiveRelationship> Relationships { get; }

    private static List<EntityId> Sorted(IEnumerable<EntityId> ids) =>
        ids.OrderBy(i => i.ToString(), StringComparer.Ordinal).ToList();

    // ==== queries ==========================================================================================================

    /// <summary>
    /// The availability of one entity at <paramref name="when"/>, or <c>null</c> when no installed package defines it. An identity that is
    /// defined only outside the lock is <see cref="AvailabilityReason.OutsideLock"/> (unavailable).
    /// </summary>
    public EntityAvailability? AvailabilityAt(EntityId id, WorldInstant when)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!_entities.TryGetValue(id, out var resolved))
        {
            return _outsideLock.Contains(id) ? new(id, AvailabilityState.Unavailable, AvailabilityReason.OutsideLock) : null;
        }

        var validity = resolved.Definition.Validity!.At(when) switch
        {
            ValidityStatus.Valid => (AvailabilityState.Available, AvailabilityReason.None),
            ValidityStatus.NotYetValid => (AvailabilityState.Unavailable, AvailabilityReason.NotYetValid),
            ValidityStatus.NoLongerValid => (AvailabilityState.Unavailable, AvailabilityReason.NoLongerValid),
            _ => (AvailabilityState.Undetermined, AvailabilityReason.ValidityUnknown),
        };

        var life = (AvailabilityState.Available, AvailabilityReason.None);
        if (id.Kind == EntityKind.Person)
        {
            if (!_lives.TryGetValue(id, out var record))
            {
                life = (AvailabilityState.Undetermined, AvailabilityReason.NoLifeRecord);
            }
            else
            {
                var status = record.StatusAt(when);
                life = status.Status switch
                {
                    LifeStatus.Alive => (AvailabilityState.Available, AvailabilityReason.None),
                    LifeStatus.Dead or LifeStatus.NotYetBorn => (AvailabilityState.Unavailable, status.Reason),
                    _ => (AvailabilityState.Undetermined, status.Reason),
                };
            }
        }

        // A definite "not available" wins over "undetermined", which wins over "available" (contracts 14.5).
        var pick = validity.Item1 == AvailabilityState.Unavailable ? validity
            : life.Item1 == AvailabilityState.Unavailable ? life
            : validity.Item1 == AvailabilityState.Undetermined ? validity
            : life.Item1 == AvailabilityState.Undetermined ? life
            : validity;
        return new(id, pick.Item1, pick.Item2);
    }

    /// <summary>The availability of every entity of the locked content at <paramref name="when"/>.</summary>
    public IReadOnlyList<EntityAvailability> AllAt(WorldInstant when) =>
        Entities.Select(e => AvailabilityAt(e, when)!).ToList();

    /// <summary>The entities definitely valid at <paramref name="when"/> in the lock. Unavailable and undetermined entities are not in it.</summary>
    public IReadOnlyList<EntityId> AvailableAt(WorldInstant when) =>
        AllAt(when).Where(a => a.State == AvailabilityState.Available).Select(a => a.Entity).ToList();

    /// <summary>The entities that are definitely not available at <paramref name="when"/>, with their reason.</summary>
    public IReadOnlyList<EntityAvailability> UnavailableAt(WorldInstant when) =>
        AllAt(when).Where(a => a.State == AvailabilityState.Unavailable).ToList();

    /// <summary>The entities whose availability the definitions do not decide at <paramref name="when"/>, with their reason.</summary>
    public IReadOnlyList<EntityAvailability> UndeterminedAt(WorldInstant when) =>
        AllAt(when).Where(a => a.State == AvailabilityState.Undetermined).ToList();

    /// <summary>The life status of a person at <paramref name="when"/>, or <c>null</c> when the person has no life record.</summary>
    public LifeEvaluation? LifeAt(EntityId person, WorldInstant when) =>
        _lives.TryGetValue(person, out var life) ? life.StatusAt(when) : null;

    /// <summary>The relationships of a kind valid at <paramref name="when"/>, by their own effective validity.</summary>
    public IReadOnlyList<EffectiveRelationship> RelationshipsAt(RelationshipKind kind, WorldInstant when) =>
        _relationships.Where(r => r.Original.Kind == kind && r.IsValidAt(when))
            .OrderBy(r => r.Original.Id.Value, StringComparer.Ordinal).ToList();

    /// <summary>The persons who live in <paramref name="building"/> at <paramref name="when"/>: a residency valid at the date and a person who is available.</summary>
    public IReadOnlyList<EntityId> ResidentsOf(EntityId building, WorldInstant when) =>
        Sorted(RelationshipsAt(RelationshipKind.Residency, when)
            .Where(r => r.Original.Target == building && r.Original.Holder.Kind == EntityKind.Person)
            .Select(r => r.Original.Holder)
            .Where(h => AvailabilityAt(h, when)?.State == AvailabilityState.Available)
            .Distinct());

    /// <summary>The interiors (premises) of <paramref name="building"/> available at <paramref name="when"/>: binding valid, building and interior available.</summary>
    public IReadOnlyList<EntityId> InteriorsOf(EntityId building, WorldInstant when)
    {
        if (AvailabilityAt(building, when)?.State != AvailabilityState.Available)
        {
            return [];
        }

        return Sorted(_interiors
            .Where(b => b.Building == building && b.Validity.At(when) == ValidityStatus.Valid)
            .Select(b => b.Premises)
            .Where(i => AvailabilityAt(i, when)?.State == AvailabilityState.Available)
            .Distinct());
    }

    // ==== build ============================================================================================================

    /// <summary>
    /// Builds the world view of a Content_Lock from the installed packages. Content that is installed but not in the lock is ignored
    /// (its identities are only remembered so that they answer <see cref="AvailabilityReason.OutsideLock"/>). Any finding, including a
    /// missing or mismatched locked package, gives diagnostics and no view.
    /// </summary>
    public static WorldViewResult Build(
        IReadOnlyList<LockedPackage> lockEntries,
        IReadOnlyList<InstalledPackage> installed,
        IEntityMergeRule? mergeRule = null,
        IReadOnlyList<AppliedDependency>? appliedDependencies = null)
    {
        ArgumentNullException.ThrowIfNull(lockEntries);
        ArgumentNullException.ThrowIfNull(installed);
        var recorded = appliedDependencies ?? [];
        var diagnostics = new List<WorldDiagnostic>();

        // ---- 1. the lock: exact revisions, closed, no duplicates (contracts 4.6, R22.2, R22.4) ----
        var lockedPackages = new Dictionary<AuthoredId, InstalledPackage>();
        var seenInLock = new HashSet<AuthoredId>();
        foreach (var entry in lockEntries)
        {
            if (!seenInLock.Add(entry.Id))
            {
                diagnostics.Add(new(WorldDiagnosticCodes.LockListsPackageTwice, entry.Id.Value, $"The Content_Lock lists package '{entry.Id}' more than once."));
                continue;
            }

            var candidates = installed.Where(p => p.Id == entry.Id && p.Revision == entry.Revision).ToList();
            if (candidates.Count == 0)
            {
                diagnostics.Add(new(WorldDiagnosticCodes.LockedRevisionUnavailable, entry.Id.Value, $"Locked revision {entry.Revision} of package '{entry.Id}' is not installed. No other revision is substituted."));
            }
            else if (candidates.Any(p => p.Digest != entry.Digest))
            {
                diagnostics.Add(new(WorldDiagnosticCodes.DigestConflict, entry.Id.Value, $"Installed revision {entry.Revision} of package '{entry.Id}' does not have the locked digest."));
            }
            else
            {
                lockedPackages[entry.Id] = candidates[0];
            }
        }

        // The lock records the dependency edges that were applied when it was created (Owner decision 2 of task 2.18). A recorded edge whose package or target is not in the
        // lock (at the recorded revision) means the lock is not closed.
        foreach (var edge in recorded)
        {
            var from = lockEntries.FirstOrDefault(l => l.Id == edge.Package);
            var target = lockEntries.FirstOrDefault(l => l.Id == edge.Target);
            if (from is null)
            {
                diagnostics.Add(new(WorldDiagnosticCodes.LockNotClosed, edge.Package.Value, $"The Content_Lock records an applied dependency of package '{edge.Package}', which is not in the lock."));
            }
            else if (target is null || target.Revision != edge.TargetRevision)
            {
                diagnostics.Add(new(WorldDiagnosticCodes.LockNotClosed, edge.Package.Value, $"The Content_Lock records that '{edge.Package}' depends on '{edge.Target}' (revision {edge.TargetRevision}), which is not in the lock at that revision."));
            }
        }

        // A required dependency must be in the lock. An optional dependency is applied only if the lock records it, so an optional dependency that is not recorded is
        // ignored whether or not its target is installed or even locked (installing content later never changes the lock, Property 6 and 8).
        foreach (var package in lockedPackages.Values)
        {
            foreach (var dependency in package.Dependencies.Where(dep => !dep.Optional && !lockedPackages.ContainsKey(dep.Package) && lockEntries.All(l => l.Id != dep.Package)))
            {
                diagnostics.Add(new(WorldDiagnosticCodes.LockNotClosed, package.Id.Value, $"Locked package '{package.Id}' depends on '{dependency.Package}', which is not in the Content_Lock."));
            }
        }

        if (diagnostics.Count > 0)
        {
            return Fail(diagnostics);
        }

        // Only applied dependencies establish precedence (contracts 4.3 and 14.6, Owner decision 8 of task 2.17 and decision 2 of round 2 of task 2.18): a required
        // dependency whose target is in the lock, and an optional dependency only when the lock records it as applied. What is installed now never decides.
        var recordedEdges = recorded.Select(e => (e.Package, e.Target)).ToHashSet();
        var applied = lockedPackages.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.Dependencies
                .Where(d => lockedPackages.ContainsKey(d.Package) && (!d.Optional || recordedEdges.Contains((kv.Key, d.Package))))
                .Select(d => d.Package)
                .ToList());
        var closures = lockedPackages.Keys.ToDictionary(id => id, id => Closure(id, applied));
        var outsideInstalled = installed.Where(p => !lockedPackages.TryGetValue(p.Id, out var l) || l.Revision != p.Revision).ToList();

        // ---- 2. definitions, typed merge, unresolved duplicates (REF-004) ----
        var entities = new Dictionary<EntityId, Resolved>();
        var contested = new Dictionary<EntityIdentity, HashSet<AuthoredId>>();
        // A definition without a validity is reported at this content-loading boundary (SFC-WORLD-006). The build fails anyway, so the
        // definition is carried on as explicitly unknown only to avoid follow-up findings.
        var definitions = lockedPackages.Values
            .OrderBy(p => p.Id.Value, StringComparer.Ordinal)
            .SelectMany(p => p.Entities.Select(e => (Package: p.Id, Definition: e)))
            .Select(x =>
            {
                if (x.Definition.Validity is null)
                {
                    diagnostics.Add(new(WorldDiagnosticCodes.MissingValidity, x.Definition.Id.Identity.Text, $"The definition of '{x.Definition.Id.Identity}' in package '{x.Package}' has no validity. Always, an interval or unknown must be written explicitly."));
                    return (x.Package, Definition: x.Definition with { Validity = EntityValidity.Unknown });
                }

                return x;
            })
            .ToList()
            .GroupBy(x => x.Definition.Id.Identity);
        foreach (var group in definitions)
        {
            var list = group.ToList();
            if (list.Count == 1)
            {
                entities[list[0].Definition.Id] = new(list[0].Definition, new HashSet<AuthoredId> { list[0].Package });
                continue;
            }

            var merged = TryMergeGroup(list, lockedPackages, closures, mergeRule);
            if (merged is null)
            {
                contested[group.Key] = list.Select(x => x.Package).ToHashSet();
                diagnostics.Add(new(WorldDiagnosticCodes.DuplicateIdentity, group.Key.Text, $"Identifier '{group.Key.Text}' is defined more than once without a merge: {string.Join(", ", list.Select(x => x.Package.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))}."));
            }
            else
            {
                entities[merged.Definition.Id] = new(merged.Definition, merged.Packages);
            }
        }

        var byIdentity = entities.Values.ToDictionary(r => r.Definition.Id.Identity);
        var outsideLock = new HashSet<EntityId>(outsideInstalled.SelectMany(p => p.Entities).Select(e => e.Id).Where(id => !entities.ContainsKey(id) && !contested.ContainsKey(id.Identity)));
        var outsideIdentities = outsideInstalled.SelectMany(p => p.Entities).Select(e => e.Id.Identity).ToHashSet();

        ReferenceCheck Check(AuthoredId from, EntityId target, string subject, params EntityKind[] allowed)
        {
            var closure = closures[from];
            if (contested.TryGetValue(target.Identity, out var contributors))
            {
                return contributors.Overlaps(closure)
                    ? new(WorldDiagnosticCodes.AmbiguousReference, subject, $"'{target.Identity}' is defined more than once.", ReferenceScope.None)
                    : Missing(subject, target, ReferenceScope.OutsideClosure);
            }

            if (!byIdentity.TryGetValue(target.Identity, out var resolved))
            {
                return Missing(subject, target, outsideIdentities.Contains(target.Identity) ? ReferenceScope.OutsideLock : ReferenceScope.Undefined);
            }

            if (!resolved.Packages.Overlaps(closure))
            {
                return Missing(subject, target, ReferenceScope.OutsideClosure);
            }

            return resolved.Definition.Id.Kind != target.Kind || !allowed.Contains(resolved.Definition.Id.Kind)
                ? new(WorldDiagnosticCodes.WrongKindReference, subject, $"'{target.Identity}' is a {EntityKindNames.ToContentName(resolved.Definition.Id.Kind)}, which this reference does not allow.", ReferenceScope.None)
                : default;
        }

        void Report(ReferenceCheck check)
        {
            if (check.Code is not null)
            {
                diagnostics.Add(new(check.Code, check.Subject!, check.Message!, check.Scope));
            }
        }

        // ---- 3. life records ----
        var lives = new Dictionary<EntityId, PersonLife>();
        foreach (var package in lockedPackages.Values.OrderBy(p => p.Id.Value, StringComparer.Ordinal))
        {
            foreach (var record in package.Lives)
            {
                var before = diagnostics.Count;
                Report(Check(package.Id, record.Person, record.Person.Identity.Text, EntityKind.Person));
                if (diagnostics.Count != before)
                {
                    continue;
                }

                if (!lives.TryAdd(record.Person, record.Life))
                {
                    diagnostics.Add(new(WorldDiagnosticCodes.DuplicateLifeRecord, record.Person.Identity.Text, $"Person '{record.Person.Identity}' has more than one life record."));
                    continue;
                }

                foreach (var problem in record.Life.Inconsistencies())
                {
                    diagnostics.Add(new(WorldDiagnosticCodes.InconsistentLifeRecord, record.Person.Identity.Text, problem));
                }
            }
        }

        // ---- 3b. presence consistency (SFC-WORLD-001). The authored presence is read here and nowhere else: it never decides a life status. ----
        foreach (var presented in entities.Values.Where(r => r.Definition.Id.Kind == EntityKind.Person && r.Definition.Presence == HistoricalPresence.Deceased).OrderBy(r => r.Definition.Id.ToString(), StringComparer.Ordinal))
        {
            if (!lives.TryGetValue(presented.Definition.Id, out var presentedLife) || !presentedLife.EstablishesDeath)
            {
                diagnostics.Add(new(WorldDiagnosticCodes.PresenceInconsistentWithLife, presented.Definition.Id.Identity.Text, $"Person '{presented.Definition.Id.Identity}' is presented as deceased, but the life record does not establish a death or a deceased status."));
            }
        }

        // ---- 4. relationships and terminations ----
        var relationshipOwner = new Dictionary<AuthoredId, (AuthoredId Package, DatedRelationship Relationship)>();
        var duplicateRelationships = new HashSet<AuthoredId>();
        foreach (var package in lockedPackages.Values.OrderBy(p => p.Id.Value, StringComparer.Ordinal))
        {
            foreach (var relationship in package.Relationships)
            {
                var before = diagnostics.Count;
                // Residency is a relationship of a person. Ownership and tenancy may have a person, a household or a business as the party.
                // The place is premises or a building (contracts 14.4).
                Report(relationship.Kind == RelationshipKind.Residency
                    ? Check(package.Id, relationship.Holder, relationship.Id.Value, EntityKind.Person)
                    : Check(package.Id, relationship.Holder, relationship.Id.Value, EntityKind.Person, EntityKind.Household, EntityKind.Business));
                Report(Check(package.Id, relationship.Target, relationship.Id.Value, EntityKind.Building, EntityKind.Premises));
                if (diagnostics.Count != before)
                {
                    continue;
                }

                if (!relationshipOwner.TryAdd(relationship.Id, (package.Id, relationship)))
                {
                    if (duplicateRelationships.Add(relationship.Id))
                    {
                        diagnostics.Add(new(WorldDiagnosticCodes.DuplicateRelationshipId, relationship.Id.Value, $"Relationship identifier '{relationship.Id}' is used by more than one relationship."));
                    }
                }
            }
        }

        var allTerminations = lockedPackages.Values
            .OrderBy(p => p.Id.Value, StringComparer.Ordinal)
            .SelectMany(p => p.Terminations.Select(t => (Package: p.Id, Termination: t)))
            .ToList();
        var effective = new Dictionary<AuthoredId, EffectiveRelationship>();
        foreach (var group in allTerminations.GroupBy(x => x.Termination.Relationship))
        {
            var items = group.ToList();
            if (duplicateRelationships.Contains(group.Key))
            {
                diagnostics.Add(new(WorldDiagnosticCodes.AmbiguousReference, group.Key.Value, $"Relationship '{group.Key}' is defined more than once."));
                continue;
            }

            if (!relationshipOwner.TryGetValue(group.Key, out var owner) || !closures[items[0].Package].Contains(owner.Package))
            {
                var inOther = relationshipOwner.ContainsKey(group.Key);
                var onlyOutside = !inOther && outsideInstalled.Any(p => p.Relationships.Any(r => r.Id == group.Key));
                diagnostics.Add(new(WorldDiagnosticCodes.MissingReference, group.Key.Value, $"Relationship '{group.Key}' cannot be found to end it.", inOther ? ReferenceScope.OutsideClosure : onlyOutside ? ReferenceScope.OutsideLock : ReferenceScope.Undefined));
                continue;
            }

            var original = owner.Relationship;
            if (items.Count > 1)
            {
                diagnostics.Add(new(WorldDiagnosticCodes.MultipleTerminations, group.Key.Value, $"Relationship '{group.Key}' has {items.Count} terminations. A relationship ends once."));
                continue;
            }

            var termination = items[0].Termination;
            if (original.Validity.From is { } start && termination.EffectiveEnd <= start)
            {
                diagnostics.Add(new(WorldDiagnosticCodes.InvalidRelationshipEnd, group.Key.Value, $"The end of relationship '{group.Key}' is not after its start."));
            }
            else if (original.Validity.ToExclusive is { } stated && termination.EffectiveEnd >= stated)
            {
                diagnostics.Add(new(WorldDiagnosticCodes.TerminationDoesNotShorten, group.Key.Value, $"The termination of relationship '{group.Key}' does not end it before its stated end."));
            }
            else
            {
                effective[group.Key] = new(original, ClosedAt(original.Validity, termination.EffectiveEnd), termination);
            }
        }

        var relationships = relationshipOwner
            .Where(kv => !duplicateRelationships.Contains(kv.Key))
            .OrderBy(kv => kv.Key.Value, StringComparer.Ordinal)
            .Select(kv => effective.TryGetValue(kv.Key, out var e) ? e : new EffectiveRelationship(kv.Value.Relationship, kv.Value.Relationship.Validity, null))
            .ToList();

        // ---- 4b. overlap of one kind, party and place on the effective validity, terminations included (SFC-WORLD-003) ----
        foreach (var group in relationships.GroupBy(r => (r.Original.Kind, r.Original.Holder, r.Original.Target)))
        {
            var list = group.OrderBy(r => r.Original.Id.Value, StringComparer.Ordinal).ToList();
            for (var i = 0; i < list.Count; i++)
            {
                for (var j = i + 1; j < list.Count; j++)
                {
                    if (list[i].Effective.Overlaps(list[j].Effective))
                    {
                        diagnostics.Add(new(WorldDiagnosticCodes.OverlappingRelationship, $"{list[i].Original.Id.Value},{list[j].Original.Id.Value}", $"Relationships '{list[i].Original.Id}' and '{list[j].Original.Id}' have the same kind, party and place and overlap in time."));
                    }
                }
            }
        }

        // ---- 4c. a residency that extends past the definite death of its resident is kept as authored and reported as a warning (SFC-WORLD-007) ----
        foreach (var residency in relationships.Where(r => r.Original.Kind == RelationshipKind.Residency))
        {
            if (lives.TryGetValue(residency.Original.Holder, out var residentLife)
                && residentLife.CertainlyDeadFrom is { } deadFrom
                && (residency.Effective.ToExclusive is not { } end || end.Milliseconds > deadFrom))
            {
                diagnostics.Add(new(WorldDiagnosticCodes.ResidencyAfterDeath, residency.Original.Id.Value, $"Residency '{residency.Original.Id}' extends past the death of '{residency.Original.Holder.Identity}'. The person is not a living resident from the death.", ReferenceScope.None, WorldSeverity.Warning));
            }
        }

        // ---- 5. interior bindings: building identity, premises only, reference scope, validity within the building (C4) ----
        var interiors = new List<InteriorBinding>();
        foreach (var package in lockedPackages.Values.OrderBy(p => p.Id.Value, StringComparer.Ordinal))
        {
            foreach (var binding in package.Interiors)
            {
                var before = diagnostics.Count;
                var subject = binding.Premises.Identity.Text;
                Report(Check(package.Id, binding.Premises, subject, EntityKind.Premises));
                Report(Check(package.Id, binding.Building, subject, EntityKind.Building));
                if (diagnostics.Count != before)
                {
                    continue;
                }

                if (!WithinValidity(binding.Validity, byIdentity[binding.Building.Identity].Definition.Validity!))
                {
                    diagnostics.Add(new(WorldDiagnosticCodes.InteriorOutsideBuildingValidity, subject, $"The interior binding of '{binding.Premises.Identity}' is not within the validity of building '{binding.Building.Identity}'."));
                    continue;
                }

                interiors.Add(binding);
            }
        }

        return diagnostics.Any(d => d.Severity == WorldSeverity.Error)
            ? Fail(diagnostics)
            : new(new WorldView(entities, outsideLock, lives, relationships, interiors), SortDiagnostics(diagnostics));
    }

    private static List<WorldDiagnostic> SortDiagnostics(List<WorldDiagnostic> diagnostics) =>
        diagnostics.OrderBy(d => d.Code, StringComparer.Ordinal).ThenBy(d => d.Subject, StringComparer.Ordinal).ThenBy(d => d.Message, StringComparer.Ordinal).ToList();
    private static TimeInterval ClosedAt(TimeInterval validity, WorldInstant end) =>
        validity.From is { } from ? TimeInterval.Between(from, end) : TimeInterval.EndingBefore(end);

    // True when the binding is certainly inside the building's validity. An unknown validity on either side cannot be compared here and is
    // decided at query time (the interior is available only while the building is).
    private static bool WithinValidity(EntityValidity inner, EntityValidity outer)
    {
        if (outer.Form != ValidityForm.Interval || inner.Form == ValidityForm.Unknown)
        {
            return true;
        }

        if (inner.Form == ValidityForm.Always)
        {
            return false;
        }

        var o = outer.Interval!;
        var i = inner.Interval!;
        var startOk = o.From is not { } of || (i.From is { } inf && inf >= of);
        var endOk = o.ToExclusive is not { } ot || (i.ToExclusive is { } it && it <= ot);
        return startOk && endOk;
    }

    private static WorldViewResult Fail(List<WorldDiagnostic> diagnostics) =>
        new(null, SortDiagnostics(diagnostics));

    private static HashSet<AuthoredId> Closure(AuthoredId root, Dictionary<AuthoredId, List<AuthoredId>> applied)
    {
        var seen = new HashSet<AuthoredId> { root };
        var queue = new Queue<AuthoredId>([root]);
        while (queue.Count > 0)
        {
            foreach (var dependency in applied[queue.Dequeue()])
            {
                if (seen.Add(dependency))
                {
                    queue.Enqueue(dependency);
                }
            }
        }

        return seen;
    }

    private sealed record MergeOutcome(EntityDefinition Definition, IReadOnlySet<AuthoredId> Packages);

    // Merges several definitions of one identity when a typed rule exists, every kind agrees, each comes from a different package, and the
    // packages form a dependency chain (the later one depends on the earlier). Otherwise the duplicate stays unresolved.
    private static MergeOutcome? TryMergeGroup(
        List<(AuthoredId Package, EntityDefinition Definition)> list,
        Dictionary<AuthoredId, InstalledPackage> packages,
        Dictionary<AuthoredId, HashSet<AuthoredId>> closures,
        IEntityMergeRule? rule)
    {
        if (rule is null
            || list.Select(x => x.Package).Distinct().Count() != list.Count
            || list.Select(x => x.Definition.Id.Kind).Distinct().Count() != 1)
        {
            return null;
        }

        // Dependency order: a package that depends (directly or through others) on another comes later. Every pair must be ordered.
        var ordered = new List<(AuthoredId Package, EntityDefinition Definition)>();
        var remaining = list.ToList();
        while (remaining.Count > 0)
        {
            var next = remaining.Where(a => remaining.All(b => b.Package == a.Package || closures[b.Package].Contains(a.Package))).ToList();
            if (next.Count != 1)
            {
                return null;
            }

            ordered.Add(next[0]);
            remaining.Remove(next[0]);
        }

        var current = ordered[0].Definition;
        for (var i = 1; i < ordered.Count; i++)
        {
            if (!rule.TryMerge(current, ordered[i].Definition, out var merged) || merged.Id != current.Id)
            {
                return null;
            }

            current = merged;
        }

        return new(current, ordered.Select(x => x.Package).ToHashSet());
    }

    private readonly record struct ReferenceCheck(string? Code, string? Subject, string? Message, ReferenceScope Scope);

    private static ReferenceCheck Missing(string subject, EntityId target, ReferenceScope scope) =>
        new(WorldDiagnosticCodes.MissingReference, subject, scope switch
        {
            ReferenceScope.OutsideClosure => $"'{target.Identity}' is defined in the lock but outside the dependency closure of the referencing package.",
            ReferenceScope.OutsideLock => $"'{target.Identity}' is defined only in installed content that is not in the Content_Lock.",
            _ => $"'{target.Identity}' is not defined.",
        }, scope);
}
