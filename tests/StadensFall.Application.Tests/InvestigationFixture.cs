using StadensFall.Application.Commands;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;

namespace StadensFall.Application.Tests;

internal sealed class TestClock : IWorldClock
{
    public WorldInstant Now { get; set; } = new(0);
}

internal sealed class RecordingDiagnostics : ICommandDiagnostics
{
    public List<string> Details { get; } = [];

    public void Rejected(CommandId command, string commandName, string detail) => Details.Add($"{commandName}: {detail}");
}

/// <summary>Builds a small session: a letter (document), a knife (physical item) and a note on a door, with a controllable clock.</summary>
internal sealed class InvestigationFixture
{
    public const string CareerHex = "0123456789abcdef0123456789abcdef";

    public static AuthoredId Authored(string text) => AuthoredId.Parse(text).Value;

    public static readonly SessionToken Token = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));

    public static readonly EntityId Letter = EntityId.Authored(EntityKind.Record, Authored("test:record/letter"));
    public static readonly EntityId Knife = EntityId.Authored(EntityKind.Object, Authored("test:object/knife"));
    public static readonly EntityId Hidden = EntityId.Authored(EntityKind.Record, Authored("test:record/hidden"));
    public static readonly EntityId Locked = EntityId.Authored(EntityKind.Record, Authored("test:record/locked"));
    public static readonly EntityId Diary = EntityId.Authored(EntityKind.Record, Authored("test:record/diary"));
    public static readonly CaptureAreaId Page1 = new(Authored("test:area/page1"));
    public static readonly CaptureAreaId Page2 = new(Authored("test:area/page2"));
    public static readonly CaptureAreaId Page3 = new(Authored("test:area/page3"));
    public static readonly CaptureAreaId NoSuchArea = new(Authored("test:area/none"));
    public const string DiaryContext = "Låg i en byrålåda i köket.";
    public static readonly EntityId Kitchen = EntityId.Authored(EntityKind.Location, Authored("test:location/kitchen"));
    public static readonly Reference<PersonKind> Investigator = new(EntityId.Authored(EntityKind.Person, Authored("test:person/investigator")));
    public static readonly Reference<PersonKind> Witness = new(EntityId.Authored(EntityKind.Person, Authored("test:person/witness")));

    public TestClock Clock { get; } = new();

    public RecordingDiagnostics Diagnostics { get; } = new();

    public History<string> LetterContent { get; } = new();

    public InvestigationState State { get; }

    public StatementLog Statements { get; } = new();

    public PlayerKnownStatements KnownStatements { get; } = new();

    public History<string> DiaryContent { get; } = new();

    public History<string> Page2Content { get; } = new();

    public GameSession Session { get; }

    private long _command;

    public InvestigationFixture()
    {
        LetterContent.Append(new Dated<string>("Jag kommer på torsdag.", TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
        var knifeContent = new History<string>();
        knifeContent.Append(new Dated<string>("En kökskniv med trähandtag.", TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
        var lockedContent = new History<string>();
        lockedContent.Append(new Dated<string>("Inlåst dokument.", TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
        var hiddenContent = new History<string>();
        hiddenContent.Append(new Dated<string>("Ett dokument som inte kan läsas ännu.", TimeInterval.StartingAt(new WorldInstant(10_000)), ValueSource.Authored));

        DiaryContent.Append(new Dated<string>("Sida 1: Anna var här. Sida 2: Dörren var olåst.", TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
        var page1 = new History<string>();
        page1.Append(new Dated<string>("Sida 1: Anna var här.", TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
        Page2Content.Append(new Dated<string>("Sida 2: Dörren var olåst.", TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
        var page3 = new History<string>();
        page3.Append(new Dated<string>("Sida 3: Ny anteckning.", TimeInterval.StartingAt(new WorldInstant(5_000)), ValueSource.Authored));

        State = new InvestigationState(
        [
            new Source(Diary, SourceKind.Document, Kitchen, SourceState.Accessible, Custody.InSitu, AcquisitionMethods.Photograph | AcquisitionMethods.Copy, DiaryContent,
                [new CaptureArea(Page1, page1), new CaptureArea(Page2, Page2Content), new CaptureArea(Page3, page3)], contextText: DiaryContext),
            new Source(Letter, SourceKind.Document, Kitchen, SourceState.Accessible, Custody.InSitu, AcquisitionMethods.Photograph | AcquisitionMethods.Copy, LetterContent),
            new Source(Knife, SourceKind.PhysicalItem, Kitchen, SourceState.Accessible, Custody.InSitu, AcquisitionMethods.Photograph | AcquisitionMethods.Secure, knifeContent),
            new Source(Locked, SourceKind.Document, Kitchen, SourceState.Inaccessible, Custody.InSitu, AcquisitionMethods.Photograph, lockedContent),
            new Source(Hidden, SourceKind.Document, Kitchen, SourceState.Accessible, Custody.InSitu, AcquisitionMethods.Photograph, hiddenContent),
        ]);
        Session = new GameSession(Token, Clock, State, Statements, new SequentialGeneratedIdSource(CareerId.Parse(CareerHex).Value), Diagnostics, KnownStatements);
    }

    public CommandId NextId() => new(++_command);

    public CommandResult Inspect(EntityId source) => Session.Execute(new InspectSource(NextId(), Token, source));

    public CommandResult Acquire(EntityId source, AcquisitionMethod method) =>
        Session.Execute(new Acquire(NextId(), Token, source, method, Investigator));

    public CommandResult AcquireArea(EntityId source, CaptureAreaId area) =>
        Session.Execute(new Acquire(NextId(), Token, source, AcquisitionMethod.Photograph, Investigator, area));

    /// <summary>A text fingerprint of everything the investigation layer holds, to prove that a command changed nothing.</summary>
    public static string Fingerprint(InvestigationState state) =>
        string.Join("|",
            state.Sources.Select(s => $"{s.Id}:{s.Custody}:{s.State}:{string.Join(",", s.Content.Entries.Select(e => e.Value))}"))
        + "#" + string.Join("|", state.Records.Select(r => $"{r.Id}:{r.Method}:{r.OriginalSource}:{r.LocatedAt}:{r.AcquiredAt.Milliseconds}:{r.AcquiredBy.Target}:{r.Payload.Area}:{r.Payload.CapturedText}:{r.ContextText}"))
        + "#" + string.Join("|", state.Notes.Select(n => $"{n.Id}:{n.Text}:{string.Join(",", n.Links)}"))
        + "#" + string.Join("|", state.Presentations.Select(p => $"{p.Sequence}:{p.Item}:{p.To.Target}:{p.At.Milliseconds}"));
}
