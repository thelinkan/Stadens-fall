using System.Text;
using StadensFall.Application.Commands;
using StadensFall.Application.Dialogue;
using StadensFall.Application.Queries;
using StadensFall.Core.Archive;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;

namespace StadensFall.SyntheticCase;

/// <summary>
/// The text harness of the synthetic investigation (task 2.31, R16.8, R79.1). It drives a <see cref="SyntheticWorld"/> from a script of lines and writes a transcript, with no
/// 3D scene, no model and no real clock. It is deterministic: the same script on a fresh world of the same definition gives the identical transcript.
/// <para>
/// <b>Boundary.</b> Every consequential action is a <see cref="GameSession"/> command (<see cref="InspectSource"/>, <see cref="Acquire"/>, <see cref="AddNote"/>,
/// <see cref="PresentRecord"/>, <see cref="PresentStatement"/>, <see cref="AcquireArchiveRecord"/>, <see cref="CommitInterviewTurn"/>, <see cref="SubmitCase"/>) and every read is a session query (<see cref="GameSession.Journal"/>,
/// <see cref="GameSession.ViewSolution"/>). The harness holds no reference that lets it change the investigation, the evaluator, the rules or the solution store.
/// </para>
/// <para>
/// <b>Interviews and one documented stand-in.</b> (1) The <c>ask</c> verb runs the real interview pipeline of task 3.10: Game_Core plans the permitted meaning (<see cref="ResponsePlanner"/>), the scripted
/// provider only proposes wording, the semantic validator judges it, and the session command <see cref="CommitInterviewTurn"/> records what was said once (statement built from the authored entry only,
/// the Player learns it, transcript, cooperation). The M01 stand-in command that did this from the entry alone is gone. The harness itself changes no statement, no known-statement set and no investigation
/// state. The approved fixtures carry no authored surface wording, so the scripted reply of a question is used as the required fragment of the single assertion of its entry (harness-only wording,
/// <see cref="SyntheticWorld.HoldingsOf"/>). A withholding entry, a missing entry and a repeated question record nothing and the harness stays silent about it.
/// (2) There is no
/// application-level archive search yet (task 7.6), so <c>archive-search</c> and <c>archive-open</c> read the Core <see cref="PoliceArchive"/> directly (read-only, filtered before
/// retrieval by the lock, timeline, time and permissions). Acquiring an archive entry is a session command. The one thing the harness changes outside the session is the manual
/// clock (<c>advance</c>), which stands in for the World_Clock of task 6.x.
/// </para>
/// <para>
/// Verbs (developer-facing, English; all player-facing output is Swedish): <c>sources</c>, <c>inspect &lt;source&gt;</c>, <c>photo &lt;source&gt; [area]</c>, <c>copy &lt;source&gt;</c>,
/// <c>secure &lt;source&gt;</c>, <c>journal</c>, <c>note &lt;text&gt;</c>, <c>ask &lt;person&gt; &lt;question&gt;</c>, <c>statements</c>, <c>present &lt;r#|s#&gt; &lt;person&gt;</c>,
/// <c>archive-search [text]</c>, <c>archive-open &lt;entry&gt;</c>, <c>archive-acquire &lt;entry&gt;</c>, <c>submit &lt;suspect&gt; [r# ...]</c>, <c>solution</c>, <c>advance &lt;minutes&gt;</c>.
/// Records are named <c>r1</c>, <c>r2</c> in the order they were acquired, statements <c>s1</c>, <c>s2</c> in the order they were heard. Empty lines and lines that start with <c>#</c> are comments.
/// </para>
/// </summary>
public sealed class TextHarness
{
    private readonly SyntheticWorld _world;
    private readonly StringBuilder _transcript = new();
    private readonly Dictionary<string, RecordId> _records = new(StringComparer.Ordinal);
    private readonly Dictionary<RecordId, string> _recordAliases = [];
    private readonly Dictionary<string, StatementId> _statements = new(StringComparer.Ordinal);
    private readonly Dictionary<StatementId, string> _statementAliases = [];
    private readonly Dictionary<(string Person, string Topic), string> _heard = [];
    private long _command;

    public TextHarness(SyntheticWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
    }

    public SyntheticWorld World => _world;

    /// <summary>Everything written so far, with lines separated by <c>\n</c>.</summary>
    public string Transcript => _transcript.ToString();

    /// <summary>The record named <paramref name="alias"/> (<c>r1</c>, ...), or null.</summary>
    public RecordId? Record(string alias) => _records.TryGetValue(alias, out var id) ? id : null;

    /// <summary>The statement named <paramref name="alias"/> (<c>s1</c>, ...), or null.</summary>
    public StatementId? Statement(string alias) => _statements.TryGetValue(alias, out var id) ? id : null;

    /// <summary>Runs a whole script (lines separated by any newline) and returns the transcript so far.</summary>
    public string Run(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        foreach (var line in script.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            Execute(line);
        }

        return Transcript;
    }

    /// <summary>Runs one line and returns what it wrote (without the echoed line).</summary>
    public string Execute(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var trimmed = line.Trim();
        if (trimmed.Length == 0 || trimmed.StartsWith('#'))
        {
            return string.Empty;
        }

        _transcript.Append("> ").Append(trimmed).Append('\n');
        var echoed = _transcript.Length;
        var parts = trimmed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var verb = parts[0];
        var rest = parts.Length > 1 ? parts[1] : string.Empty;
        switch (verb)
        {
            case "sources": Sources(); break;
            case "inspect": Inspect(rest); break;
            case "photo": Acquire(rest, AcquisitionMethod.Photograph); break;
            case "copy": Acquire(rest, AcquisitionMethod.Copy); break;
            case "secure": Acquire(rest, AcquisitionMethod.Secure); break;
            case "journal": Journal(); break;
            case "note": Note(rest); break;
            case "ask": Ask(rest); break;
            case "statements": Statements(); break;
            case "present": Present(rest); break;
            case "archive-search": ArchiveSearch(rest); break;
            case "archive-open": ArchiveOpen(rest); break;
            case "archive-acquire": ArchiveAcquire(rest); break;
            case "submit": Submit(rest); break;
            case "solution": Solution(); break;
            case "advance": Advance(rest); break;
            default: Out($"Okänt kommando: {verb}"); break;
        }

        return _transcript.ToString(echoed, _transcript.Length - echoed);
    }

    private void Out(string text) => _transcript.Append("  ").Append(text).Append('\n');

    private CommandId NextId() => new(++_command);

    private string PersonName(string alias) => _world.PersonNames.GetValueOrDefault(alias, alias);

    private SpecSource? SourceByAlias(string alias) => _world.Spec.Sources.FirstOrDefault(s => s.Alias == alias);

    private EntityId SourceId(SpecSource source) =>
        EntityId.Authored(source.Kind == SourceKind.Document ? EntityKind.Record : EntityKind.Object, AuthoredId.Parse(source.Id).Value);

    private string SourceAliasOf(EntityId? id) =>
        id is null ? "arkivet" : _world.Spec.Sources.FirstOrDefault(s => SourceId(s) == id)?.Alias ?? id.Identity.Text;

    private bool Rejected(CommandResult result)
    {
        if (result.IsAccepted)
        {
            return false;
        }

        Out("Avvisat: " + result.Message!.Text);
        return true;
    }

    private void Sources()
    {
        // Every source is listed in the same way. Nothing marks one as more important than another.
        foreach (var source in _world.Spec.Sources.OrderBy(s => s.Alias, StringComparer.Ordinal))
        {
            var place = _world.Spec.Locations.First(l => l.Id == source.LocationId).Label;
            Out($"{source.Alias}: {source.Title} ({place})");
        }
    }

    private void Inspect(string alias)
    {
        if (SourceByAlias(alias) is not { } source)
        {
            Out("Det finns inget sådant här.");
            return;
        }

        var result = _world.Session.Execute(new InspectSource(NextId(), _world.Token, SourceId(source)));
        if (!Rejected(result) && result.Output is CommandOutput.SourceReading reading)
        {
            Out("Du läser: " + reading.Text);
        }
    }

    private void Acquire(string arguments, AcquisitionMethod method)
    {
        var parts = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 1 or > 2 || SourceByAlias(parts[0]) is not { } source)
        {
            Out("Det finns inget sådant här.");
            return;
        }

        CaptureAreaId? area = null;
        if (parts.Length == 2)
        {
            if (source.Areas?.FirstOrDefault(a => a.Alias == parts[1]) is not { } named)
            {
                Out("Det finns ingen sådan del.");
                return;
            }

            area = new CaptureAreaId(AuthoredId.Parse(named.Id).Value);
        }

        var result = _world.Session.Execute(new Acquire(NextId(), _world.Token, SourceId(source), method, _world.Player, area));
        if (Rejected(result))
        {
            return;
        }

        foreach (var recorded in result.Events.OfType<DomainEvent.RecordAcquired>())
        {
            var alias = "r" + (_records.Count + 1);
            _records[alias] = recorded.Record;
            _recordAliases[recorded.Record] = alias;
            Out($"Säkrat som {alias} ({MethodText(recorded.Method)}).");
        }
    }

    private static string MethodText(AcquisitionMethod method) => method switch
    {
        AcquisitionMethod.Photograph => "fotografi",
        AcquisitionMethod.Copy => "kopia",
        AcquisitionMethod.Secure => "säkrat original",
        _ => method.ToString(),
    };

    private void Journal()
    {
        var journal = _world.Session.Journal(new ViewerContext.Player());
        if (journal.Records.Count == 0 && journal.Notes.Count == 0)
        {
            Out("Journalen är tom.");
            return;
        }

        foreach (var entry in journal.Records)
        {
            var origin = entry.ArchiveEntry is { } archive ? $"arkivpost {ArchiveAliasOf(archive)}" : $"källa {SourceAliasOf(entry.OriginalSource)}";
            var area = entry.Area is { } captured ? $", del {AreaAlias(captured)}" : string.Empty;
            Out($"{_recordAliases.GetValueOrDefault(entry.Id, "?")}: {MethodText(entry.Method)}, {origin}{area}: {entry.Text}");
        }

        foreach (var note in journal.Notes)
        {
            Out($"Anteckning: {note.Text}");
        }
    }

    private string AreaAlias(CaptureAreaId area) =>
        _world.Spec.Sources.SelectMany(s => s.Areas ?? []).FirstOrDefault(a => AuthoredId.Parse(a.Id).Value == area.Id)?.Alias ?? area.Id.Value;

    private string ArchiveAliasOf(ArchiveEntryId id) =>
        _world.Spec.ArchiveFiles.FirstOrDefault(f => ArchiveEntryId.Authored(AuthoredId.Parse(f.Id).Value).Equals(id))?.Alias ?? id.ToString();

    private void Note(string text)
    {
        var result = _world.Session.Execute(new AddNote(NextId(), _world.Token, text, []));
        if (!Rejected(result))
        {
            Out("Anteckningen är sparad.");
        }
    }

    private void Ask(string arguments)
    {
        var parts = arguments.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !_world.People.TryGetValue(parts[0], out var person))
        {
            Out("Det finns ingen sådan person.");
            return;
        }

        var alias = parts[0];
        var question = parts[1];
        if (_world.Spec.Questions.FirstOrDefault(q => q.PersonAlias == alias && q.Question == question) is not { } spec)
        {
            // A question without a scripted reply: the provider has nothing to propose. A recoverable failure: nothing is invented and nothing is recorded (R36.3).
            Out($"{PersonName(alias)} svarar inte på det.");
            return;
        }

        var topic = new PropositionId(AuthoredId.Parse(spec.TopicId).Value);
        var interviewee = new Reference<PersonKind>(person);

        // The real pipeline (task 3.10): the question is one validated unit whose topic is the scripted question's own (a suggested question carries its topic, contracts 3.13), Game_Core plans
        // the permitted meaning, the scripted provider only proposes wording, the semantic validator judges it, and the session commit records what was said, once.
        var interpretation = new ValidatedInterpretation(question, [new QuestionUnit(0, question, UnitIntent.Question, [], null, null, null)]);
        var plan = ResponsePlanner.Plan(_world.HoldingsOf(person), interpretation, [new TopicSelection(0, topic)]);
        var shaped = CooperationShaping.Shape(plan, _world.Interviews.Interpersonal.For(interviewee));
        var service = new InterviewTurnService(new KeyedProvider(_world.Dialogue, SyntheticWorld.Prompt(alias, question)), SemanticValidator.Default);
        var delivered = service.DeliverAsync(shaped, plan, interpretation, PersonName(alias), CancellationToken.None).GetAwaiter().GetResult();
        if (!delivered.IsCommittable)
        {
            // A recoverable state in the system voice: nothing is invented, shown as the person's ignorance or recorded (R36.3, R38.13).
            Out(delivered.SystemText!);
            return;
        }

        var result = _world.Session.Execute(new CommitInterviewTurn(NextId(), _world.Token, new TurnCommitId("turn-" + (_command + 1)), interviewee, interpretation, plan, delivered.Units, delivered.Context));
        if (!result.IsAccepted)
        {
            Out($"{PersonName(alias)} svarar inte på det.");
            return;
        }

        foreach (var unit in delivered.Units)
        {
            Out($"{PersonName(alias)}: {unit.Text}");
        }

        foreach (var recorded in result.Events.OfType<DomainEvent.StatementRecorded>())
        {
            var statementAlias = "s" + (_statements.Count + 1);
            _statements[statementAlias] = recorded.Statement;
            _statementAliases[recorded.Statement] = statementAlias;
            _heard[(alias, spec.TopicId)] = statementAlias;
            Out($"Uttalandet är sparat som {statementAlias}.");
        }
    }

    /// <summary>Gives the scripted provider the key that the M01 script always used (person and question), whatever the real request text is. The real request is built by the pipeline.</summary>
    private sealed class KeyedProvider(IDialogueProvider inner, string key) : IDialogueProvider
    {
        public ProviderInfo Info => inner.Info;

        public Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken) => inner.InterpretAsync(request, cancellationToken);

        public Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken) =>
            inner.RealiseAsync(new RealiseRequest(key, request.Context, request.MaxTokens, request.Seed), cancellationToken);
    }
    private void Statements()
    {
        if (_statements.Count == 0)
        {
            Out("Inga uttalanden har hörts.");
            return;
        }

        foreach (var alias in _statements.Keys.OrderBy(k => k.Length).ThenBy(k => k, StringComparer.Ordinal))
        {
            var heard = _heard.First(h => h.Value == alias);
            var question = _world.Spec.Questions.First(q => q.PersonAlias == heard.Key.Person && q.TopicId == heard.Key.Topic);
            Out($"{alias}: {PersonName(heard.Key.Person)}: {question.Reply}");
        }
    }

    private void Present(string arguments)
    {
        var parts = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !_world.People.TryGetValue(parts[1], out var person))
        {
            Out("Det går inte att visa.");
            return;
        }

        var to = new Reference<PersonKind>(person);
        CommandResult result;
        if (_records.TryGetValue(parts[0], out var record))
        {
            result = _world.Session.Execute(new PresentRecord(NextId(), _world.Token, record, to));
        }
        else if (_statements.TryGetValue(parts[0], out var statement))
        {
            result = _world.Session.Execute(new PresentStatement(NextId(), _world.Token, statement, to));
        }
        else
        {
            Out("Det går inte att visa.");
            return;
        }

        if (!Rejected(result))
        {
            Out($"Du visar {parts[0]} för {PersonName(parts[1])}.");
        }
    }

    private void ArchiveSearch(string text)
    {
        try
        {
            var result = _world.Archive.Search(new ArchiveQuery(text.Length == 0 ? null : text), _world.Lock, _world.Timeline, _world.Clock.Now, _world.Permissions);
            if (result.Hits.Count == 0)
            {
                Out("Inga träffar i arkivet.");
                return;
            }

            foreach (var hit in result.Hits)
            {
                Out($"{ArchiveAliasOf(hit.Id)}: {hit.Title}");
            }
        }
        catch (LockedArchiveContentMissingException)
        {
            // Never an empty list that looks like a complete archive (Owner decision 6, 2026-12-30).
            Out("Arkivet kan inte öppnas just nu.");
        }
    }

    private ArchiveEntryId? ArchiveEntryOf(string alias) =>
        _world.Spec.ArchiveFiles.FirstOrDefault(f => f.Alias == alias) is { } file ? ArchiveEntryId.Authored(AuthoredId.Parse(file.Id).Value) : null;

    private void ArchiveOpen(string alias)
    {
        if (ArchiveEntryOf(alias) is not { } entry)
        {
            Out("Det finns ingen sådan arkivpost.");
            return;
        }

        try
        {
            var document = _world.Archive.Open(entry, _world.Lock, _world.Timeline, _world.Clock.Now, _world.Permissions);
            if (document is null)
            {
                // The same answer for an unknown, a not yet available and an unauthorised entry.
                Out("Det går inte att göra just nu.");
                return;
            }

            Out($"Arkivet: {document.Title}: {document.Text}");
        }
        catch (LockedArchiveContentMissingException)
        {
            Out("Arkivet kan inte öppnas just nu.");
        }
    }

    private void ArchiveAcquire(string alias)
    {
        if (ArchiveEntryOf(alias) is not { } entry)
        {
            Out("Det finns ingen sådan arkivpost.");
            return;
        }

        var consulted = EntityId.Authored(EntityKind.Location, AuthoredId.Parse(_world.Spec.ConsultationLocationId).Value);
        var result = _world.Session.Execute(new AcquireArchiveRecord(NextId(), _world.Token, entry, consulted, _world.Player));
        if (Rejected(result))
        {
            return;
        }

        foreach (var recorded in result.Events.OfType<DomainEvent.RecordAcquired>())
        {
            var recordAlias = "r" + (_records.Count + 1);
            _records[recordAlias] = recorded.Record;
            _recordAliases[recorded.Record] = recordAlias;
            Out($"Säkrat som {recordAlias} ({MethodText(recorded.Method)}, arkivpost {alias}).");
        }
    }

    private void Submit(string arguments)
    {
        var parts = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !_world.People.TryGetValue(parts[0], out var suspect))
        {
            Out("Det finns ingen sådan person.");
            return;
        }

        var selected = new List<RecordId>();
        foreach (var alias in parts.Skip(1))
        {
            if (!_records.TryGetValue(alias, out var record))
            {
                Out($"Det finns ingen handling som heter {alias}.");
                return;
            }

            selected.Add(record);
        }

        var result = _world.Session.Execute(new SubmitCase(NextId(), _world.Token, new Submission([suspect], selected)));
        if (Rejected(result))
        {
            return;
        }

        if (result.Output is CommandOutput.CaseFeedback feedback)
        {
            Out(FeedbackText(feedback.Meaning.Category));
            foreach (var note in feedback.Meaning.Notes)
            {
                Out("Anmärkning: " + note.Text.InlineText);
            }
        }
    }

    private static string FeedbackText(FeedbackCategory category) => category switch
    {
        FeedbackCategory.NoCaseEstablished => "Åklagaren: Underlaget räcker inte för att väcka åtal. Inlämningen avvisas.",
        FeedbackCategory.SupportIncomplete => "Åklagaren: Underlaget är ofullständigt. Komplettera och lämna in igen.",
        FeedbackCategory.CaseSupported => "Åklagaren: Underlaget räcker för att väcka åtal. Ärendet kan avslutas.",
        _ => category.ToString(),
    };

    private void Solution()
    {
        if (_world.Session.ViewSolution() is { } reveal)
        {
            Out("Lösning: " + reveal.Text);
        }
        else
        {
            Out("Lösningen är inte tillgänglig.");
        }
    }

    private void Advance(string minutes)
    {
        if (!int.TryParse(minutes, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value) || value <= 0)
        {
            Out("Ange ett antal minuter.");
            return;
        }

        _world.Clock.Advance(value * 60_000L);
        Out($"{value} minuter går.");
    }
}
