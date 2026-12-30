using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.Core.World;

namespace StadensFall.Content.Validation;

/// <summary>
/// The historical layer: mystery windows and the official campaign sequence (content contracts 7.7 and section 8, requirements R20.1 to R20.6).
/// It reads every installed revision of every package, because a successor must start strictly after the deadline of <b>every supported
/// predecessor revision</b>, not only the newest one (R20.3). Order is read from the position in the sequence and nowhere else (OD-21a). There is
/// no global minimum margin (R20.4), and equal boundaries are rejected (R20.5). The check that a correction does not change a locked deadline
/// (<c>SFC-HIST-007</c>, R20.6) needs a Content_Lock and belongs to task 2.18.
/// </summary>
internal sealed class CampaignChronology(ICivilTimeRules time)
{
    /// <summary>The members that the contracts forbid on a mystery definition, because order belongs to the sequence alone (8.1).</summary>
    public static IReadOnlyList<string> ForbiddenMysteryMembers { get; } = ["order", "position", "predecessor", "successor"];

    private sealed record Window(WorldInstant Start, WorldInstant Deadline, DiagnosticLocation StartAt, DiagnosticLocation DeadlineAt);

    private sealed record EntryData(string MysteryText, string PackageText, IReadOnlyList<int> Revisions, int Index);

    public void Check(IReadOnlyList<LoadedPackage> installed, DiagnosticCollector sink)
    {
        var windows = new Dictionary<(string Package, int Revision, string Mystery), Window>();
        foreach (var package in installed.Where(p => p.Manifest.PackageType == PackageType.Mystery).OrderBy(p => p.Manifest.PackageId.Value, StringComparer.Ordinal).ThenBy(p => p.Manifest.Revision))
        {
            foreach (var definition in package.Definitions.Where(d => d.Kind == "mystery"))
            {
                CheckForbiddenMembers(package, definition, sink);
                if (CheckWindow(package, definition, sink) is { } window)
                {
                    windows[(package.Manifest.PackageId.Value, package.Manifest.Revision, definition.Id.Value)] = window;
                }
            }
        }

        var campaigns = installed.Where(p => p.Manifest.PackageType == PackageType.Campaign)
            .OrderBy(p => p.Manifest.PackageId.Value, StringComparer.Ordinal).ThenBy(p => p.Manifest.Revision).ToList();
        CheckSingleSequence(campaigns, sink);
        var sequences = new List<(LoadedPackage Package, LoadedDefinition Definition, List<EntryData> Entries)>();
        foreach (var campaign in campaigns)
        {
            foreach (var definition in campaign.Definitions.Where(d => d.Kind == "campaign_sequence"))
            {
                var entries = ReadEntries(campaign, definition, sink);
                CheckEntries(campaign, definition, entries, installed, windows, sink);
                sequences.Add((campaign, definition, entries));
            }
        }

        CheckAppendOnly(sequences, sink);
        CheckUnlistedMysteries(installed, sequences.Select(s => s.Entries).ToList(), sink);
    }

    /// <summary>
    /// The campaign checks that apply to <b>one locked Case</b> (Owner decision 1 of round 2 of task 2.18, contracts 8.4a). They are the minimal set that the active mystery
    /// needs and replace <see cref="Check"/> for a locked set, in which future and other mysteries, and the other supported revisions of the active one, are deliberately
    /// absent:
    /// <list type="number">
    /// <item>the locked set holds exactly one campaign package, with exactly one sequence definition (<c>SFC-HIST-005</c>);</item>
    /// <item>the active mystery's package is of type mystery and defines the mystery exactly once, and the mystery has no forbidden order member (<c>SFC-HIST-005</c>, <c>SFC-SCHEMA-003</c>);</item>
    /// <item>the active mystery's window is valid: exact <c>start</c> and <c>deadline</c>, <c>start &lt; deadline</c> (<c>SFC-HIST-001</c>, <c>SFC-HIST-002</c>);</item>
    /// <item>the active mystery is an entry of the sequence, in the active package, and is an entry (<c>SFC-HIST-011</c>) and occurs in exactly one entry (<c>SFC-HIST-004</c>, the duplicate-entry meaning);</item>
    /// <item>the locked revision of the package is among the supported revisions of that entry, and the list is well formed (<c>SFC-HIST-010</c>, <c>SFC-HIST-004</c>, <c>SFC-HIST-005</c>).</item>
    /// </list>
    /// Not applied: the availability of the other entries' packages and revisions (<c>SFC-DEP-008</c>), their windows, the strict successor rule against other entries
    /// (<c>SFC-HIST-003</c>), the append-only rules against other sequence revisions and the unlisted-mystery warning. The order and chronology relative to the earlier cases of a career
    /// belong to the case transition (<see cref="Locking.CampaignAdoption"/> and task 4.17), and the whole sequence is validated by <see cref="Check"/> over the installed set.
    /// </summary>
    public void CheckLockedCase(IReadOnlyList<LoadedPackage> locked, LockedMystery active, DiagnosticCollector sink)
    {
        var campaigns = locked.Where(p => p.Manifest.PackageType == PackageType.Campaign).OrderBy(p => p.Manifest.PackageId.Value, StringComparer.Ordinal).ToList();
        if (campaigns.Count != 1)
        {
            sink.Add(Diagnostic.Create(
                DiagnosticCodes.HistInvalidSequence,
                $"A locked Case holds exactly one campaign package, but the lock has {campaigns.Count} (contracts 8.1, 8.6).",
                new DiagnosticLocation(active.Package.Value, active.Revision, PackageFile)));
        }

        if (locked.FirstOrDefault(p => p.Manifest.PackageId == active.Package && p.Manifest.Revision == active.Revision) is { } mystery)
        {
            var defined = mystery.Manifest.PackageType == PackageType.Mystery
                ? mystery.Definitions.Where(d => d.Kind == "mystery" && d.Id == active.Mystery).ToList()
                : [];
            if (defined.Count != 1)
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.HistInvalidSequence,
                    mystery.Manifest.PackageType != PackageType.Mystery
                        ? $"Package '{active.Package}' of the active mystery is not of type mystery."
                        : $"Revision {active.Revision} of package '{active.Package}' defines the active mystery '{active.Mystery}' {defined.Count} times. It must define it exactly once.",
                    new DiagnosticLocation(active.Package.Value, active.Revision, PackageFile)));
            }
            else
            {
                CheckForbiddenMembers(mystery, defined[0], sink);
                CheckWindow(mystery, defined[0], sink);
            }
        }

        if (campaigns.Count != 1)
        {
            return;
        }

        var campaign = campaigns[0];
        var sequences = campaign.Definitions.Where(d => d.Kind == "campaign_sequence").ToList();
        if (sequences.Count != 1)
        {
            sink.Add(Diagnostic.Create(
                DiagnosticCodes.HistInvalidSequence,
                $"Campaign package '{campaign.Manifest.PackageId}' defines {sequences.Count} campaign sequences. A locked Case needs exactly one (contracts 8.1).",
                new DiagnosticLocation(campaign.Manifest.PackageId.Value, campaign.Manifest.Revision, PackageFile)));
            return;
        }

        var definition = sequences[0];
        var entries = ReadEntries(campaign, definition, sink);
        var related = entries.Where(e => e.MysteryText == active.Mystery.Value || e.PackageText == active.Package.Value).ToList();
        var exact = related.Where(e => e.MysteryText == active.Mystery.Value && e.PackageText == active.Package.Value).ToList();
        if (exact.Count == 0)
        {
            // The documented meaning of SFC-HIST-004 (a duplicate entry) does not cover this: the active mystery of the lock is not an entry of the locked campaign revision.
            sink.Add(Diagnostic.Create(
                DiagnosticCodes.HistActiveMysteryNotInSequence,
                related.Count == 0
                    ? $"The active mystery '{active.Mystery}' in package '{active.Package}' is not an entry of the locked campaign sequence '{definition.Id}'. Order is never guessed."
                    : $"The locked campaign sequence does not name the active mystery '{active.Mystery}' together with package '{active.Package}' in one entry.",
                At(campaign, definition, "/entries")));
            return;
        }

        if (exact.Count != 1 || related.Count != 1)
        {
            // Exactly the documented duplicate-entry meaning of SFC-HIST-004 (contracts 8.4 rule 2): a mystery or a package occurs in more than one entry.
            sink.Add(Diagnostic.Create(
                DiagnosticCodes.HistDuplicateOrUnlistedEntry,
                $"The active mystery '{active.Mystery}' or its package '{active.Package}' occurs in more than one entry of the locked campaign sequence. A mystery and a package have exactly one position.",
                At(campaign, definition, "/entries")));
            return;
        }

        var entry = exact[0];
        var entryAt = $"/entries/{entry.Index}";
        CheckRevisionList(campaign, definition, entry, entryAt, sink);
        if (!entry.Revisions.Contains(active.Revision))
        {
            sink.Add(Diagnostic.Create(
                DiagnosticCodes.HistRevisionNotSupported,
                $"Revision {active.Revision} of package '{active.Package}' is not among the supported revisions ({string.Join(", ", entry.Revisions)}) that the locked campaign revision {campaign.Manifest.Revision} lists for '{active.Mystery}'.",
                At(campaign, definition, entryAt + "/supported_revisions")));
        }
    }

    // ---- mystery windows (contracts 7.7, HIST-001, HIST-002) ---------------------------------------------------------------------------

    private static DiagnosticLocation At(LoadedPackage package, LoadedDefinition definition, string suffix = "") =>
        new(package.Manifest.PackageId.Value, package.Manifest.Revision, definition.File, definition.Pointer + suffix, definition.Id.Value);

    private static void CheckForbiddenMembers(LoadedPackage package, LoadedDefinition definition, DiagnosticCollector sink)
    {
        foreach (var name in ForbiddenMysteryMembers.Where(m => definition.Body.Get(m) is not null))
        {
            sink.Add(Diagnostic.Create(
                DiagnosticCodes.SchemaNullOrUnknownMember,
                $"A mystery definition has no '{name}' member. The case order is the position in the campaign sequence and is stored nowhere else (contracts 8.1).",
                At(package, definition, "/" + name)));
        }
    }

    private Window? CheckWindow(LoadedPackage package, LoadedDefinition definition, DiagnosticCollector sink)
    {
        var ok = true;
        WorldInstant? start = null;
        WorldInstant? deadline = null;
        foreach (var name in new[] { "start", "deadline" })
        {
            if (definition.Body.GetString(name) is not { } text)
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.HistMissingWindow,
                    $"Mystery '{definition.Id}' has no exact '{name}' instant (contracts 7.7).",
                    At(package, definition, "/" + name)));
                ok = false;
                continue;
            }

            // Syntax and range findings of the instant are reported by the annotation check (x-sf-type instant). Here only the value is needed.
            var parsed = InstantParser.Parse(text, time);
            if (!parsed.Succeeded)
            {
                ok = false;
            }
            else if (name == "start")
            {
                start = parsed.Instant;
            }
            else
            {
                deadline = parsed.Instant;
            }
        }

        if (!ok || start is null || deadline is null)
        {
            return null;
        }

        if (start.Value >= deadline.Value)
        {
            sink.Add(Diagnostic.Create(
                DiagnosticCodes.HistDeadlineNotAfterStart,
                $"Mystery '{definition.Id}' has a deadline ({definition.Body.GetString("deadline")}) that is not strictly after its start ({definition.Body.GetString("start")}).",
                At(package, definition, "/deadline"),
                [new RelatedLocation("start", At(package, definition, "/start"))]));
            return null;
        }

        return new Window(start.Value, deadline.Value, At(package, definition, "/start"), At(package, definition, "/deadline"));
    }

    // ---- the sequence (contracts section 8) --------------------------------------------------------------------------------------------

    // "Exactly one campaign_sequence definition exists in a resolved content set" (8.1). The revisions of one campaign package are alternatives, two
    // campaign packages with different ids are two sequences.
    private static void CheckSingleSequence(List<LoadedPackage> campaigns, DiagnosticCollector sink)
    {
        var ids = campaigns.Select(c => c.Manifest.PackageId.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        if (ids.Count < 2)
        {
            return;
        }

        var second = campaigns.First(c => c.Manifest.PackageId.Value == ids[1]);
        var first = campaigns.First(c => c.Manifest.PackageId.Value == ids[0]);
        sink.Add(Diagnostic.Create(
            DiagnosticCodes.HistInvalidSequence,
            $"A second campaign package '{ids[1]}' is installed next to '{ids[0]}'. Exactly one campaign sequence exists (contracts 8.1).",
            new DiagnosticLocation(second.Manifest.PackageId.Value, second.Manifest.Revision, PackageFile),
            [new RelatedLocation("conflicts_with", new DiagnosticLocation(first.Manifest.PackageId.Value, first.Manifest.Revision, PackageFile))]));
    }

    private const string PackageFile = "manifest.json";

    private static List<EntryData> ReadEntries(LoadedPackage campaign, LoadedDefinition definition, DiagnosticCollector sink)
    {
        var result = new List<EntryData>();
        if (definition.Body.GetArray("entries") is not { Items.Count: > 0 } entries)
        {
            sink.Add(Diagnostic.Create(
                DiagnosticCodes.HistInvalidSequence,
                $"The campaign sequence '{definition.Id}' has no entries.",
                At(campaign, definition, "/entries")));
            return result;
        }

        for (var i = 0; i < entries.Items.Count; i++)
        {
            if (entries.Items[i] is not ContentJsonObject entry)
            {
                continue; // the kind schema already reported the shape
            }

            var revisions = entry.GetArray("supported_revisions")?.Items.OfType<ContentJsonNumber>()
                .Where(n => n.IsIntegerToken).Select(n => checked((int)n.AsInt64())).ToList() ?? [];
            result.Add(new EntryData(entry.GetString("mystery") ?? string.Empty, entry.GetString("package") ?? string.Empty, revisions, i));
        }

        return result;
    }

    private void CheckEntries(
        LoadedPackage campaign,
        LoadedDefinition definition,
        List<EntryData> entries,
        IReadOnlyList<LoadedPackage> installed,
        Dictionary<(string Package, int Revision, string Mystery), Window> windows,
        DiagnosticCollector sink)
    {
        var seenMysteries = new Dictionary<string, int>(StringComparer.Ordinal);
        var seenPackages = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            var entryAt = $"/entries/{entry.Index}";
            CheckIdentifiers(campaign, definition, entry, entryAt, sink);
            CheckDuplicate(campaign, definition, seenMysteries, entry.MysteryText, entry, entryAt + "/mystery", "mystery", sink);
            CheckDuplicate(campaign, definition, seenPackages, entry.PackageText, entry, entryAt + "/package", "package", sink);
            CheckRevisionList(campaign, definition, entry, entryAt, sink);

            foreach (var revision in entry.Revisions.Distinct().Order())
            {
                var package = installed.FirstOrDefault(p => p.Manifest.PackageId.Value == entry.PackageText && p.Manifest.Revision == revision);
                if (package is null)
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.DepRevisionUnavailable,
                        $"Revision {revision} of package '{entry.PackageText}' is listed as supported for '{entry.MysteryText}' but is not installed.",
                        At(campaign, definition, entryAt + "/supported_revisions")));
                    continue;
                }

                if (package.Manifest.PackageType != PackageType.Mystery
                    || !package.Definitions.Any(d => d.Kind == "mystery" && d.Id.Value == entry.MysteryText))
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.HistInvalidSequence,
                        package.Manifest.PackageType != PackageType.Mystery
                            ? $"Package '{entry.PackageText}' is not of type mystery."
                            : $"Revision {revision} of package '{entry.PackageText}' does not define the mystery '{entry.MysteryText}'.",
                        At(campaign, definition, entryAt + "/mystery")));
                }
            }
        }

        // Strict successor rule over every supported revision of consecutive entries (8.4 rule 4).
        for (var i = 0; i + 1 < entries.Count; i++)
        {
            foreach (var predecessorRevision in entries[i].Revisions.Distinct().Order())
            {
                if (!windows.TryGetValue((entries[i].PackageText, predecessorRevision, entries[i].MysteryText), out var predecessor))
                {
                    continue;
                }

                foreach (var successorRevision in entries[i + 1].Revisions.Distinct().Order())
                {
                    if (!windows.TryGetValue((entries[i + 1].PackageText, successorRevision, entries[i + 1].MysteryText), out var successor)
                        || successor.Start > predecessor.Deadline)
                    {
                        continue;
                    }

                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.HistSuccessorNotAfterPredecessor,
                        $"Mystery '{entries[i + 1].MysteryText}' revision {successorRevision} starts at {Describe(successor.Start)}, which is not strictly after the deadline {Describe(predecessor.Deadline)} of predecessor '{entries[i].MysteryText}' revision {predecessorRevision}.",
                        successor.StartAt,
                        [new RelatedLocation("conflicts_with", predecessor.DeadlineAt)],
                        "Move the start after the predecessor deadline."));
                }
            }
        }
    }

    private static string Describe(WorldInstant instant) => instant.Milliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ms since 1970-01-01T00:00:00Z";

    private static void CheckIdentifiers(LoadedPackage campaign, LoadedDefinition definition, EntryData entry, string entryAt, DiagnosticCollector sink)
    {
        foreach (var (text, member) in new[] { (entry.MysteryText, "mystery"), (entry.PackageText, "package") })
        {
            var parse = AuthoredId.Parse(text);
            if (!parse.IsSuccess)
            {
                var generated = parse.Failure.Reason == IdentifierFailureReason.GeneratedIdentity;
                sink.Add(Diagnostic.Create(
                    generated ? DiagnosticCodes.RefGeneratedIdentity : DiagnosticCodes.SchemaInvalidIdentifier,
                    $"Invalid identifier '{text}' in the sequence: {parse.Failure.Message}",
                    At(campaign, definition, $"{entryAt}/{member}")));
            }
        }
    }

    private static void CheckDuplicate(LoadedPackage campaign, LoadedDefinition definition, Dictionary<string, int> seen, string value, EntryData entry, string pointer, string what, DiagnosticCollector sink)
    {
        if (seen.TryAdd(value, entry.Index))
        {
            return;
        }

        sink.Add(Diagnostic.Create(
            DiagnosticCodes.HistDuplicateOrUnlistedEntry,
            $"The {what} '{value}' occurs in entries {seen[value]} and {entry.Index} of the sequence. A {what} has exactly one position.",
            At(campaign, definition, pointer),
            [new RelatedLocation("conflicts_with", At(campaign, definition, $"/entries/{seen[value]}/{what}"))]));
    }

    private static void CheckRevisionList(LoadedPackage campaign, LoadedDefinition definition, EntryData entry, string entryAt, DiagnosticCollector sink)
    {
        var at = At(campaign, definition, entryAt + "/supported_revisions");
        if (entry.Revisions.Count != entry.Revisions.Distinct().Count())
        {
            sink.Add(Diagnostic.Create(DiagnosticCodes.HistDuplicateOrUnlistedEntry, $"supported_revisions of '{entry.MysteryText}' lists a revision more than once.", at));
        }
        else if (entry.Revisions.Zip(entry.Revisions.Skip(1)).Any(pair => pair.First >= pair.Second))
        {
            sink.Add(Diagnostic.Create(DiagnosticCodes.HistInvalidSequence, $"supported_revisions of '{entry.MysteryText}' must be strictly increasing.", at));
        }
    }

    // ---- earlier sequence revisions (8.5) ------------------------------------------------------------------------------------------------

    private static void CheckAppendOnly(List<(LoadedPackage Package, LoadedDefinition Definition, List<EntryData> Entries)> sequences, DiagnosticCollector sink)
    {
        foreach (var later in sequences)
        {
            foreach (var earlier in sequences.Where(s => s.Package.Manifest.PackageId == later.Package.Manifest.PackageId && s.Package.Manifest.Revision < later.Package.Manifest.Revision))
            {
                // A later revision is only measured against an earlier one that it declares itself compatible with (contracts 4.3).
                if (later.Package.Manifest.BackwardCompatibleSince > earlier.Package.Manifest.Revision)
                {
                    continue;
                }

                for (var i = 0; i < earlier.Entries.Count; i++)
                {
                    var was = earlier.Entries[i];
                    var related = new RelatedLocation("earlier_revision", At(earlier.Package, earlier.Definition, $"/entries/{i}"));
                    var now = later.Entries.FirstOrDefault(e => e.Index == i);
                    if (now is null || now.MysteryText != was.MysteryText)
                    {
                        sink.Add(Diagnostic.Create(
                            DiagnosticCodes.HistSequenceNotAppendOnly,
                            $"Revision {later.Package.Manifest.Revision} of the sequence does not keep position {i} of revision {earlier.Package.Manifest.Revision} ('{was.MysteryText}'). New entries may only be appended (contracts 8.5).",
                            At(later.Package, later.Definition, $"/entries/{i}"),
                            [related]));
                    }
                    else if (was.Revisions.Except(now.Revisions).Any())
                    {
                        sink.Add(Diagnostic.Create(
                            DiagnosticCodes.HistSupportedRevisionsShrank,
                            $"Revision {later.Package.Manifest.Revision} of the sequence drops supported revision(s) {string.Join(", ", was.Revisions.Except(now.Revisions).Order())} of '{was.MysteryText}' (contracts 8.5).",
                            At(later.Package, later.Definition, $"/entries/{i}/supported_revisions"),
                            [related]));
                    }
                }
            }
        }
    }

    // Warning of 8.4 rule 5: an installed mystery that no sequence entry names is never playable.
    private static void CheckUnlistedMysteries(IReadOnlyList<LoadedPackage> installed, List<List<EntryData>> sequences, DiagnosticCollector sink)
    {
        if (sequences.Count == 0)
        {
            return;
        }

        var named = sequences.SelectMany(s => s).Select(e => (e.PackageText, e.MysteryText)).ToHashSet();
        foreach (var package in installed.Where(p => p.Manifest.PackageType == PackageType.Mystery).OrderBy(p => p.Manifest.PackageId.Value, StringComparer.Ordinal).ThenBy(p => p.Manifest.Revision))
        {
            foreach (var definition in package.Definitions.Where(d => d.Kind == "mystery" && !named.Contains((package.Manifest.PackageId.Value, d.Id.Value))))
            {
                sink.Add(new Diagnostic(
                    DiagnosticCodes.HistDuplicateOrUnlistedEntry,
                    DiagnosticSeverity.Warning,
                    $"Mystery '{definition.Id}' is installed but no campaign sequence entry names it. It is never playable, and its order is never guessed.",
                    At(package, definition)));
            }
        }
    }
}
