using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Resolution;
using StadensFall.Content.Schema;
using StadensFall.Core.Identity;
using StadensFall.Content.Behaviour;
using StadensFall.Content.Manifest;
using StadensFall.Core.Time;

namespace StadensFall.Content.Validation;

/// <summary>Everything that reference resolution needs: the resolved definitions and the dependency closure of the package that is checked.</summary>
internal sealed class ReferenceContext(ResolvedContentSet content, DependencyResolution resolution, IReadOnlySet<string>? failedPackages = null)
{
    private const string ManifestFile = "manifest.json";

    private readonly Dictionary<string, ResolvedDefinition> _byId = content.Definitions.ToDictionary(d => d.Id.Value, StringComparer.Ordinal);
    private readonly Dictionary<string, AuthoredId> _packageIds = resolution.Packages.ToDictionary(p => p.PackageId.Value, p => p.PackageId, StringComparer.Ordinal);

    private readonly Dictionary<string, ContestedIdentifier> _contested = content.Contested.ToDictionary(c => c.Id, StringComparer.Ordinal);

    /// <summary>The definition of an identifier. Null when it is not defined and also when it is contested (<see cref="FindContested"/>): a rule that needs the target is skipped in both cases.</summary>
    public ResolvedDefinition? Find(string id) => _byId.GetValueOrDefault(id);

    /// <summary>Every resolved definition of the content set (task 2.16: the scenario layer collects what a person holds).</summary>
    public IReadOnlyList<ResolvedDefinition> Definitions => content.Definitions;

    /// <summary>The definitions of an identifier that is defined more than once with no merge (<c>SFC-REF-004</c>), or null.</summary>
    public ContestedIdentifier? FindContested(string id) => _contested.GetValueOrDefault(id);

    /// <summary>
    /// The required dependencies of <paramref name="from"/>, direct or through resolved packages, that are not part of the resolution (<c>SFC-DEP-001</c>): either
    /// the package failed to load (rejected, its load errors are reported) or it is not installed. Sorted by package id. Optional dependencies are not included.
    /// An unresolved reference in <paramref name="from"/> may be a consequence of one of them (contracts 3.2).
    /// </summary>
    public IReadOnlyList<UnresolvedDependency> UnresolvedDependencies(AuthoredId from)
    {
        var byId = resolution.Packages.ToDictionary(m => m.PackageId.Value, StringComparer.Ordinal);
        var result = new Dictionary<string, UnresolvedDependency>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>([from.Value]);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!visited.Add(id) || !byId.TryGetValue(id, out var manifest))
            {
                continue;
            }

            for (var i = 0; i < manifest.Dependencies.Count; i++)
            {
                var dependency = manifest.Dependencies[i];
                var target = dependency.Package.Value;
                if (byId.ContainsKey(target))
                {
                    queue.Enqueue(target);
                }
                else if (!dependency.Optional && !result.ContainsKey(target))
                {
                    result[target] = new UnresolvedDependency(
                        target,
                        failedPackages?.Contains(target) == true,
                        new DiagnosticLocation(manifest.PackageId.Value, manifest.Revision, ManifestFile, $"/dependencies/{i}"));
                }
            }
        }

        return [.. result.Values.OrderBy(d => d.PackageId, StringComparer.Ordinal)];
    }

    /// <summary>True when <paramref name="package"/> is in the dependency closure of <paramref name="from"/>, which includes <paramref name="from"/> itself.</summary>
    public bool InClosure(AuthoredId from, string package) =>
        string.Equals(from.Value, package, StringComparison.Ordinal)
        || (_packageIds.TryGetValue(package, out var id) && resolution.DependsOn(from, id));
}

/// <summary>A required dependency that is not in the resolution: rejected (it failed to load) or not installed, and where the requirer declares it (the subject of <c>SFC-DEP-001</c>).</summary>
internal sealed record UnresolvedDependency(string PackageId, bool Rejected, DiagnosticLocation Declared);

/// <summary>
/// The semantics of the schema annotations over loaded definitions (contracts section 6, inherited from task 2.8). The schema library validates shape only.
/// This checker walks each definition together with its schemas (the envelope and the schema of its kind) and applies:
/// <list type="bullet">
/// <item><c>x-sf-ref</c>: a string (or a typed object <c>{ "kind", "id" }</c>) must name a definition of an allowed kind inside the dependency closure of the package
/// (<c>SFC-REF-001</c>, <c>SFC-REF-002</c>, contracts 3.2 and 3.3). A reference to an identifier that is defined more than once is <c>SFC-REF-003</c> (once per
/// reference, naming every definition), never <c>SFC-REF-001</c>. The kind <c>package</c> names a package of the closure. An optional reference that is absent is
/// information (<c>SFC-REF-007</c>). A <c>gen:</c> identity is <c>SFC-REF-006</c>.</item>
/// <item><c>x-sf-type: instant</c>: parsed by <see cref="InstantParser"/> (<c>SFC-SCHEMA-005</c> to <c>SFC-SCHEMA-008</c>).</item>
/// <item><c>x-sf-type: resource_path</c>: the path must be a resource of the package (<c>SFC-FILE-009</c>).</item>
/// </list>
/// <c>x-sf-array</c> order and decimal or integer tokens are handled by <see cref="SchemaOrder"/> and <see cref="SchemaNumbers"/> (task 2.8) and are not repeated.
/// <c>x-sf-type</c> <c>date</c>, <c>month</c> and <c>year</c> (contracts 7.3.3, 7.4: <c>SFC-SCHEMA-005</c>, <c>SFC-SCHEMA-006</c>), <c>time_bound</c> (an instant, or a date meaning the
/// start of that local day), <c>time_between</c> (the two instants of <c>between</c>, strictly increasing) and <c>interval</c> (<c>SFC-SCHEMA-009</c>: no bound, or
/// <c>from</c> not before <c>to</c>) complete the time forms. The shape of <c>time_value</c> (exactly one tagged member) and of <c>text_ref</c> is the schema (<c>defs</c>);
/// the instants, dates and resource paths inside them are checked by the rules above. <c>x-sf-behaviour</c> parses a typed behaviour with the engine registry and checks
/// that the package declares the capability it needs (<c>SFC-DEP-010</c>). A reference to a template identifier where an entity is required is <c>SFC-REF-011</c>.
/// </summary>
internal sealed class AnnotationChecker(SchemaOrder schemas, ICivilTimeRules time, BehaviourRegistry? behaviours = null)
{
    private readonly SchemaGraph _graph = schemas.Graph;

    public void Check(LoadedPackage package, ReferenceContext? references, DiagnosticCollector sink)
    {
        if (!_graph.TryGetRoot(SchemaIds.Definitions, out var envelope))
        {
            return;
        }

        var resources = package.Resources.Select(r => r.Path).ToHashSet(StringComparer.Ordinal);
        foreach (var definition in package.Definitions)
        {
            var nodes = schemas.DefinitionSchemas(envelope, definition.Body, 1).ToList();
            var run = new Run(this, package, definition, references, resources, sink);
            run.Walk(definition.Body, nodes, string.Empty);
        }
    }

    private sealed class Run(AnnotationChecker checker, LoadedPackage package, LoadedDefinition definition, ReferenceContext? references, HashSet<string> resources, DiagnosticCollector sink)
    {
        private SchemaGraph Graph => checker._graph;

        private DiagnosticLocation Where(string pointer, string? file = null) =>
            new(package.Manifest.PackageId.Value, package.Manifest.Revision, file ?? definition.File, definition.Pointer + pointer, definition.Id.Value);

        private void Report(string code, string message, string pointer, DiagnosticSeverity? severity = null, string? file = null) =>
            sink.Add(severity is null
                ? Diagnostic.Create(code, message, Where(pointer, file))
                : new Diagnostic(code, severity.Value, message, Where(pointer, file)));

        public void Walk(ContentJsonValue value, IReadOnlyList<SchemaNode> nodes, string pointer)
        {
            switch (value)
            {
                case ContentJsonObject obj:
                    CheckObjectTypes(obj, nodes, pointer);
                    CheckTypedReference(obj, nodes, pointer);
                    CheckAbsentOptionalReferences(obj, nodes, pointer);
                    foreach (var (name, child) in obj.Members)
                    {
                        Walk(child, nodes.SelectMany(n => Graph.Property(n, name)).ToList(), pointer + "/" + ContentJsonReader.EscapePointerToken(name));
                    }

                    break;
                case ContentJsonArray array:
                    CheckArrayTypes(array, nodes, pointer);
                    for (var i = 0; i < array.Items.Count; i++)
                    {
                        var index = i;
                        Walk(array.Items[i], nodes.SelectMany(n => Graph.Item(n, index)).ToList(), pointer + "/" + i);
                    }

                    break;
                case ContentJsonString text:
                    CheckString(text.Value, nodes, pointer);
                    break;
            }
        }

        private static bool Has(IReadOnlyList<string> types, string type) => types.Contains(type, StringComparer.Ordinal);

        private List<string> TypesOf(IReadOnlyList<SchemaNode> nodes) =>
            nodes.Select(n => Graph.Annotation(n, "x-sf-type")).OfType<ContentJsonString>().Select(s => s.Value).Distinct(StringComparer.Ordinal).ToList();

        // Object-level rules: the interval of contracts 7.4 and 7.6, and typed behaviours.
        private void CheckObjectTypes(ContentJsonObject obj, IReadOnlyList<SchemaNode> nodes, string pointer)
        {
            if (Has(TypesOf(nodes), "interval"))
            {
                var from = obj.GetString("from");
                var to = obj.GetString("to");
                if (from is null && to is null)
                {
                    Report(DiagnosticCodes.SchemaInvalidInterval, "An interval needs at least one bound. An interval with neither bound is not written (contracts 7.4).", pointer);
                }
                else if (from is not null && to is not null && Bound(from) is { } start && Bound(to) is { } end && start.Milliseconds >= end.Milliseconds)
                {
                    Report(DiagnosticCodes.SchemaInvalidInterval, $"The interval [{from}, {to}) is empty or reversed: from must be strictly before to (contracts 7.6).", pointer);
                }
            }

            var kind = nodes.Select(n => Graph.Annotation(n, "x-sf-behaviour")).OfType<ContentJsonString>().Select(s => s.Value).FirstOrDefault();
            if (kind is not null && checker._behaviours is { } registry && Enum.TryParse<BehaviourCategory>(kind, ignoreCase: true, out var category))
            {
                var location = Where(pointer);
                var parsed = registry.Parse(category, obj, location);
                foreach (var diagnostic in parsed.Diagnostics)
                {
                    sink.Add(diagnostic);
                }

                if (parsed.Behaviour is { } behaviour && registry.TryGetDescriptor(category, behaviour.Type, out var descriptor)
                    && Validation.Semantics.BehaviourCapabilityRule.Check(package.Manifest, descriptor, location) is { } missing)
                {
                    sink.Add(missing);
                }
            }
        }

        // The two instants of "between" are strictly increasing (contracts 7.4).
        private void CheckArrayTypes(ContentJsonArray array, IReadOnlyList<SchemaNode> nodes, string pointer)
        {
            if (Has(TypesOf(nodes), "time_between") && array.Items.Count == 2
                && array.Items[0] is ContentJsonString first && array.Items[1] is ContentJsonString second
                && Bound(first.Value) is { } earliest && Bound(second.Value) is { } latest && earliest.Milliseconds >= latest.Milliseconds)
            {
                Report(DiagnosticCodes.SchemaInvalidInterval, $"between [{first.Value}, {second.Value}]: the earliest must be strictly before the latest. Use exact when they are equal (contracts 7.4).", pointer);
            }
        }

        /// <summary>The instant of a <c>time_bound</c> or <c>instant</c> string, or null when it does not parse (the error is reported where the string is checked).</summary>
        private WorldInstant? Bound(string text)
        {
            if (text.Length == 10 && CivilDateText.TryParse(text, out var date, out _, out _))
            {
                return checker.Time.StartOfDay(date);
            }

            var parsed = InstantParser.Parse(text, checker.Time);
            return parsed.Succeeded ? parsed.Instant : null;
        }

        private void CheckString(string text, IReadOnlyList<SchemaNode> nodes, string pointer)
        {
            var types = TypesOf(nodes);
            if (types.Contains("instant"))
            {
                var parsed = InstantParser.Parse(text, checker.Time);
                if (!parsed.Succeeded)
                {
                    Report(parsed.Code!, parsed.Message!, pointer);
                }
            }

            foreach (var form in new[] { "date", "month", "year" }.Where(f => Has(types, f)))
            {
                if (!CivilDateText.TryParse(text, form, out _, out var code, out var message))
                {
                    Report(code!, message!, pointer);
                }
            }

            if (Has(types, "time_bound"))
            {
                if (text.Length == 10)
                {
                    if (!CivilDateText.TryParse(text, "date", out _, out var code, out var message))
                    {
                        Report(code!, message!, pointer);
                    }
                }
                else
                {
                    var parsed = InstantParser.Parse(text, checker.Time);
                    if (!parsed.Succeeded)
                    {
                        Report(parsed.Code!, parsed.Message!, pointer);
                    }
                }
            }

            if (types.Contains("resource_path") && !resources.Contains(text))
            {
                Report(DiagnosticCodes.FileMissingOrUnlisted, $"'{text}' is not a resource of package '{package.Manifest.PackageId}'.", pointer);
            }

            var kinds = AllowedKinds(nodes);
            if (kinds.Count > 0)
            {
                ResolveReference(text, kinds, pointer);
            }
        }

        private void CheckTypedReference(ContentJsonObject obj, IReadOnlyList<SchemaNode> nodes, string pointer)
        {
            var kinds = AllowedKinds(nodes);
            if (kinds.Count == 0)
            {
                return;
            }

            if (obj.GetString("id") is not { } id || obj.GetString("kind") is not { } kind)
            {
                Report(DiagnosticCodes.SchemaViolation, "A typed reference is an object with the string members 'kind' and 'id' (contracts 3.2).", pointer);
                return;
            }

            if (!kinds.Contains(kind))
            {
                Report(DiagnosticCodes.RefWrongKind, $"The reference to '{id}' declares kind '{kind}', which is not allowed here (allowed: {string.Join(", ", kinds)}).", pointer + "/kind");
                return;
            }

            ResolveReference(id, [kind], pointer + "/id", declaredKind: kind);
        }

        private void CheckAbsentOptionalReferences(ContentJsonObject obj, IReadOnlyList<SchemaNode> nodes, string pointer)
        {
            var reported = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in nodes.Select(Graph.Deref))
            {
                if (node.Node.GetObject("properties") is not { } properties)
                {
                    continue;
                }

                var required = node.Node.GetArray("required")?.Items.OfType<ContentJsonString>().Select(s => s.Value).ToHashSet(StringComparer.Ordinal) ?? [];
                foreach (var (name, schema) in properties.Members)
                {
                    if (schema is ContentJsonObject child
                        && obj.Get(name) is null
                        && !required.Contains(name)
                        && AllowedKinds([new SchemaNode(node.DocumentId, child)]).Count > 0
                        && reported.Add(name))
                    {
                        Report(DiagnosticCodes.RefOptionalAbsent, $"The optional reference '{name}' is absent.", pointer + "/" + ContentJsonReader.EscapePointerToken(name), DiagnosticSeverity.Info);
                    }
                }
            }
        }

        private List<string> AllowedKinds(IReadOnlyList<SchemaNode> nodes) =>
            nodes.Select(n => Graph.Annotation(n, "x-sf-ref")).OfType<ContentJsonArray>()
                .SelectMany(a => a.Items.OfType<ContentJsonString>().Select(s => s.Value))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

        private void ResolveReference(string text, IReadOnlyList<string> kinds, string pointer, string? declaredKind = null)
        {
            var parse = AuthoredId.Parse(text);
            if (!parse.IsSuccess)
            {
                var generated = parse.Failure.Reason == IdentifierFailureReason.GeneratedIdentity;
                Report(
                    generated ? DiagnosticCodes.RefGeneratedIdentity : DiagnosticCodes.SchemaInvalidIdentifier,
                    generated ? $"Generated identity '{text}' is not valid in authored content." : $"Invalid identifier '{text}': {parse.Failure.Message}",
                    pointer);
                return;
            }

            if (references is null)
            {
                return; // not part of the chosen content set: no closure to resolve in
            }

            var from = package.Manifest.PackageId;
            var found = references.Find(text);
            if (found is null)
            {
                if (kinds.Contains("package") && references.InClosure(from, text))
                {
                    return;
                }

                // An identifier that is defined more than once matches several definitions: ambiguous, never missing (contracts 3.2). The definitions
                // themselves are SFC-REF-004. A contested identifier with no definition in the closure is reported as missing, as before.
                if (references.FindContested(text) is { } contested && contested.Sources.Any(s => references.InClosure(from, s.PackageId)))
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.RefAmbiguous,
                        $"The reference '{text}' is ambiguous: the identifier is defined {contested.Sources.Count} times ({string.Join(", ", contested.Sources.Select(s => $"{s.PackageId} revision {s.Revision}").Distinct(StringComparer.Ordinal))}) and matches more than one definition. Each definition is reported as {DiagnosticCodes.RefDuplicateDefinition}.",
                        Where(pointer),
                        [.. contested.Sources.Select(s => new RelatedLocation("conflicting_definition", new DiagnosticLocation(s.PackageId, s.Revision, s.File, s.Pointer, text)))]));
                    return;
                }

                var ordinary = $"The reference '{text}' resolves to no definition of kind {string.Join(" or ", kinds)} in the dependency closure of '{from}'.";
                var unresolved = references.UnresolvedDependencies(from);
                if (unresolved.Count == 0)
                {
                    Report(DiagnosticCodes.RefMissing, ordinary, pointer);
                    return;
                }

                // A dependency that is not part of the resolution (SFC-DEP-001) may be why the reference cannot be resolved; this is not proven.
                // Attribution is by package: the definitions of a package that did not load are not available to the validator (accepted limitation).
                var names = string.Join(", ", unresolved.Select(d => $"'{d.PackageId}'"));
                var cause = unresolved.All(d => d.Rejected) ? (unresolved.Count == 1 ? "was rejected" : "were rejected")
                    : unresolved.All(d => !d.Rejected) ? (unresolved.Count == 1 ? "is not installed" : "are not installed")
                    : "were rejected or are not installed";
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.RefMissing,
                    $"{ordinary} {(unresolved.Count == 1 ? "Dependency" : "Dependencies")} {names} {cause} (see {DiagnosticCodes.DepMissing}{(unresolved.Any(d => d.Rejected) ? (unresolved.Count(d => d.Rejected) == 1 ? " and the load errors of that package" : " and the load errors of those packages") : string.Empty)}), which may be why the reference cannot be resolved. {(unresolved.Any(d => !d.Rejected) ? (unresolved.Count == 1 ? "Install or fix the dependency" : "Install or fix the dependencies") : (unresolved.Count == 1 ? "Fix the dependency" : "Fix the dependencies"))} and run validation again.",
                    Where(pointer),
                    [.. unresolved.Select(d => new RelatedLocation(d.Rejected ? "rejected_dependency" : "missing_dependency", d.Declared))]));
                return;
            }

            if (!found.Sources.Any(s => references.InClosure(from, s.PackageId)))
            {
                Report(
                    DiagnosticCodes.RefMissing,
                    $"'{text}' is defined only outside the dependency closure of '{from}' (in {string.Join(", ", found.Sources.Select(s => s.PackageId).Distinct(StringComparer.Ordinal))}). Declare the dependency (contracts 3.3).",
                    pointer);
                return;
            }

            if (found.Kind == "template" && !kinds.Contains("template") && kinds.All(k => EntityKindNames.TryParse(k, out _)))
            {
                Report(DiagnosticCodes.RefTemplateUsedAsEntity, $"'{text}' is an authored template and is used where an entity ({string.Join(" or ", kinds)}) is required. A template is never an entity (contracts 3.7).", pointer);
                return;
            }

            if (!kinds.Contains(found.Kind, StringComparer.Ordinal) || (declaredKind is not null && declaredKind != found.Kind))
            {
                Report(DiagnosticCodes.RefWrongKind, $"'{text}' is a {found.Kind}, but the reference allows {string.Join(" or ", kinds)}.", pointer);
            }
        }
    }

    private ICivilTimeRules Time => time;

    private BehaviourRegistry? _behaviours => behaviours;
}
