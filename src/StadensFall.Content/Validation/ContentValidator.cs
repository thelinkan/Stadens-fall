using StadensFall.Content.Behaviour;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Resolution;
using StadensFall.Content.Schema;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.Core.World;

namespace StadensFall.Content.Validation;

/// <summary>
/// The result of validating a set of installed packages: every diagnostic, sorted by contracts 9.3, the parsed candidate packages and the usable packages.
/// <para>
/// <b>Candidates are inert data, usable packages are content (Property 29, Owner decision 1 of task 2.15, contracts section 6).</b> <see cref="Candidates"/> holds what
/// parsed, kept so that tools can show diagnostics next to the data. It is never executed and never world content, even when the result has no errors; nothing
/// that produces game content may read it. <see cref="UsablePackages"/> is the only set that may become world content or take part in content resolution.
/// </para>
/// </summary>
public sealed class ContentValidationResult
{
    internal ContentValidationResult(
        IReadOnlyList<Diagnostic> diagnostics,
        IReadOnlyList<LoadedPackage> candidates,
        IReadOnlyList<LoadedPackage> usablePackages,
        IReadOnlyDictionary<string, int> dropped)
    {
        Diagnostics = diagnostics;
        Candidates = candidates;
        UsablePackages = usablePackages;
        DroppedPerCode = dropped;
    }

    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>
    /// Every installed package that was parsed by the loader without a file, package or schema error (all installed revisions), sorted by package id and revision.
    /// Inert candidate data for diagnostics and tools, not validated content: a candidate may carry errors found by a later layer (reference, dependency, scenario,
    /// history). Never used as world content.
    /// </summary>
    public IReadOnlyList<LoadedPackage> Candidates { get; }

    /// <summary>
    /// The validated content that the game may use: the chosen revision of every installed package, in dependency order (dependencies first), and only when
    /// the whole installed set validated without an error diagnostic. Otherwise it is empty. The rule is all or nothing on purpose (contracts section 6): it needs no attribution of a
    /// finding to a package, so a package with an error, a package whose dependency closure contains one, a revision installed twice (<c>SFC-REF-004</c>,
    /// <c>SFC-DEP-007</c>), a finding without a package and a diagnostic dropped by the per-code cap can never be usable. Warnings and information do not block.
    /// </summary>
    public IReadOnlyList<LoadedPackage> UsablePackages { get; }

    /// <summary>Diagnostics that were not kept because the per-code cap was reached (contracts 9.3).</summary>
    public IReadOnlyDictionary<string, int> DroppedPerCode { get; }

    public bool HasErrors => Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
}

/// <summary>
/// The layered Content_Validator (task 2.9, contracts sections 6 and 9, requirements R18 to R21). It adds no second loading path: every package goes through
/// <see cref="ContentLoader"/> (file and package, schema and manifest-level dependency layers, with the kind schemas), then:
/// <list type="number">
/// <item>dependency resolution of the installed set (<see cref="DependencyResolver"/>, contracts 4.3) and the dependency-ordered merge
/// (<see cref="DefinitionMerger"/>, <c>SFC-REF-004</c> for identifier reuse), which are the dependency and identity layers;</item>
/// <item>the reference layer over the chosen revisions: <c>x-sf-ref</c>, instants and resource paths (<see cref="AnnotationChecker"/>), and, in the
/// <see cref="ValidationProfile.Release"/> profile, reserved namespaces (<c>SFC-REF-005</c>, contracts 3.1);</item>
/// <item>the scenario layer, on the chosen revisions;</item>
/// <item>the historical layer: mystery windows and the campaign sequence over all installed revisions (<see cref="CampaignChronology"/>).</item>
/// </list>
/// A failure in one layer suppresses only the checks that need its output (contracts 6): a package that does not load is reported and left out of the
/// later layers, the other packages are still checked. The result never depends on discovery or file order.
/// The scenario layer (<see cref="ScenarioChecker"/>, contracts 3.7 to 3.10) runs the pure rules of the namespace <c>StadensFall.Content.Validation.Semantics</c> over the
/// definitions of the kinds person, attribute_vocabulary, proposition, narrative_entry, cover_story and case_relevance, and published-revision compatibility that needs no lock
/// (<see cref="RevisionCompatibility"/>, contracts 4.3) runs after it.
/// </summary>
public sealed partial class ContentValidator
{
    private readonly ContentLoader _loader;
    private readonly SchemaOrder _order;
    private readonly ICivilTimeRules _time;
    private readonly MergeRuleRegistry _mergeRules;
    private readonly ValidationProfile _profile;
    private readonly int _capPerCode;
    private readonly BehaviourRegistry? _behaviours;

    public ContentValidator(
        EngineProfile engine,
        ISchemaValidator schemas,
        ICivilTimeRules time,
        ValidationProfile profile = ValidationProfile.Development,
        SchemaCatalogue? catalogue = null,
        MergeRuleRegistry? mergeRules = null,
        int capPerCode = 100,
        BehaviourRegistry? behaviours = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(schemas);
        ArgumentNullException.ThrowIfNull(time);
        var effective = catalogue ?? SchemaCatalogue.FromEmbedded(1);
        _loader = new ContentLoader(engine, schemas, time, profile: profile, catalogue: effective);
        _order = new SchemaOrder(effective);
        _time = time;
        _mergeRules = mergeRules ?? new MergeRuleRegistry();
        _profile = profile;
        _capPerCode = capPerCode;
        _behaviours = behaviours;
    }

    /// <summary>Discovers the package roots below a content directory (contracts section 1) and validates them.</summary>
    public ContentValidationResult ValidateContentRoot(IPackageSource contentRoot)
    {
        ArgumentNullException.ThrowIfNull(contentRoot);
        var (packages, discovery) = PackageDiscovery.Discover(contentRoot);
        return Validate(packages.Select(p => p.Source), discovery);
    }

    /// <summary>
    /// Validates installed packages, one source per package root. This is the <b>global</b> validation: all or nothing over the whole installed set, with the campaign
    /// chronology checks of contracts 8.4 across every supported revision of every entry.
    /// </summary>
    public ContentValidationResult Validate(IEnumerable<IPackageSource> sources, IEnumerable<Diagnostic>? earlier = null) =>
        ValidateCore(sources, earlier, null);

    /// <summary>
    /// The validation of a set. With <paramref name="contentLock"/> the set is the exact locked closure of one Case (task 2.18): the dependency edges are those that the lock
    /// recorded (an optional dependency that is not recorded is not applied, whatever the set contains), and the campaign checks are those of one locked Case
    /// (<see cref="CampaignChronology.CheckLockedCase"/>) instead of the whole-sequence chronology.
    /// </summary>
    private ContentValidationResult ValidateCore(IEnumerable<IPackageSource> sources, IEnumerable<Diagnostic>? earlier, ContentLock? contentLock)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var sink = new DiagnosticCollector(_capPerCode);
        sink.AddRange(earlier ?? []);

        var loaded = new List<LoadedPackage>();
        var failed = new HashSet<string>(StringComparer.Ordinal); // packages that were rejected: the loader reported an error and kept none of them
        foreach (var source in sources)
        {
            var result = _loader.Load(source);
            sink.AddRange(result.Diagnostics);
            sink.AddDropped(result.Dropped);
            if (result.Package is not null)
            {
                loaded.Add(result.Package);
            }
            else
            {
                failed.UnionWith(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error && d.Subject.PackageId is not null).Select(d => d.Subject.PackageId!));
            }
        }

        loaded = [.. loaded.OrderBy(p => p.Manifest.PackageId.Value, StringComparer.Ordinal).ThenBy(p => p.Manifest.Revision)];
        if (contentLock is not null)
        {
            loaded = [.. loaded.Select(p => WithRecordedDependencies(p, contentLock))];
        }

        // Dependency and identity layers: the chosen revision of every installed package id.
        var roots = loaded.Select(p => p.Manifest.PackageId).DistinctBy(id => id.Value).ToList();
        var resolution = DependencyResolver.Resolve(loaded.Select(p => p.Manifest), roots);
        sink.AddRange(resolution.Diagnostics);
        sink.AddDropped(resolution.Dropped);
        // One installed copy per chosen revision. "Used once" means only this: a revision installed twice with identical content is still an error (SFC-REF-004, reported
        // by the resolver, so the result HasErrors) and the set is never accepted content; the single copy is used only so that the other diagnostics can be computed
        // without a crash. A revision installed with different digests is SFC-DEP-007, and neither copy is used.
        var chosen = loaded.Where(p => resolution.Packages.Any(m => m.PackageId == p.Manifest.PackageId && m.Revision == p.Manifest.Revision))
            .DistinctBy(p => (p.Manifest.PackageId.Value, p.Manifest.Revision)).ToList();
        var content = DefinitionMerger.Merge(resolution, chosen, _mergeRules);
        sink.AddRange(content.Diagnostics);
        sink.AddDropped(content.Dropped);

        // Reference layer (annotations) over every loaded revision. Only the chosen revisions have a dependency closure to resolve in.
        var annotations = new AnnotationChecker(_order, _time, _behaviours);
        var references = new ReferenceContext(content, resolution, failed);
        foreach (var package in loaded)
        {
            var isChosen = chosen.Contains(package);
            annotations.Check(package, isChosen ? references : null, sink);
            if (_profile == ValidationProfile.Release)
            {
                CheckReservedNamespaces(package, sink);
            }
        }

        // Scenario layer (contracts 3.7 to 3.9): chosen revisions only, because the rules read definitions of the dependency closure.
        var scenario = new ScenarioChecker(references);
        foreach (var package in chosen)
        {
            scenario.Check(package, sink);
        }

        // Published-revision compatibility that needs no Content_Lock (contracts 4.3). The lock-dependent checks are in ValidateLocked (task 2.18).
        RevisionCompatibility.Check(loaded, _profile, sink);
        DependentCompatibility.Check(loaded, chosen, annotations, _mergeRules, _capPerCode, sink);

        if (contentLock is null)
        {
            new CampaignChronology(_time).Check(loaded, sink);
        }
        else
        {
            new CampaignChronology(_time).CheckLockedCase(loaded, contentLock.ActiveMystery, sink);
        }

        var diagnostics = sink.ToSortedList();
        return new ContentValidationResult(diagnostics, loaded, UsableOf(diagnostics, loaded, chosen, resolution), sink.Dropped);
    }

    // Under a lock only the dependencies that the lock applied exist: every required one, and an optional one only when the lock records the edge (Owner decision 2 of
    // round 2 of task 2.18). The manifest is otherwise unchanged (the digest is that of the file).
    private static LoadedPackage WithRecordedDependencies(LoadedPackage package, ContentLock contentLock)
    {
        var kept = package.Manifest.Dependencies
            .Where(d => !d.Optional || contentLock.AppliedDependencies.Any(e => e.Package == package.Manifest.PackageId && e.Target == d.Package))
            .ToList();
        return kept.Count == package.Manifest.Dependencies.Count
            ? package
            : new LoadedPackage(package.Manifest with { Dependencies = kept }, package.Documents, package.Resources, package.Source);
    }

    // The usable set (contracts 6, Property 29). Fail closed: any error diagnostic (a retained error covers every dropped one of its code), a revision that is installed
    // more than once, or a chosen set that differs from the resolution gives nothing. Content is never used because a check that could have rejected it did not run.
    private static IReadOnlyList<LoadedPackage> UsableOf(IReadOnlyList<Diagnostic> diagnostics, List<LoadedPackage> loaded, List<LoadedPackage> chosen, DependencyResolution resolution)
    {
        var installedTwice = loaded.GroupBy(p => (p.Manifest.PackageId.Value, p.Manifest.Revision)).Any(g => g.Count() > 1);
        if (installedTwice || diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error) || chosen.Count != resolution.Packages.Count)
        {
            return [];
        }

        return [.. resolution.Packages.Select(m => chosen.First(p => p.Manifest.PackageId == m.PackageId && p.Manifest.Revision == m.Revision))];
    }

    // Release profile (contracts 3.1): test, engine, core, system and gen are rejected. Whether a package is official is not decidable here (no signing, OD-29),
    // so the official namespace stays a convention that is not checked.
    private static void CheckReservedNamespaces(LoadedPackage package, DiagnosticCollector sink)
    {
        void Check(AuthoredId id, DiagnosticLocation where, string what)
        {
            if (ReservedNamespaces.IsRejectedInRelease(id.Namespace))
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.RefReservedNamespace,
                    $"The namespace '{id.Namespace}' of {what} '{id}' is reserved and is not allowed in a release (contracts 3.1).",
                    where));
            }
        }

        Check(package.Manifest.PackageId, new DiagnosticLocation(package.Manifest.PackageId.Value, package.Manifest.Revision, PackageDiscovery.ManifestFileName, "/package_id"), "the package");
        foreach (var definition in package.Definitions)
        {
            Check(definition.Id, new DiagnosticLocation(package.Manifest.PackageId.Value, package.Manifest.Revision, definition.File, definition.Pointer + "/id", definition.Id.Value), "the definition");
        }
    }
}
