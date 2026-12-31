using StadensFall.Core.Investigation;

namespace StadensFall.SyntheticCase;

// The code-side part of a synthetic content definition (task 2.31).
//
// What the content packages define (through the real pipeline): packages, people, places, the mystery, which things exist as evidence sources (record and object definitions),
// propositions, what each person may say (narrative entries), what each person holds (information entries) and every protected scenario rule (evidence items, origin dependencies,
// the case evaluation: contracts 3.12).
//
// What no approved content kind can express yet, and therefore lives here and is cross-checked against the content when the world is built (an M01 limitation, reported to the Owner):
// the text of a source and its capture areas, the Swedish wording of a scripted reply, the authored historical archive files, and the text of the solution. None of this is invented
// in the engine: a source, a person, an archive entry or a topic that the content does not define makes the build fail.

/// <summary>A place that a source is found at. The identifier is defined by the town package.</summary>
public sealed record SpecLocation(string Id, string Label);

/// <summary>A named part of a source that a partial photograph can capture. <paramref name="Id"/> is the authored area identifier that the evidence items of the content name.</summary>
public sealed record SpecArea(string Alias, string Id, string Text);

/// <summary>
/// One readable, photographable, copyable or securable thing. <paramref name="Id"/> is a <c>record</c> or <c>object</c> definition of the content. Ordinary things (a notice board, a
/// fishing net) are listed exactly like case things: the harness never marks one as more important than another.
/// </summary>
public sealed record SpecSource(
    string Alias,
    string Id,
    string Title,
    SourceKind Kind,
    string LocationId,
    AcquisitionMethods Permitted,
    string Text,
    string? ContextText = null,
    IReadOnlyList<SpecArea>? Areas = null);

/// <summary>A person that the player can address. <paramref name="Id"/> is a <c>person</c> definition of the content.</summary>
public sealed record SpecPerson(string Alias, string Id);

/// <summary>
/// One scripted exchange. The scripted provider returns <paramref name="Reply"/> for exactly this person and question. <paramref name="TopicId"/> must be the topic of an authored
/// narrative entry of that person: the content decides whether the person discloses (and what is asserted) or withholds. The reply wording is not content (no content form exists).
/// </summary>
public sealed record SpecQuestion(string PersonAlias, string Question, string TopicId, string Reply);

/// <summary>
/// An authored historical police file. <paramref name="VisibleFromOffsetDays"/> is the date rule relative to the start of the case (null: no rule, so the file is never admitted),
/// <paramref name="RequiredAccessId"/> an access that the player does not hold at the start.
/// </summary>
public sealed record SpecArchiveFile(string Alias, string Id, string Title, string Text, string? ContextText, int? VisibleFromOffsetDays, string? RequiredAccessId = null);

/// <summary>A complete synthetic content definition: which content directory it uses and the code-side parts that the content cross-checks.</summary>
public sealed record SyntheticSpec(
    string Name,
    string ContentDirectory,
    string CampaignPackageId,
    string CasePackageId,
    string TownPackageId,
    string MysteryId,
    IReadOnlyList<SpecLocation> Locations,
    string ConsultationLocationId,
    IReadOnlyList<SpecPerson> People,
    IReadOnlyList<SpecSource> Sources,
    IReadOnlyList<SpecQuestion> Questions,
    IReadOnlyList<SpecArchiveFile> ArchiveFiles,
    string SolutionText);
