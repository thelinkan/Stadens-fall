using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CsCheck;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Resolution;
using StadensFall.Content.Schema;
using StadensFall.Content.Validation;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// Feature: stadens-fall, Property 36: Package, capability and version validity (task 2.17, content contracts 2, 4.2 to 4.4, 9.2, 14.6; R17.3, R17.4, R22.4, R23.6, R52.4).
/// <para>
/// A scenario is a set of installed packages (several revisions of up to five package ids, identical and differing copies of one revision, optional and missing
/// dependencies, cycles, conflicting ranges, compatibility declarations, unsupported schema versions, the reserved <c>required_generator_version</c> member,
/// engine ranges, required capabilities) together with an installed engine version, an installed capability registry and a validation profile. Every sample runs through
/// the real <see cref="ContentValidator"/> (loader, <see cref="DependencyResolver"/>, merger, revision compatibility) and is compared with
/// <see cref="Oracle"/>, which states the rules of the contracts again and is not derived from the production resolver: the oracle is one function over plain records and
/// predicts the exact multiset of diagnostics (code and the package or revision that the code is about), the loaded packages and the chosen revisions.
/// </para>
/// <list type="number">
/// <item><b>Reject iff a cause holds.</b> Progression is rejected exactly when the oracle finds a cause (an unsupported capability version, an engine outside
/// <c>[min, max_exclusive)</c>, a schema version outside the supported set, the reserved generator member, a missing, unsatisfiable, conflicting or cyclic dependency, an
/// immutable revision installed with two digests, an identical revision installed twice, a declaration that cannot be verified in the release profile), and then with exactly
/// the predicted codes and no other. A set without a cause is accepted with no diagnostic at all.</item>
/// <item><b>No substitution.</b> An unresolved package has no revision in the resolution, and every chosen revision satisfies every constraint placed on it (checked from
/// the result, not from the oracle). Dependencies come first in the order, and the order is acyclic.</item>
/// <item><b>Order independence.</b> The sources in another order, and the manifests and roots of the resolver in another order, give the identical diagnostics and chosen packages
/// (the file-order property of task 2.12 covers the content layout; this adds the version and capability layer).</item>
/// <item><b>Rejection leaves the state unchanged.</b> No byte of any installed package source changes, and validating twice gives the same result.</item>
/// <item><b>Lock bridge (R22.4).</b> For an accepted set, the minimal lock of the chosen revisions (the <see cref="LockedPackage"/> input of the world view) builds; a lock
/// entry for a revision that is not installed is <c>SFC-DEP-008</c> even when another revision of the package is installed (never substituted); a wrong digest is
/// <c>SFC-DEP-007</c>; a locked package whose dependency is not locked is <c>SFC-WORLD-012</c>; a package listed twice is <c>SFC-WORLD-013</c>. The durable
/// <c>ContentLock</c> is task 2.18 and the full lock-aware resolution is retested at 2.18 and 2.19.</item>
/// </list>
/// <para>
/// Not covered here: R23.6 enforcement (a generator version that satisfies the generation permissions of a package) belongs to task 4.9. Only the reservation is tested: the
/// member is rejected, never ignored. The single-instant bound and the dependency-based typed merge are Properties 47 and 5.
/// </para>
/// </summary>
public sealed class PackageCapabilityVersionPropertyTests
{
    // ==== the scenario ===========================================================================================================================================

    private static readonly string[] Ids = ["acme:pkg/a", "acme:pkg/b", "acme:pkg/c", "acme:pkg/d", "acme:pkg/e", "acme:pkg/never-installed"];

    private const int Missing = 5;

    private static readonly string[] CapIds = ["mech.alpha", "mech.beta", "mech.gamma"];

    private static readonly EngineVersion[] EnginePool =
        [new(0, 1, 0), EngineProfile.DevelopmentVersion, new(0, 2, 1), new(0, 3, 0), new(1, 0, 0)];

    private static readonly PackageType[] Types = [PackageType.TownBase, PackageType.TownExtension, PackageType.Catalogue];

    internal sealed record Cap(string Id, int Version);

    internal sealed record Dep(int Target, int Min, int? Max, bool Optional);

    internal sealed class Spec
    {
        public int Pkg { get; set; }

        public int Rev { get; set; } = 1;

        public int Since { get; set; } = 1;

        public EngineVersion EngMin { get; set; } = new(0, 1, 0);

        public EngineVersion? EngMax { get; set; }

        public List<Cap> Caps { get; } = [];

        public List<Dep> Deps { get; } = [];

        public int Schema { get; set; } = 1;

        public bool Generator { get; set; }

        /// <summary>0: installed once. 1: installed twice, identical. 2: installed twice with different content (so another digest).</summary>
        public int Copy { get; set; }

        public PackageType Type { get; set; } = PackageType.TownBase;

        public string Id => Ids[Pkg];

        public override string ToString() =>
            $"{Id} r{Rev} since {Since} engine [{EngMin}, {EngMax?.ToString() ?? "..."}) caps[{string.Join(", ", Caps.Select(c => $"{c.Id}:{c.Version}"))}] "
            + $"deps[{string.Join(", ", Deps.Select(d => $"{Ids[d.Target]} {d.Min}..{d.Max?.ToString() ?? "*"}{(d.Optional ? "?" : string.Empty)}"))}]"
            + (Schema != 1 ? $" schema_version={Schema}" : string.Empty) + (Generator ? " required_generator_version" : string.Empty) + (Copy != 0 ? $" copy={Copy}" : string.Empty);
    }

    internal sealed record Scenario(EngineVersion Engine, (string Id, int[] Versions)[] Supported, Spec[] Specs, bool Release, int Fault, int Seed)
    {
        public override string ToString() =>
            $"engine {Engine}; supported {string.Join(", ", Supported.Select(s => $"{s.Id}:[{string.Join(",", s.Versions)}]"))}; profile {(Release ? "Release" : "Development")}; fault {(Fault < 0 ? "none" : FaultNames[Fault])}; seed {Seed}\n"
            + string.Join("\n", Specs.Select(s => "  " + s));
    }

    private static readonly string[] FaultNames =
    [
        "unsupported capability version", "unknown capability", "engine below min", "engine at max (exclusive)", "unsupported schema_version", "required_generator_version",
        "missing dependency", "no satisfying revision", "dependency cycle", "conflicting constraints", "digest conflict", "identical duplicate",
        "unverifiable compatibility declaration (release)", "optional dependencies ignored", "compatibility declaration decides the revision",
    ];

    // ==== generation ==============================================================================================================================================

    private static Spec NewSpec(Random r, int pkg, EngineVersion engine, (string Id, int[] Versions)[] supported)
    {
        var spec = new Spec { Pkg = pkg, Type = Types[r.Next(Types.Length)] };
        if (r.Next(3) == 0)
        {
            spec.EngMax = new EngineVersion(2, 0, 0);
        }

        foreach (var (id, versions) in supported)
        {
            if (versions.Length > 0 && r.Next(3) == 0)
            {
                spec.Caps.Add(new Cap(id, versions[r.Next(versions.Length)]));
            }
        }

        return spec;
    }

    private static List<Spec> Tame(Random r, EngineVersion engine, (string Id, int[] Versions)[] supported, int fault)
    {
        var count = fault >= 6 ? r.Next(2, 6) : r.Next(1, 6);
        var pkgs = Enumerable.Range(0, 5).OrderBy(_ => r.Next()).Take(count).Order().ToList();
        var specs = pkgs.Select(p => NewSpec(r, p, engine, supported)).ToList();
        foreach (var spec in specs)
        {
            foreach (var lower in specs.Where(o => o.Pkg < spec.Pkg).Where(_ => r.Next(2) == 0))
            {
                spec.Deps.Add(new Dep(lower.Pkg, 1, r.Next(4) == 0 ? 1 : null, r.Next(5) == 0));
            }
        }

        return specs;
    }

    private static List<Spec> Wild(Random r, EngineVersion engine, (string Id, int[] Versions)[] supported)
    {
        var count = r.Next(1, 6);
        var pkgs = Enumerable.Range(0, 5).OrderBy(_ => r.Next()).Take(count).Order().ToList();
        var specs = new List<Spec>();
        foreach (var p in pkgs)
        {
            var revisions = new[] { 1, 2, 3, 5 }.Where(_ => r.Next(2) == 0).DefaultIfEmpty(r.Next(1, 4)).ToList();
            foreach (var rev in revisions)
            {
                var spec = NewSpec(r, p, engine, supported);
                spec.Rev = rev;
                spec.Since = r.Next(1, rev + 1);
                if (r.Next(6) == 0)
                {
                    spec.EngMin = EnginePool[r.Next(EnginePool.Length)];
                    var above = EnginePool.Concat([new EngineVersion(2, 0, 0)]).Where(v => v > spec.EngMin).ToList();
                    spec.EngMax = r.Next(2) == 0 || above.Count == 0 ? null : above[r.Next(above.Count)];
                }

                if (r.Next(8) == 0)
                {
                    spec.Caps.Add(new Cap(CapIds[r.Next(CapIds.Length)], r.Next(1, 5)));
                    spec.Caps.GroupBy(c => c.Id).Where(g => g.Count() > 1).SelectMany(g => g.Skip(1)).ToList().ForEach(c => spec.Caps.Remove(c));
                }

                if (r.Next(14) == 0)
                {
                    spec.Schema = new[] { 0, 2, 3, 99 }[r.Next(4)];
                }

                spec.Generator = r.Next(18) == 0;
                spec.Copy = r.Next(12) == 0 ? r.Next(1, 3) : 0;
                foreach (var target in Enumerable.Range(0, Ids.Length).Where(t => t != p).Where(_ => r.Next(4) == 0))
                {
                    var min = r.Next(1, 4);
                    spec.Deps.Add(new Dep(target, min, r.Next(3) == 0 ? min + r.Next(0, 3) : null, r.Next(4) == 0));
                }

                specs.Add(spec);
            }
        }

        return specs;
    }

    private static void ApplyFault(Random r, int fault, EngineVersion engine, List<Spec> specs)
    {
        var any = specs[r.Next(specs.Count)];
        switch (fault)
        {
            case 0:
                var id = CapIds[r.Next(CapIds.Length)];
                any.Caps.RemoveAll(c => c.Id == id);
                any.Caps.Add(new Cap(id, 9));
                break;
            case 1:
                any.Caps.Add(new Cap("mech.unknown", 1));
                break;
            case 2:
                any.EngMin = new EngineVersion(engine.Major, engine.Minor, engine.Patch + 1);
                break;
            case 3:
                any.EngMax = engine;
                break;
            case 4:
                any.Schema = new[] { 0, 2, 3, 99 }[r.Next(4)];
                break;
            case 5:
                any.Generator = true;
                break;
            case 6:
                any.Deps.Add(new Dep(Missing, 1, null, false));
                break;
            case 7:
                var requirer = specs[^1];
                var target = specs.First(s => s.Pkg != requirer.Pkg);
                requirer.Deps.RemoveAll(d => d.Target == target.Pkg);
                requirer.Deps.Add(new Dep(target.Pkg, 2, null, false));
                break;
            case 8:
                for (var i = 1; i < specs.Count; i++)
                {
                    specs[i].Deps.RemoveAll(d => d.Target == specs[i - 1].Pkg);
                    specs[i].Deps.Add(new Dep(specs[i - 1].Pkg, 1, null, false));
                }

                specs[0].Deps.RemoveAll(d => d.Target == specs[^1].Pkg);
                specs[0].Deps.Add(new Dep(specs[^1].Pkg, 1, null, false));
                break;
            case 9:
                specs.Clear();
                specs.Add(new Spec { Pkg = 0, Deps = { new Dep(2, 1, 1, false) } });
                specs.Add(new Spec { Pkg = 1, Deps = { new Dep(2, 3, null, false) } });
                specs.Add(new Spec { Pkg = 2 });
                specs.Add(new Spec { Pkg = 2, Rev = 3, Since = 1 });
                break;
            case 10:
                any.Copy = 2;
                break;
            case 11:
                any.Copy = 1;
                break;
            case 12:
                any.Rev = 2;
                any.Since = 1;
                break;
            case 13:
                any.Deps.RemoveAll(d => d.Target == Missing);
                any.Deps.Add(new Dep(Missing, 1, null, true));
                var other = specs.FirstOrDefault(s => s.Pkg != any.Pkg && s.Pkg < any.Pkg);
                if (other is not null)
                {
                    any.Deps.RemoveAll(d => d.Target == other.Pkg);
                    any.Deps.Add(new Dep(other.Pkg, 5, null, true));
                }

                break;
            case 14:
                var promise = r.Next(2) == 0 ? 1 : 2;
                specs.Clear();
                specs.Add(new Spec { Pkg = 0 });
                specs.Add(new Spec { Pkg = 0, Rev = 2, Since = promise });
                specs.Add(new Spec { Pkg = 1, Deps = { new Dep(0, 1, null, false) } });
                break;
        }
    }

    private static Scenario Decode(int seed, int? forcedFault)
    {
        var r = new Random(seed);
        var mode = forcedFault is not null ? 1 : r.Next(3);
        var fault = mode == 1 ? forcedFault ?? r.Next(FaultNames.Length) : -1;
        var engine = EnginePool[r.Next(EnginePool.Length)];
        if (fault == 3)
        {
            engine = EngineProfile.DevelopmentVersion;
        }

        var supported = CapIds.Select(id => (Id: id, Versions: Enumerable.Range(1, 3).Where(_ => r.Next(3) > 0).ToArray())).ToArray();
        var specs = mode == 2 ? Wild(r, engine, supported) : Tame(r, engine, supported, fault);
        if (fault >= 0)
        {
            ApplyFault(r, fault, engine, specs);
        }

        var release = fault == 12 || (mode == 2 && r.Next(3) == 0) || (mode != 2 && fault != 12 && r.Next(5) == 0);
        return new Scenario(engine, supported, [.. specs], release, fault, seed);
    }

    private static readonly Gen<Scenario> ScenarioGen = Gen.Int.Select(seed => Decode(seed, null));

    private static Gen<Scenario> FaultGen(int fault) => Gen.Int.Select(seed => Decode(seed, fault));

    // ==== building the installed packages =========================================================================================================================

    private sealed record Installed(Spec Spec, string Variant, InMemoryPackageSource Source);

    private static List<Installed> Build(Scenario s)
    {
        var result = new List<Installed>();
        foreach (var spec in s.Specs)
        {
            var variants = spec.Copy switch { 0 => new[] { "a" }, 1 => ["a", "a"], _ => ["a", "b"] };
            foreach (var variant in variants)
            {
                var package = new TestPackage(spec.Id, spec.Type, spec.Rev, spec.Since) { Engine = new EngineCompatibility(spec.EngMin, spec.EngMax) };
                foreach (var cap in spec.Caps)
                {
                    package.Requires(cap.Id, cap.Version);
                }

                foreach (var dep in spec.Deps)
                {
                    package.DependsOn(Ids[dep.Target], dep.Min, dep.Max, dep.Optional);
                }

                if (variant == "b")
                {
                    package.Resource("resources/note.txt", "variant b");
                }

                var source = package.Build().Source;
                if (spec.Schema != 1 || spec.Generator)
                {
                    var text = Encoding.UTF8.GetString(source.ReadFile("manifest.json", long.MaxValue));
                    if (spec.Schema != 1)
                    {
                        text = Regex.Replace(text, "\"schema_version\":\\s*1", $"\"schema_version\": {spec.Schema}");
                    }
                    else
                    {
                        var at = text.IndexOf("\"revision\":", StringComparison.Ordinal);
                        text = text.Insert(at, "\"required_generator_version\": 1,\n  ");
                    }

                    source.Add("manifest.json", text);
                }

                result.Add(new Installed(spec, variant, source));
            }
        }

        return result;
    }

    private static string Fingerprint(IEnumerable<IPackageSource> sources)
    {
        using var hash = SHA256.Create();
        var text = new StringBuilder();
        foreach (var source in sources)
        {
            foreach (var entry in source.ListFiles())
            {
                text.Append(entry.Path).Append(':').Append(Convert.ToHexString(hash.ComputeHash(source.ReadFile(entry.Path, long.MaxValue)))).Append(';');
            }

            text.Append('|');
        }

        return text.ToString();
    }

    // ==== the oracle ==============================================================================================================================================

    private sealed record Expected(List<string> Keys, List<string> Loaded, List<string> Chosen, bool Cycle, HashSet<string> Unresolved, List<string> Precedes);

    private static bool Sat(Spec candidate, Dep dep) => candidate.Rev >= dep.Min && (dep.Max is null || candidate.Rev <= dep.Max) && candidate.Since <= dep.Min;

    private static string Item(Spec s) => $"{s.Id}@{s.Rev}";

    /// <summary>The rules of the contracts, stated once more over the plain scenario (contracts 2.4, 4.2, 4.3, 4.4, 4.3 on declarations). Not derived from the production resolver.</summary>
    private static Expected Oracle(Scenario s)
    {
        var keys = new List<string>();
        var loaded = new List<(Spec Spec, string Variant)>();
        foreach (var spec in s.Specs)
        {
            var variants = spec.Copy switch { 0 => new[] { "a" }, 1 => ["a", "a"], _ => ["a", "b"] };
            foreach (var variant in variants)
            {
                if (spec.Schema != 1)
                {
                    keys.Add($"{DiagnosticCodes.SchemaUnsupportedVersion}|");
                    continue;
                }

                if (spec.Generator)
                {
                    keys.Add($"{DiagnosticCodes.SchemaNullOrUnknownMember}|");
                    continue;
                }

                var bad = false;
                if (!(s.Engine >= spec.EngMin && (spec.EngMax is null || s.Engine < spec.EngMax.Value)))
                {
                    keys.Add($"{DiagnosticCodes.DepEngineVersion}|{Item(spec)}");
                    bad = true;
                }

                foreach (var cap in spec.Caps)
                {
                    if (!s.Supported.Any(x => x.Id == cap.Id && x.Versions.Contains(cap.Version)))
                    {
                        keys.Add($"{DiagnosticCodes.DepUnsupportedCapability}|{Item(spec)}");
                        bad = true;
                    }
                }

                if (!bad)
                {
                    loaded.Add((spec, variant));
                }
            }
        }

        // an installed revision is immutable: two digests make it unavailable, a second identical copy is a duplicate
        var byId = new Dictionary<string, List<Spec>>(StringComparer.Ordinal);
        foreach (var group in loaded.GroupBy(l => Item(l.Spec)))
        {
            var spec = group.First().Spec;
            if (group.Count() > 1)
            {
                var different = group.Select(g => g.Variant).Distinct().Count() > 1;
                keys.Add($"{(different ? DiagnosticCodes.DepDigestMismatch : DiagnosticCodes.RefDuplicateDefinition)}|{spec.Id}");
                if (different)
                {
                    continue;
                }
            }

            if (!byId.TryGetValue(spec.Id, out var list))
            {
                byId[spec.Id] = list = [];
            }

            list.Add(spec);
        }

        var roots = loaded.Select(l => l.Spec.Id).Distinct().ToList();

        IEnumerable<Dep> Applied(Spec spec) =>
            spec.Deps.Where(d => !d.Optional || (byId.TryGetValue(Ids[d.Target], out var list) && list.Any(c => Sat(c, d))));

        HashSet<string> Closure(Dictionary<string, Spec> chosen)
        {
            var seen = new HashSet<string>();
            var work = new Stack<string>(roots);
            while (work.Count > 0)
            {
                var id = work.Pop();
                if (seen.Add(id) && chosen.TryGetValue(id, out var spec))
                {
                    foreach (var dep in Applied(spec))
                    {
                        work.Push(Ids[dep.Target]);
                    }
                }
            }

            return seen;
        }

        Dictionary<string, List<(Spec Requirer, Dep Dep)>> Constraints(HashSet<string> included, Dictionary<string, Spec> chosen)
        {
            var result = new Dictionary<string, List<(Spec, Dep)>>();
            foreach (var id in included.Where(chosen.ContainsKey))
            {
                foreach (var dep in Applied(chosen[id]))
                {
                    if (!result.TryGetValue(Ids[dep.Target], out var list))
                    {
                        result[Ids[dep.Target]] = list = [];
                    }

                    list.Add((chosen[id], dep));
                }
            }

            return result;
        }

        var current = new Dictionary<string, Spec>();
        var stable = false;
        for (var round = 0; round < 32 && !stable; round++)
        {
            var included = Closure(current);
            var constraints = Constraints(included, current);
            var next = new Dictionary<string, Spec>();
            foreach (var id in included)
            {
                if (!byId.TryGetValue(id, out var candidates))
                {
                    continue;
                }

                var fits = candidates.Where(c => !constraints.TryGetValue(id, out var cs) || cs.All(k => Sat(c, k.Dep))).OrderByDescending(c => c.Rev).FirstOrDefault();
                if (fits is not null)
                {
                    next[id] = fits;
                }
            }

            stable = current.Count == next.Count && current.All(c => next.TryGetValue(c.Key, out var n) && n.Rev == c.Value.Rev) && included.SetEquals(Closure(next));
            current = next;
        }

        if (!stable)
        {
            keys.Add($"{DiagnosticCodes.DepConflictingConstraints}|");
        }

        var finalIncluded = Closure(current);
        var finalConstraints = Constraints(finalIncluded, current);
        var unresolved = finalIncluded.Where(id => !current.ContainsKey(id)).ToHashSet();
        foreach (var id in unresolved)
        {
            var requirers = finalConstraints.TryGetValue(id, out var list) ? list.Count : 0;
            var code = !byId.ContainsKey(id) ? DiagnosticCodes.DepMissing : requirers > 1 ? DiagnosticCodes.DepConflictingConstraints : DiagnosticCodes.DepNoSatisfyingRevision;
            keys.Add($"{code}|{id}");
        }

        // cycle among the chosen packages, following only the dependencies that apply (an ignored optional dependency is no edge)
        var nodes = finalIncluded.Where(current.ContainsKey).ToHashSet();
        var remaining = nodes.ToHashSet();
        while (remaining.Count > 0)
        {
            var ready = remaining.Where(n => !Applied(current[n]).Select(d => Ids[d.Target]).Any(remaining.Contains)).ToList();
            if (ready.Count == 0)
            {
                break;
            }

            remaining.ExceptWith(ready);
        }

        // Merge precedence (Owner decision 8): "a depends on b" holds only through resolved dependencies, that is a dependency whose target was chosen and, when it is optional,
        // whose chosen revision satisfies it. An unavailable optional dependency and an unresolved required one establish none.
        var precedes = new List<string>();
        foreach (var from in nodes)
        {
            var seenIds = new HashSet<string>();
            var walk = new Stack<string>();
            void Push(string id)
            {
                foreach (var dep in current[id].Deps.Where(d => current.TryGetValue(Ids[d.Target], out var t) && (!d.Optional || Sat(t, d))))
                {
                    walk.Push(Ids[dep.Target]);
                }
            }

            Push(from);
            while (walk.Count > 0)
            {
                var id = walk.Pop();
                if (seenIds.Add(id))
                {
                    Push(id);
                }
            }

            precedes.AddRange(seenIds.Select(t => $"{from}>{t}"));
        }

        var cycle = remaining.Count > 0;
        if (cycle)
        {
            keys.Add($"{DiagnosticCodes.DepCycle}|");
        }

        if (s.Release)
        {
            foreach (var (spec, _) in loaded.Where(l => l.Spec.Since < l.Spec.Rev))
            {
                if (!loaded.Any(o => o.Spec.Pkg == spec.Pkg && o.Spec.Rev == spec.Since))
                {
                    keys.Add($"{DiagnosticCodes.DepCompatibilityNotVerified}|{spec.Id}");
                }
            }
        }

        return new Expected(
            [.. keys.Order(StringComparer.Ordinal)],
            [.. loaded.Select(l => Item(l.Spec) + "#" + l.Variant).Order(StringComparer.Ordinal)],
            cycle || !stable ? [] : [.. nodes.Select(n => Item(current[n])).Order(StringComparer.Ordinal)],
            cycle,
            unresolved,
            [.. precedes.Order(StringComparer.Ordinal)]);
    }

    // ==== the checks ==============================================================================================================================================

    private sealed class Tools
    {
        public CorvusSchemaValidator Schemas { get; } = TestSupport.EmbeddedValidator();

        public SchemaCatalogue Catalogue { get; } = SchemaCatalogue.FromEmbedded(1);
    }

    private static readonly ThreadLocal<Tools> Shared = new(() => new Tools());

    private static readonly Regex PackageName = new("[Pp]ackage '([^']+)'", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static string Key(Diagnostic d) => d.Code switch
    {
        DiagnosticCodes.DepUnsupportedCapability or DiagnosticCodes.DepEngineVersion => $"{d.Code}|{d.Subject.PackageId}@{d.Subject.Revision}",
        DiagnosticCodes.DepMissing or DiagnosticCodes.DepNoSatisfyingRevision or DiagnosticCodes.DepDigestMismatch or DiagnosticCodes.RefDuplicateDefinition or DiagnosticCodes.DepCompatibilityNotVerified
            => $"{d.Code}|{PackageName.Match(d.Message).Groups[1].Value}",
        DiagnosticCodes.DepConflictingConstraints => $"{d.Code}|{PackageName.Match(d.Message).Groups[1].Value}",
        _ => $"{d.Code}|",
    };

    private static string Full(Diagnostic d) => $"{d.Code}|{d.Severity}|{d.Subject.PackageId}|{d.Subject.Revision}|{d.Subject.File}|{d.Subject.Pointer}|{d.Message}";

    private static ContentValidator Validator(Scenario s)
    {
        var tools = Shared.Value!;
        var engine = TestSupport.Engine(c =>
        {
            foreach (var (id, versions) in s.Supported)
            {
                c.Register(id, versions);
            }
        }, s.Engine);
        return new ContentValidator(engine, tools.Schemas, NodaTimeCivilTimeRules.Instance, s.Release ? ValidationProfile.Release : ValidationProfile.Development, tools.Catalogue);
    }

    private static readonly ConcurrentDictionary<string, int> Seen = new(StringComparer.Ordinal);

    private static void Count(string what) => Seen.AddOrUpdate(what, 1, (_, n) => n + 1);

    private static void Check(Scenario s)
    {
        var installed = Build(s);
        var sources = installed.Select(i => (IPackageSource)i.Source).ToList();
        var before = Fingerprint(sources);
        var expected = Oracle(s);
        var validator = Validator(s);

        var result = validator.Validate(sources);
        var keys = result.Diagnostics.Select(Key).Order(StringComparer.Ordinal).ToList();

        // 1. reject iff a cause holds, with exactly the predicted diagnostics (a set without a cause has none, not even a warning)
        Assert.True(
            expected.Keys.SequenceEqual(keys, StringComparer.Ordinal),
            $"diagnostics differ\n--- expected\n{string.Join("\n", expected.Keys)}\n--- actual\n{string.Join("\n", result.Diagnostics.Select(d => d + " @" + d.Subject.PackageId + "@" + d.Subject.Revision))}");
        var rejected = result.HasErrors;
        Assert.Equal(expected.Keys.Count > 0, rejected);
        foreach (var key in expected.Keys)
        {
            Count(key[..key.IndexOf('|', StringComparison.Ordinal)]);
        }

        Count(rejected ? "rejected" : "accepted");

        var loaded = result.Candidates.Select(p => $"{p.Manifest.PackageId.Value}@{p.Manifest.Revision}#").Order(StringComparer.Ordinal).ToList();
        Assert.Equal(expected.Loaded.Select(l => l[..(l.IndexOf('#', StringComparison.Ordinal) + 1)]).Order(StringComparer.Ordinal), loaded);

        // 2. the resolver: chosen revisions as predicted, and independent invariants of the result itself
        var manifests = result.Candidates.Select(p => p.Manifest).ToList();
        var rootIds = manifests.Select(m => m.PackageId).DistinctBy(i => i.Value).ToList();
        var resolution = DependencyResolver.Resolve(manifests, rootIds);
        Assert.Equal(expected.Chosen, resolution.Packages.Select(m => $"{m.PackageId.Value}@{m.Revision}").Order(StringComparer.Ordinal).ToList());
        Assert.Equal(expected.Cycle, resolution.Diagnostics.Any(d => d.Code == DiagnosticCodes.DepCycle));
        var chosenIds = resolution.Packages.Select(m => m.PackageId).ToList();
        var unstable = expected.Keys.Contains($"{DiagnosticCodes.DepConflictingConstraints}|");
        if (unstable)
        {
            // Non-stabilisation is blocking: an SFC-DEP-003 error, nothing usable, and the independent oracle predicted it too (so a resolver defect cannot hide here).
            Assert.True(result.HasErrors);
            Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.DepConflictingConstraints && d.Severity == DiagnosticSeverity.Error && d.Subject.PackageId is null);
            Assert.Empty(result.UsablePackages);
            Assert.False(resolution.Succeeded);
            Assert.Empty(resolution.Packages);
        }
        else
        {
            Assert.DoesNotContain(resolution.Diagnostics, d => d.Code == DiagnosticCodes.DepConflictingConstraints && d.Subject.PackageId is null); // and the resolver does not oscillate where the oracle stabilises
        }

        if (!expected.Cycle && !unstable) // on a cycle or a non-stabilising choice the resolution keeps no packages, so there is no precedence to compare
        {
            var actualPrecedes = chosenIds.SelectMany(a => chosenIds.Where(b => resolution.DependsOn(a, b)).Select(b => $"{a.Value}>{b.Value}")).Order(StringComparer.Ordinal).ToList();
            Assert.Equal(expected.Precedes, actualPrecedes);
        }
        foreach (var id in expected.Unresolved)
        {
            Assert.DoesNotContain(resolution.Packages, m => m.PackageId.Value == id); // no other revision is substituted
        }

        // A resolution that did not stabilise (reported as SFC-DEP-003 without a package) has no choice to check: it keeps no packages (asserted above).
        var position = resolution.Packages.Select((m, i) => (m.PackageId.Value, i)).ToDictionary(x => x.Value, x => x.i);
        foreach (var manifest in unstable ? [] : resolution.Packages)
        {
            foreach (var dep in manifest.Dependencies)
            {
                if (!position.TryGetValue(dep.Package.Value, out var at))
                {
                    Assert.True(dep.Optional || expected.Unresolved.Contains(dep.Package.Value), $"{manifest.PackageId} depends on {dep.Package}, which is neither chosen nor reported");
                    continue;
                }

                var target = resolution.Packages[at];
                if (dep.Optional && !DependencyResolver.Satisfies(target, dep.MinRevision, dep.MaxRevision))
                {
                    continue; // an optional dependency that the chosen revision does not satisfy is ignored
                }

                Assert.True(DependencyResolver.Satisfies(target, dep.MinRevision, dep.MaxRevision), $"{manifest.PackageId} gets {target.PackageId}@{target.Revision}, which does not satisfy its constraint");
                Assert.True(at < position[manifest.PackageId.Value], $"{dep.Package} must come before {manifest.PackageId}");
            }
        }

        // 3. order independence: other source order, other manifest and root order
        var random = new Random(s.Seed);
        var shuffled = sources.OrderBy(_ => random.Next()).ToList();
        var again = validator.Validate(shuffled);
        Assert.Equal(result.Diagnostics.Select(Full), again.Diagnostics.Select(Full));
        var permuted = DependencyResolver.Resolve(manifests.OrderBy(_ => random.Next()).ToList(), rootIds.OrderBy(_ => random.Next()).ToList());
        Assert.Equal(resolution.Packages.Select(m => $"{m.PackageId.Value}@{m.Revision}"), permuted.Packages.Select(m => $"{m.PackageId.Value}@{m.Revision}"));
        Assert.Equal(resolution.Diagnostics.Select(Full), permuted.Diagnostics.Select(Full));

        // 4. a rejection (and every other validation) leaves the installed state unchanged
        Assert.Equal(before, Fingerprint(sources));

        // 5. the lock bridge (R22.4), for accepted sets
        if (!rejected)
        {
            CheckLockBridge(s, result, resolution, random);
        }
    }

    private static void CheckLockBridge(Scenario s, ContentValidationResult result, DependencyResolution resolution, Random random)
    {
        var chosen = resolution.Packages.ToList();
        var chosenIds = chosen.Select(m => m.PackageId).ToHashSet();
        var packages = result.Candidates
            .Select(p => new InstalledPackage(
                p.Manifest.PackageId,
                p.Manifest.Revision,
                p.Manifest.Integrity.PackageDigest,
                [.. p.Manifest.Dependencies.Where(d => chosenIds.Contains(d.Package)).Select(d => new PackageDependencyRef(d.Package, d.MinRevision, d.MaxRevision, d.Optional))],
                new WorldInstant(0))
            { BackwardCompatibleSince = p.Manifest.BackwardCompatibleSince })
            .ToList();
        var honest = chosen.Select(m => new LockedPackage(m.PackageId, m.Revision, m.Integrity.PackageDigest)).ToList();
        Assert.Empty(WorldView.Build(honest, packages).Diagnostics);
        Count("lock accepted");
        if (honest.Count == 0)
        {
            return;
        }

        var index = random.Next(honest.Count);
        var entry = honest[index];

        // a locked revision that is not installed is unavailable, even if another revision of the package is installed
        var missing = honest.ToList();
        missing[index] = entry with { Revision = 999 };
        if (packages.Any(p => p.Id == entry.Id && p.Revision != entry.Revision))
        {
            Count("lock without substitution");
        }

        var missingResult = WorldView.Build(missing, packages);
        Assert.Null(missingResult.View);
        Assert.Contains(missingResult.Diagnostics, d => d.Code == DiagnosticCodes.DepRevisionUnavailable && d.Subject == entry.Id.Value);

        var wrongDigest = honest.ToList();
        wrongDigest[index] = entry with { Digest = new string('f', 64) };
        Assert.Contains(WorldView.Build(wrongDigest, packages).Diagnostics, d => d.Code == WorldDiagnosticCodes.DigestConflict && d.Subject == entry.Id.Value);

        var twice = honest.Append(entry).ToList();
        Assert.Contains(WorldView.Build(twice, packages).Diagnostics, d => d.Code == WorldDiagnosticCodes.LockListsPackageTwice);

        // A required dependency must be in the lock. An optional one is part of the lock only if the resolution at case start applied it, so a lock without it is not
        // "open": installing the optional package later must never turn a lock into an error (task 2.18, contracts 4.3 and 14.6).
        var dependency = chosen.SelectMany(m => m.Dependencies.Where(d => !d.Optional && chosenIds.Contains(d.Package)).Select(d => (Requirer: m, d.Package))).FirstOrDefault();
        if (dependency.Requirer is not null)
        {
            var open = honest.Where(l => l.Id != dependency.Package).ToList();
            Assert.Contains(WorldView.Build(open, packages).Diagnostics, d => d.Code == WorldDiagnosticCodes.LockNotClosed);
            Count("lock not closed");
        }

        var optional = chosen.SelectMany(m => m.Dependencies.Where(d => d.Optional && chosenIds.Contains(d.Package) && !chosen.Any(o => o.Dependencies.Any(r => !r.Optional && r.Package == d.Package))).Select(d => d.Package)).FirstOrDefault();
        if (optional is not null)
        {
            var withoutOptional = honest.Where(l => l.Id != optional).ToList();
            Assert.DoesNotContain(WorldView.Build(withoutOptional, packages).Diagnostics, d => d.Code == WorldDiagnosticCodes.LockNotClosed);
            Count("optional not in lock");
        }
    }

    private static string Describe(Scenario s) => s.ToString();

    // ==== the properties ==========================================================================================================================================

    /// <summary>**Validates: Requirements R17.3, R17.4, R22.4, R23.6, R52.4**</summary>
    [Fact]
    public void Property_36_a_package_set_is_accepted_if_and_only_if_no_capability_version_schema_or_dependency_cause_holds()
    {
        // Feature: stadens-fall, Property 36: Package, capability and version validity
        Seen.Clear();
        ScenarioGen.Sample(Check, iter: 300, print: Describe);

        // The faults that the assertions below require do not depend on the random seed: every fault class is also sampled on its own.
        for (var fault = 0; fault < FaultNames.Length; fault++)
        {
            FaultGen(fault).Sample(Check, iter: 6, print: Describe);
        }

        foreach (var code in new[]
        {
            DiagnosticCodes.DepMissing, DiagnosticCodes.DepNoSatisfyingRevision, DiagnosticCodes.DepConflictingConstraints, DiagnosticCodes.DepCycle, DiagnosticCodes.DepUnsupportedCapability,
            DiagnosticCodes.DepEngineVersion, DiagnosticCodes.DepDigestMismatch, DiagnosticCodes.DepCompatibilityNotVerified, DiagnosticCodes.SchemaUnsupportedVersion, DiagnosticCodes.SchemaNullOrUnknownMember,
            DiagnosticCodes.RefDuplicateDefinition, "accepted", "rejected", "lock accepted", "lock not closed", "lock without substitution",
        })
        {
            Assert.True(Seen.TryGetValue(code, out var n) && n > 0, $"The property never produced '{code}'. Seen: {string.Join(", ", Seen.OrderBy(x => x.Key).Select(x => $"{x.Key}={x.Value}"))}");
        }

        Assert.True(Seen["accepted"] >= 30, "Too few accepted sets: " + Seen["accepted"]);
        Assert.True(Seen["rejected"] >= 100, "Too few rejected sets: " + Seen["rejected"]);
    }

    // ==== examples: the contract boundaries, written out so that the oracle cannot be wrong in the same way as the code ====================================

    private static ContentValidationResult Validate(EngineVersion engine, Action<CapabilityRegistry>? capabilities, params TestPackage[] packages) =>
        new ContentValidator(
            TestSupport.Engine(capabilities, engine),
            TestSupport.EmbeddedValidator(),
            NodaTimeCivilTimeRules.Instance).Validate(packages.Select(p => (IPackageSource)p.Build().Source));

    [Fact]
    public void The_engine_range_includes_its_minimum_and_excludes_its_maximum()
    {
        EngineCompatibility Range() => new(new EngineVersion(0, 2, 0), new EngineVersion(0, 3, 0));
        var package = () => new TestPackage("acme:pkg/a") { Engine = Range() };
        Assert.False(Validate(new EngineVersion(0, 2, 0), null, package()).HasErrors);
        Assert.False(Validate(new EngineVersion(0, 2, 9), null, package()).HasErrors);
        Assert.Equal([DiagnosticCodes.DepEngineVersion], Validate(new EngineVersion(0, 3, 0), null, package()).Diagnostics.Select(d => d.Code));
        Assert.Equal([DiagnosticCodes.DepEngineVersion], Validate(new EngineVersion(0, 1, 9), null, package()).Diagnostics.Select(d => d.Code));
    }

    [Fact]
    public void A_capability_needs_its_exact_version_and_an_unsupported_one_is_never_omitted()
    {
        var needs = () => new TestPackage("acme:pkg/a").Requires("mech.alpha", 2);
        Assert.False(Validate(EngineProfile.DevelopmentVersion, c => c.Register("mech.alpha", 1, 2), needs()).HasErrors);
        foreach (var registry in new Action<CapabilityRegistry>?[] { null, c => c.Register("mech.alpha", 1), c => c.Register("mech.alpha", 3), c => c.Register("mech.beta", 2) })
        {
            var result = Validate(EngineProfile.DevelopmentVersion, registry, needs());
            Assert.Equal([DiagnosticCodes.DepUnsupportedCapability], result.Diagnostics.Select(d => d.Code));
            Assert.Empty(result.Candidates);
        }
    }

    [Fact]
    public void Only_the_listed_schema_versions_are_supported_and_there_is_no_greater_or_equal_rule()
    {
        foreach (var version in new[] { 0, 2, 3, 99 })
        {
            var source = new TestPackage("acme:pkg/a").Build().Source;
            source.Add("manifest.json", Regex.Replace(Encoding.UTF8.GetString(source.ReadFile("manifest.json", long.MaxValue)), "\"schema_version\":\\s*1", $"\"schema_version\": {version}"));
            var result = new ContentValidator(TestSupport.Engine(), TestSupport.EmbeddedValidator(), NodaTimeCivilTimeRules.Instance).Validate([source]);
            Assert.Equal([DiagnosticCodes.SchemaUnsupportedVersion], result.Diagnostics.Select(d => d.Code));
            Assert.Empty(result.Candidates);
        }
    }

    [Fact]
    public void The_reserved_generator_version_is_rejected_and_never_ignored()
    {
        var source = new TestPackage("acme:pkg/a").Build().Source;
        var text = Encoding.UTF8.GetString(source.ReadFile("manifest.json", long.MaxValue));
        source.Add("manifest.json", text.Insert(text.IndexOf("\"revision\":", StringComparison.Ordinal), "\"required_generator_version\": 1,\n  "));
        var result = new ContentValidator(TestSupport.Engine(), TestSupport.EmbeddedValidator(), NodaTimeCivilTimeRules.Instance).Validate([source]);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.SchemaNullOrUnknownMember, diagnostic.Code);
        Assert.Contains("required_generator_version is reserved", diagnostic.Message, StringComparison.Ordinal);
        Assert.Empty(result.Candidates);
    }

    [Fact]
    public void A_revision_installed_twice_with_identical_content_is_an_error_result_and_never_accepted_content()
    {
        // Regression (task 2.17): the validator built its merge input with one entry per installed copy and failed with an ArgumentException.
        // "Used once" only means the validator does not crash and can compute the other diagnostics. The installed set stays invalid.
        var copy = () => new TestPackage("acme:pkg/a", revision: 2, compatibleSince: 2).Defines("object", "acme:object/x");
        var result = Validate(EngineProfile.DevelopmentVersion, null, copy(), copy(), new TestPackage("acme:pkg/b").DependsOn("acme:pkg/a", 1, optional: true));
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.RefDuplicateDefinition, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("installed 2 times", diagnostic.Message, StringComparison.Ordinal);
        Assert.True(result.HasErrors, "an identical duplicate copy must never be reported as accepted content");
        Assert.Empty(result.UsablePackages); // Owner decision 1 (task 2.15): no usable copy of that revision, and nothing else of the invalid set either

        // The same holds without any other package, and for a duplicate that nothing depends on.
        var alone = Validate(EngineProfile.DevelopmentVersion, null, copy(), copy());
        Assert.True(alone.HasErrors);
        Assert.Empty(alone.UsablePackages);
        Assert.Equal([DiagnosticCodes.RefDuplicateDefinition], alone.Diagnostics.Select(d => d.Code));
    }

    [Fact]
    public void A_revision_installed_twice_with_different_digests_is_an_error_and_neither_copy_is_used()
    {
        var first = new TestPackage("acme:pkg/a").Defines("object", "acme:object/x");
        var second = new TestPackage("acme:pkg/a").Defines("object", "acme:object/x").Resource("resources/note.txt", "other");
        var result = Validate(EngineProfile.DevelopmentVersion, null, first, second);
        Assert.True(result.HasErrors);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.DepDigestMismatch && d.Severity == DiagnosticSeverity.Error);
        Assert.Empty(result.UsablePackages);
        var resolution = DependencyResolver.Resolve(result.Candidates.Select(p => p.Manifest), [TestSupport.Id("acme:pkg/a")]);
        Assert.Empty(resolution.Packages); // neither copy is chosen
    }

    /// <summary>
    /// A choice that oscillates (contracts 4.3, task 2.17 follow-up). Revision 2 of "p" requires "q" at revision 1 at most, and revision 2 of "q" requires "p" at revision 1
    /// at most. Chosen at revision 2 each, both are excluded by the other, so both fall to revision 1; chosen at revision 1 nothing constrains them, so both rise to
    /// revision 2 again. The rule "highest revision that satisfies every constraint of the chosen closure" has no fixed point here. The result is the blocking SFC-DEP-003
    /// and no usable content.
    /// </summary>
    [Fact]
    public void A_choice_that_does_not_stabilise_is_a_blocking_deterministic_dep_003_and_nothing_is_usable()
    {
        TestPackage[] Set() =>
        [
            new TestPackage("acme:pkg/p", revision: 1, compatibleSince: 1),
            new TestPackage("acme:pkg/p", revision: 2, compatibleSince: 1).DependsOn("acme:pkg/q", 1, max: 1),
            new TestPackage("acme:pkg/q", revision: 1, compatibleSince: 1),
            new TestPackage("acme:pkg/q", revision: 2, compatibleSince: 1).DependsOn("acme:pkg/p", 1, max: 1),
        ];

        var result = Validate(EngineProfile.DevelopmentVersion, null, Set());
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.DepConflictingConstraints);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("did not stabilise", diagnostic.Message, StringComparison.Ordinal);
        Assert.True(result.HasErrors);
        Assert.Empty(result.UsablePackages);

        var manifests = result.Candidates.Select(p => p.Manifest).ToList();
        var roots = manifests.Select(m => m.PackageId).DistinctBy(i => i.Value).ToList();
        var resolution = DependencyResolver.Resolve(manifests, roots);
        Assert.False(resolution.Succeeded);
        Assert.Empty(resolution.Packages);

        // identical diagnostics under every permutation of the input order
        var expected = result.Diagnostics.Select(Full).ToList();
        var set = Set();
        foreach (var order in new[] { new[] { 3, 2, 1, 0 }, [1, 3, 0, 2], [2, 0, 3, 1] })
        {
            var permuted = Validate(EngineProfile.DevelopmentVersion, null, [.. order.Select(i => set[i])]);
            Assert.Equal(expected, permuted.Diagnostics.Select(Full));
            Assert.Empty(permuted.UsablePackages);
            var again = DependencyResolver.Resolve(permuted.Candidates.Select(p => p.Manifest).Reverse(), roots.AsEnumerable().Reverse());
            Assert.Equal(resolution.Diagnostics.Select(Full), again.Diagnostics.Select(Full));
            Assert.Empty(again.Packages);
        }
    }

    private sealed class ChainRule(string kind) : IDefinitionMergeRule
    {
        public string Kind { get; } = kind;

        public MergeOutcome Merge(string id, ContentJsonObject current, LoadedDefinition extension) => MergeOutcome.Ok(current);
    }

    private static ContentValidationResult ValidateWithRule(params TestPackage[] packages) =>
        new ContentValidator(
            TestSupport.Engine(null, EngineProfile.DevelopmentVersion),
            TestSupport.EmbeddedValidator(),
            NodaTimeCivilTimeRules.Instance,
            mergeRules: new MergeRuleRegistry().Register(new ChainRule("object"))).Validate(packages.Select(p => (IPackageSource)p.Build().Source));

    [Fact]
    public void An_optional_dependency_that_is_unavailable_establishes_no_merge_precedence()
    {
        // Owner decision 8 (task 2.17): only resolved dependencies order competing definitions. Package a exists only as revision 1, so "optional a >= 2" is ignored.
        var unavailable = ValidateWithRule(
            new TestPackage("acme:pkg/a").Defines("object", "acme:object/x"),
            new TestPackage("acme:pkg/b").DependsOn("acme:pkg/a", 2, optional: true).Defines("object", "acme:object/x"));
        Assert.True(unavailable.HasErrors);
        Assert.Contains(unavailable.Diagnostics, d => d.Code == DiagnosticCodes.RefDuplicateDefinition);

        var resolution = DependencyResolver.Resolve(unavailable.Candidates.Select(p => p.Manifest), unavailable.Candidates.Select(p => p.Manifest.PackageId));
        Assert.False(resolution.DependsOn(TestSupport.Id("acme:pkg/b"), TestSupport.Id("acme:pkg/a")));

        // An optional dependency that is resolved orders the definitions like a required one, so the typed rule merges them.
        var resolved = ValidateWithRule(
            new TestPackage("acme:pkg/a").Defines("object", "acme:object/x"),
            new TestPackage("acme:pkg/b").DependsOn("acme:pkg/a", 1, optional: true).Defines("object", "acme:object/x"));
        Assert.Empty(resolved.Diagnostics);

        // A required dependency that is unresolved is reported, and does not order anything either.
        var missing = ValidateWithRule(
            new TestPackage("acme:pkg/a").Defines("object", "acme:object/x"),
            new TestPackage("acme:pkg/b").DependsOn("acme:pkg/a", 2).Defines("object", "acme:object/x"));
        Assert.True(missing.HasErrors);
        Assert.Contains(missing.Diagnostics, d => d.Code == DiagnosticCodes.DepNoSatisfyingRevision);
    }

    [Fact]
    public void An_optional_dependency_that_is_ignored_cannot_make_a_dependency_cycle()
    {
        // Regression (task 2.17): the order of the resolution used the ignored optional dependency as an edge and reported a cycle.
        var result = Validate(
            EngineProfile.DevelopmentVersion,
            null,
            new TestPackage("acme:pkg/a").DependsOn("acme:pkg/b", 2, optional: true),
            new TestPackage("acme:pkg/b").DependsOn("acme:pkg/a", 1));
        Assert.Empty(result.Diagnostics);
        var resolution = DependencyResolver.Resolve(result.Candidates.Select(p => p.Manifest), result.Candidates.Select(p => p.Manifest.PackageId));
        Assert.Equal(["acme:pkg/a", "acme:pkg/b"], resolution.Packages.Select(m => m.PackageId.Value));

        // A satisfied optional dependency is an ordinary edge, so a cycle through it is still a cycle.
        var cycle = Validate(
            EngineProfile.DevelopmentVersion,
            null,
            new TestPackage("acme:pkg/a").DependsOn("acme:pkg/b", 1, optional: true),
            new TestPackage("acme:pkg/b").DependsOn("acme:pkg/a", 1));
        Assert.Equal([DiagnosticCodes.DepCycle], cycle.Diagnostics.Select(d => d.Code));
    }

    [Fact]
    public void A_missing_or_unsatisfiable_revision_is_reported_and_no_other_revision_is_substituted()
    {
        var result = Validate(
            EngineProfile.DevelopmentVersion,
            null,
            new TestPackage("acme:pkg/base", revision: 1),
            new TestPackage("acme:pkg/mystery-like").DependsOn("acme:pkg/base", 2));
        Assert.Equal([DiagnosticCodes.DepNoSatisfyingRevision], result.Diagnostics.Select(d => d.Code));
        var resolution = DependencyResolver.Resolve(result.Candidates.Select(p => p.Manifest), [TestSupport.Id("acme:pkg/mystery-like")]);
        Assert.DoesNotContain(resolution.Packages, m => m.PackageId.Value == "acme:pkg/base");
    }
}
