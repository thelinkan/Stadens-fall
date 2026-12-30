using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Validation;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;

namespace StadensFall.Content.Locking;

/// <summary>When a career asks to adopt a newer campaign revision (contracts 8.7 rule 1).</summary>
public enum AdoptionContext
{
    /// <summary>Inside the atomic Transition_Service operation that starts the next case, or when a career that waits for its next case is evaluated at such a transition. The only context in which adoption can happen.</summary>
    Transition,

    /// <summary>During an active case. An active case retains its exact locked campaign revision.</summary>
    ActiveCase,

    /// <summary>In any save made during an active case, and in a Case_Start_Backup or its restoration. A backup keeps and restores its own lock exactly.</summary>
    SaveOrBackup,
}

/// <summary>A concluded case of a career: the mystery and the exact revision of its package that was played (contracts 8.6).</summary>
public sealed record PlayedCase(AuthoredId Mystery, int PackageRevision);

/// <summary>
/// The outcome of evaluating the adoption of a newer campaign revision. <see cref="Effective"/> is the campaign revision the career continues under: the adopted
/// revision, or the locked one when nothing was adopted. <see cref="Rejections"/> holds one <c>SFC-HIST-009</c> per rejected candidate (or one for a context in which
/// adoption is not allowed).
/// </summary>
public sealed class CampaignAdoptionResult
{
    internal CampaignAdoptionResult(LoadedPackage effective, bool adopted, IReadOnlyList<Diagnostic> rejections)
    {
        Effective = effective;
        Adopted = adopted;
        Rejections = rejections;
    }

    public LoadedPackage Effective { get; }

    public bool Adopted { get; }

    public IReadOnlyList<Diagnostic> Rejections { get; }
}

/// <summary>
/// Which newer campaign revision a career may adopt at a case transition (content contracts 8.7, <c>SFC-HIST-009</c>, task 2.18). Only the decision rule is here. The
/// atomic Transition_Service that records the new lock, the backup and the report is task 4.17. The evaluation is a pure function of its inputs: it changes no lock
/// and no earlier case record, and it never depends on installation order, so a retry from a restored lock evaluates the then-installed revisions again (rule 4).
/// <para>
/// A candidate <c>N</c> is a campaign revision of the same package, newer than the locked <c>L</c> and compatible by contracts 4.3 (<c>N.backward_compatible_since &lt;= L</c>).
/// It must keep the entries of <c>L</c> in place (<c>SFC-HIST-006</c>), still support the exact revision of every played case (<c>SFC-HIST-008</c>), and its chronology must
/// hold as a whole (<c>SFC-HIST-003</c> and the other findings of <see cref="CampaignChronology"/>). The highest candidate that passes is adopted. A candidate that fails is
/// rejected as a whole with <c>SFC-HIST-009</c>, which names <c>L</c>, <c>N</c> and the cause, and the career keeps <c>L</c> (an unusable newer revision never blocks a case
/// that the locked revision can start).
/// </para>
/// </summary>
public sealed class CampaignAdoption(ICivilTimeRules time)
{
    /// <param name="context">Adoption is allowed only at a transition.</param>
    /// <param name="locked">The career's locked campaign revision <c>L</c>.</param>
    /// <param name="installed">Every installed, loaded package (campaign revisions and the mystery packages they name).</param>
    /// <param name="played">The concluded cases in order: position <c>i</c> is the case played at entry <c>i</c>.</param>
    public CampaignAdoptionResult Evaluate(AdoptionContext context, LoadedPackage locked, IReadOnlyList<LoadedPackage> installed, IReadOnlyList<PlayedCase> played)
    {
        ArgumentNullException.ThrowIfNull(locked);
        ArgumentNullException.ThrowIfNull(installed);
        ArgumentNullException.ThrowIfNull(played);
        var rejections = new List<Diagnostic>();
        var lockedId = locked.Manifest.PackageId;
        var lockedRevision = locked.Manifest.Revision;
        if (context != AdoptionContext.Transition)
        {
            rejections.Add(Diagnostic.Create(
                DiagnosticCodes.HistCampaignNotAdoptable,
                $"A newer revision of campaign '{lockedId}' is not adopted during an active case, in a save or in a Case_Start_Backup. The career keeps revision {lockedRevision} (contracts 8.7).",
                new DiagnosticLocation(lockedId.Value, lockedRevision, "manifest.json")));
            return new CampaignAdoptionResult(locked, false, rejections);
        }

        var lockedEntries = SequenceEntries.Read(locked);
        foreach (var candidate in installed
                     .Where(p => p.Manifest.PackageType == PackageType.Campaign && p.Manifest.PackageId == lockedId && p.Manifest.Revision > lockedRevision)
                     .OrderByDescending(p => p.Manifest.Revision))
        {
            var causes = CausesOf(candidate, lockedRevision, lockedEntries, installed, played);
            if (causes.Count == 0)
            {
                return new CampaignAdoptionResult(candidate, true, rejections);
            }

            rejections.Add(Diagnostic.Create(
                DiagnosticCodes.HistCampaignNotAdoptable,
                $"Campaign revision {candidate.Manifest.Revision} of '{lockedId}' cannot be adopted over the locked revision {lockedRevision}: {string.Join("; ", causes.Select(c => $"{c.Code} {c.Text}"))}. The career keeps revision {lockedRevision}.",
                new DiagnosticLocation(lockedId.Value, candidate.Manifest.Revision, "manifest.json"),
                [new RelatedLocation("locked", new DiagnosticLocation(lockedId.Value, lockedRevision, "manifest.json"))]));
        }

        return new CampaignAdoptionResult(locked, false, rejections);
    }

    private List<(string Code, string Text)> CausesOf(
        LoadedPackage candidate,
        int lockedRevision,
        IReadOnlyList<SequenceEntry> lockedEntries,
        IReadOnlyList<LoadedPackage> installed,
        IReadOnlyList<PlayedCase> played)
    {
        var causes = new List<(string Code, string Text)>();
        if (candidate.Manifest.BackwardCompatibleSince > lockedRevision)
        {
            causes.Add((DiagnosticCodes.DepNoSatisfyingRevision, $"revision {candidate.Manifest.Revision} declares compatibility only since revision {candidate.Manifest.BackwardCompatibleSince}"));
        }

        var entries = SequenceEntries.Read(candidate);
        for (var i = 0; i < lockedEntries.Count; i++)
        {
            if (i >= entries.Count || entries[i].Mystery != lockedEntries[i].Mystery)
            {
                causes.Add((DiagnosticCodes.HistSequenceNotAppendOnly, $"position {i} no longer names '{lockedEntries[i].Mystery}'"));
            }
        }

        for (var i = 0; i < played.Count; i++)
        {
            if (i >= entries.Count || !entries[i].Revisions.Contains(played[i].PackageRevision))
            {
                causes.Add((DiagnosticCodes.HistSupportedRevisionsShrank, $"revision {played[i].PackageRevision} of the case played at position {i} is no longer supported"));
            }
        }

        // The chronology of the candidate as a whole: the candidate and every installed revision of the mystery packages that it names.
        var named = entries.Select(e => e.Package).ToHashSet(StringComparer.Ordinal);
        var sink = new DiagnosticCollector();
        new CampaignChronology(time).Check([candidate, .. installed.Where(p => p.Manifest.PackageType == PackageType.Mystery && named.Contains(p.Manifest.PackageId.Value))], sink);
        foreach (var finding in sink.ToSortedList().Where(d => d.Severity == DiagnosticSeverity.Error))
        {
            causes.Add((finding.Code, finding.Message));
        }

        return causes;
    }
}

/// <summary>One entry of a campaign sequence as text: the mystery identifier, the identifier of its package and the supported package revisions.</summary>
internal sealed record SequenceEntry(string Mystery, string Package, IReadOnlyList<int> Revisions);

/// <summary>Reads the entries of the first <c>campaign_sequence</c> of a loaded campaign package (the loader and the validator have already checked the shape).</summary>
internal static class SequenceEntries
{
    public static List<SequenceEntry> Read(LoadedPackage campaign)
    {
        var result = new List<SequenceEntry>();
        foreach (var definition in campaign.Definitions.Where(d => d.Kind == "campaign_sequence"))
        {
            foreach (var item in definition.Body.GetArray("entries")?.Items ?? [])
            {
                if (item is not ContentJsonObject entry)
                {
                    continue;
                }

                var revisions = entry.GetArray("supported_revisions")?.Items.OfType<ContentJsonNumber>().Where(n => n.IsIntegerToken).Select(n => checked((int)n.AsInt64())).ToList() ?? [];
                result.Add(new SequenceEntry(entry.GetString("mystery") ?? string.Empty, entry.GetString("package") ?? string.Empty, revisions));
            }

            break;
        }

        return result;
    }
}
