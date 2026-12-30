using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.Core.World;

namespace StadensFall.TestSupport.Archive;

/// <summary>
/// The minimal deterministic Police_Archive fixture of task 2.23 (design section 7, "the M01-W03 fixture proves the contract with a small deterministic index"). A handful of
/// authored historical files covers every availability rule (a date rule, an earlier-Case permission with and without spoiler validation, no rule at all, a restricted file),
/// and a played-case timeline covers the second source. Nothing here is random, and no file carries a relevance, a rank or a score. The texts are Swedish like all player-facing content.
/// Test support only: production projects must not reference it.
/// </summary>
public static class ArchiveFixture
{
    public static AuthoredId Id(string text) => AuthoredId.Parse(text).Value!;

    /// <summary>The first Case of the fixture career, starting at <see cref="Case1Start"/>.</summary>
    /// <remarks>It is the mystery of the scenario packages of the content tests (<c>test:mystery/scenario-fixture</c>), so a lock created over them and an archive set resolved for this Case name the same Case (Owner decision 7, 2026-12-30).</remarks>
    public static readonly AuthoredId Case1 = Id("test:mystery/scenario-fixture");

    /// <summary>The second Case, starting at <see cref="Case2Start"/>.</summary>
    public static readonly AuthoredId Case2 = Id("test:mystery/case-002");

    public static readonly WorldInstant Case1Start = new(1_000_000);

    public static readonly WorldInstant Case2Start = new(5_000_000);

    /// <summary>The access that the restricted files require.</summary>
    public static readonly AuthoredId RestrictedAccess = Id("test:access/restricted");

    public static readonly AuthoredId OtherAccess = Id("test:access/other");

    public static readonly AuthoredId OrdinaryFile = Id("test:archive/inbrott-bruksgatan");
    public static readonly AuthoredId RestrictedFile = Id("test:archive/brand-hamnen");
    public static readonly AuthoredId LaterFile = Id("test:archive/forsvinnande-skogsvagen");
    public static readonly AuthoredId EarlierPermittedFile = Id("test:archive/gammalt-vittnesmal");
    public static readonly AuthoredId UnvalidatedFile = Id("test:archive/ovaliderad-akt");
    public static readonly AuthoredId NoRuleFile = Id("test:archive/utan-regel");

    /// <summary>A file with a date rule that is met by both Cases, from the start of the career.</summary>
    public static AuthoredHistoricalFile Ordinary(string text = "Anmälan om inbrott i ett förråd. Inga misstänkta noterades.") =>
        new(OrdinaryFile, "Inbrott i Bruksgatan 1998", text, new ArchiveAvailability(new WorldInstant(0), null, null), contextText: "Ur polisens arkiv.");

    /// <summary>A file with a date rule that also requires an access.</summary>
    public static AuthoredHistoricalFile Restricted() =>
        new(RestrictedFile, "Brand vid hamnen 2003", "Utredningen lades ned. Orsaken förblev oklar.", new ArchiveAvailability(new WorldInstant(0), null, null), RestrictedAccess);

    /// <summary>A file that becomes available only to a Case that starts after <see cref="Case1Start"/> (the second Case).</summary>
    public static AuthoredHistoricalFile Later() =>
        new(LaterFile, "Försvinnande i Skogsvägen", "Ärendet avslutades utan åtgärd.", new ArchiveAvailability(new WorldInstant(2_000_000), null, null));

    /// <summary>A file that is visible to later Cases only, but permits the first Case explicitly, with spoiler validation passed for it.</summary>
    public static AuthoredHistoricalFile EarlierPermitted() =>
        new(
            EarlierPermittedFile,
            "Gammalt vittnesmål",
            "Ett vittne beskriver en okänd bil.",
            new ArchiveAvailability(new WorldInstant(2_000_000), [Case1], ValidatedFor(Case1, EarlierPermittedFile, "Gammalt vittnesmål", "Ett vittne beskriver en okänd bil.")));

    /// <summary>A spoiler validation result for exactly the content revision with these fields (no context text), validated for <paramref name="forCase"/>.</summary>
    public static SpoilerValidationRef ValidatedFor(AuthoredId forCase, AuthoredId file, string title, string text, string? contextText = null) =>
        new([new ValidatedRevision(forCase, AuthoredHistoricalFile.ComputeContentDigest(file, title, text, contextText))]);

    /// <summary>The same permission as <see cref="EarlierPermitted"/>, but the spoiler validation did not pass: the earlier Case is not admitted.</summary>
    public static AuthoredHistoricalFile Unvalidated() =>
        new(UnvalidatedFile, "Ovaliderad akt", "Innehåll som inte är granskat.", new ArchiveAvailability(new WorldInstant(2_000_000), [Case1], SpoilerValidationRef.None));

    /// <summary>A file without any availability rule. Its fictional date and the installation of its package make it available in no Case (R28.6).</summary>
    public static AuthoredHistoricalFile NoRule() =>
        new(NoRuleFile, "Akt utan tillgänglighetsregel", "Daterad långt före varje ärende.", ArchiveAvailability.Never);

    public static IReadOnlyList<AuthoredHistoricalFile> AllFiles() => [Ordinary(), Restricted(), Later(), EarlierPermitted(), Unvalidated(), NoRule()];

    /// <summary>A store with every fixture file installed.</summary>
    public static ArchiveContentStore Store()
    {
        var store = new ArchiveContentStore();
        foreach (var file in AllFiles())
        {
            store.Install(file);
        }

        return store;
    }

    /// <summary>The resolved archive set of the first Case: the ordinary file, the restricted file and the explicitly permitted earlier file.</summary>
    public static ResolvedArchiveSet SetForCase1(IEnumerable<AuthoredHistoricalFile>? files = null) =>
        ArchiveSetResolver.Resolve(files ?? AllFiles(), Case1, Case1Start);

    /// <summary>The resolved archive set of the second Case: the ordinary, the restricted and the later file.</summary>
    public static ResolvedArchiveSet SetForCase2(IEnumerable<AuthoredHistoricalFile>? files = null) =>
        ArchiveSetResolver.Resolve(files ?? AllFiles(), Case2, Case2Start);

    public static readonly TimelineRevision Revision1 = new(1);

    public static readonly TimelineRevision Revision2 = new(2);

    /// <summary>A record of the first played Case, recorded at <paramref name="recordedAt"/>.</summary>
    public static PlayedCaseRecord Played(TimelineRevision revision, string key = "slutrapport", WorldInstant? recordedAt = null, AuthoredId? access = null) =>
        new(key, revision, Case1, "Slutrapport, ärende 1", "Gärningspersonen identifierades och åtalades.", recordedAt ?? new WorldInstant(4_000_000), access);

    /// <summary>The timeline before the first Case was closed: no played record.</summary>
    public static CareerTimeline EmptyTimeline() => new(Revision1);

    /// <summary>The timeline after the first Case was closed (revision 2): one played-case record.</summary>
    public static CareerTimeline TimelineAfterCase1() => new(Revision2, [Played(Revision2)]);
}
