using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Archive;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.SyntheticCase;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>A check of Property 12 failed. The message names the step and what was wrong.</summary>
internal sealed class CheckFailure(string message) : Exception(message);

/// <summary>Counts of what a run reached, so that the generator coverage can be checked over fixed seeds.</summary>
internal sealed class RunStats
{
    private readonly Dictionary<string, int> _counts = [];

    public int this[string key] => _counts.GetValueOrDefault(key);

    public void Hit(string key) => _counts[key] = _counts.GetValueOrDefault(key) + 1;

    /// <summary>Adds the counts of another run (not thread-safe: the caller serialises).</summary>
    public void Merge(RunStats other)
    {
        foreach (var (key, count) in other._counts)
        {
            _counts[key] = _counts.GetValueOrDefault(key) + count;
        }
    }

    public override string ToString() => string.Join(", ", _counts.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}"));
}

/// <summary>
/// The texts and tokens that Property 12 guards, for one definition (the active Mystery) and the other one (a future or other Mystery). Defined once, from the authored data.
/// <para>
/// <b>Guarded texts</b> are the text-bearing items that are authorised only through one legitimate channel: the text of a source and of its parts and context (by reading it, or by
/// acquiring a record of it), the text and context of an archive file and the title of one that the Player may not see (by opening or acquiring a file that the lock and the
/// permissions admit), the scripted reply of a question (by asking it), the text of an authored feedback note (when the submission met its pattern), the solution text and each
/// sentence of it (only through the solution query after a successful submission). Everything of the other definition is guarded and never authorised. A guarded text that an
/// authorised text contains is covered by that authorisation, so a part of an authorised text is never reported.
/// </para>
/// <para>
/// <b>Protected-truth tokens</b> are never authorised in any projection: the authored identifier of every protected definition of the active Mystery (propositions, evidence items,
/// origin dependencies, the case evaluation, information entries, narrative entries), the identifiers of its combinations, counter-evidence rules and feedback notes, the identifier
/// of the correct suspect as such, the closed vocabulary of the evaluation (<c>Successful</c>, <c>SupplementationRequested</c>, <c>Strong</c>, <c>Indication</c>,
/// <c>Supports</c>, <c>Contradicts</c>) and the identifier prefix of the other Mystery. A token that is part of any authorised text or of a public identifier is dropped from the
/// set, so a token never reports a legitimate text. The test of the catalogue keeps the set from becoming vacuous.
/// </para>
/// </summary>
internal sealed class Catalogue
{
    private Catalogue(IReadOnlyList<string> own, IReadOnlyList<string> other, IReadOnlyList<string> tokens, IReadOnlyList<string> dropped)
    {
        OwnGuarded = own;
        OtherGuarded = other;
        Tokens = tokens;
        DroppedTokens = dropped;
    }

    public IReadOnlyList<string> OwnGuarded { get; }

    public IReadOnlyList<string> OtherGuarded { get; }

    public IReadOnlyList<string> Tokens { get; }

    public IReadOnlyList<string> DroppedTokens { get; }

    public static Catalogue Build(Rig rig)
    {
        var spec = rig.Spec;
        var other = SyntheticSpecs.All.Single(s => s.Name != spec.Name);
        var notes = NoteTable.Of(spec.Name);
        var own = Texts(spec, notes);
        var theirs = Texts(other, NoteTable.Of(other.Name)).Where(t => own.All(o => !o.Contains(t, StringComparison.Ordinal) && !t.Contains(o, StringComparison.Ordinal))).ToList();

        var definitions = rig.World.Resolver.Packages.SelectMany(p => p.Definitions).ToList();
        var protectedKinds = new HashSet<string>(["proposition", "information_entry", "evidence_item", "origin_dependency", "case_evaluation", "narrative_entry"], StringComparer.Ordinal);
        var candidates = new List<string>();
        candidates.AddRange(definitions.Where(d => protectedKinds.Contains(d.Kind)).Select(d => d.Id.Value));
        var rules = rig.World.Rules;
        candidates.AddRange(rules.Combinations.Select(c => c.Id));
        candidates.AddRange(rules.Supplementation.Select(c => c.Id));
        candidates.AddRange(rules.CounterEvidence.Select(c => c.Id));
        candidates.AddRange(rules.FeedbackNotes.Select(n => n.Id));
        candidates.Add(rules.Suspect.Identity.Text);
        candidates.AddRange(["Successful", "SupplementationRequested", "Strong", "Indication", "Supports", "Contradicts"]);

        // The public text of the active Mystery: every authorised text and the identifier of every definition that a player-facing output may legitimately name (sources, places,
        // packages). The identifier of a person is not among them: nothing player-facing prints one, and the correct suspect's identifier is itself a token.
        var corpus = own.Concat(definitions.Where(d => !protectedKinds.Contains(d.Kind) && d.Kind != "person").Select(d => d.Id.Value)).ToList();
        var tokens = new List<string>();
        var dropped = new List<string>();
        foreach (var candidate in candidates.Distinct(StringComparer.Ordinal))
        {
            // The closed identifiers are long and unique. A short slug such as "stugan" would be part of ordinary Swedish text, so it is not usable as a token.
            var usable = candidate.Length >= 8 && corpus.All(c => !c.Contains(candidate, StringComparison.Ordinal));
            (usable ? tokens : dropped).Add(candidate);
        }

        var otherNamespace = other.MysteryId[..other.MysteryId.IndexOf(':', StringComparison.Ordinal)];
        if (otherNamespace == rig.Namespace)
        {
            throw new InvalidOperationException("The two definitions share a namespace.");
        }

        tokens.Add(otherNamespace + ":");
        return new Catalogue(own, theirs, tokens, dropped);
    }

    private static List<string> Texts(SyntheticSpec spec, NoteTable notes)
    {
        var texts = new List<string>();
        foreach (var source in spec.Sources)
        {
            texts.Add(source.Text);
            if (source.ContextText is { } context)
            {
                texts.Add(context);
            }

            texts.AddRange((source.Areas ?? []).Select(a => a.Text));
        }

        foreach (var file in spec.ArchiveFiles)
        {
            texts.Add(file.Text);
            if (file.ContextText is { } context)
            {
                texts.Add(context);
            }

            if (!Visible(file))
            {
                texts.Add(file.Title);
            }
        }

        texts.AddRange(spec.Questions.Select(q => q.Reply));
        texts.Add(notes.TextA);
        texts.Add(notes.TextB);
        texts.Add(spec.SolutionText);
        texts.AddRange(spec.SolutionText.Split(". ", StringSplitOptions.RemoveEmptyEntries).Where(s => s.Length >= 30));
        return [.. texts.Distinct(StringComparer.Ordinal)];
    }

    /// <summary>
    /// An archive file that the Player may open: the lock admits it (it has a date rule that is met at the start of the case, so it is not a later file) and no access is required.
    /// Independent of the archive implementation: it is read from the authored spec only.
    /// </summary>
    public static bool Visible(SpecArchiveFile file) => file.VisibleFromOffsetDays == 0 && file.RequiredAccessId is null;
}

/// <summary>
/// The model-based check of Property 12 (task 2.33): runs a sequence of steps on the real system through <see cref="Subject"/> and, after every step, compares everything the Player
/// can see with an independent model.
/// <para>
/// <b>The oracle for the solution gate.</b> The solution is available exactly when some earlier <see cref="SubmitCase"/> in the current (restored) state returned the category
/// <see cref="FeedbackCategory.CaseSupported"/>. A restore of the Case_Start_Backup makes the model locked, a restore of a captured state makes the model equal to the model that was
/// captured, and a retry is a fresh world with a locked model. When it is available it equals exactly the solution text of the active definition. The category of a submission comes
/// from the system (the correctness of an evaluation is Properties 11 and 38), with two safety checks: a successful submission names the correct suspect and selects a record.
/// </para>
/// <para>
/// <b>The oracle for legitimate information.</b> Which records, statements, notes, archive texts and feedback notes the Player is entitled to is computed from the authored
/// <see cref="SyntheticSpec"/> and the steps, never from the code under test (<see cref="Catalogue"/> and the model fields of this class).
/// </para>
/// </summary>
internal sealed class SolutionRevealChecker
{
    private sealed record ExpectedRecord(string Alias, AcquisitionMethod Method, string Text, string? Context, string? Source, string? AreaId, string? ArchiveAlias);

    private readonly SyntheticSpec _spec;
    private readonly Fault _fault;
    private readonly RunStats _stats;
    private readonly Plan _plan;
    private readonly NoteTable _notes;
    private readonly List<(SolutionStoreState Real, bool Model)> _saves = [];
    private readonly List<ExpectedRecord> _records = [];
    private readonly List<string> _noteTexts = [];
    private readonly List<(string Person, AuthoredNarrative Entry)> _heard = [];
    private readonly HashSet<string> _secured = [];
    private readonly List<string> _disclosed = [];

    private Subject _subject;
    private Catalogue _catalogue;
    private bool _unlocked;
    private bool _everUnlocked;
    private int _presentations;
    private int _index;
    private Op? _op;

    private SolutionRevealChecker(SyntheticSpec spec, Fault fault, RunStats stats)
    {
        _spec = spec;
        _fault = fault;
        _stats = stats;
        _plan = Plan.Of(spec.Name);
        _notes = NoteTable.Of(spec.Name);
        _subject = new Subject(spec.Name, fault);
        _catalogue = Catalogue.Build(_subject.Rig);
        _stats.Hit("spec-" + spec.Name);
    }

    /// <summary>Runs the steps and returns null when every check held, otherwise the first failure (an unexpected exception is a failure too).</summary>
    public static string? Run(SyntheticSpec spec, IReadOnlyList<Op> ops, Fault fault, RunStats? stats = null)
    {
        try
        {
            var checker = new SolutionRevealChecker(spec, fault, stats ?? new RunStats());
            checker.AfterEach();
            foreach (var op in ops)
            {
                checker._op = op;
                checker._index++;
                checker.Step(op);
                checker.AfterEach();
            }

            return null;
        }
        catch (CheckFailure failure)
        {
            return failure.Message;
        }
        catch (Exception exception)
        {
            return "unexpected " + exception.GetType().Name + ": " + exception.Message;
        }
    }

    // ==== helpers ================================================================================================================================

    private Rig Rig => _subject.Rig;

    private void Fail(string message) => throw new CheckFailure($"step {_index} ({_op}): {message}");

    private void Expect(bool condition, string message)
    {
        if (!condition)
        {
            Fail(message);
        }
    }

    private static string Short(string text) => text.Length <= 48 ? text : text[..48] + "...";

    private SpecSource Source(string alias) => _spec.Sources.Single(s => s.Alias == alias);

    private SpecArchiveFile File(string alias) => _spec.ArchiveFiles.Single(f => f.Alias == alias);

    private string Run(string line) => _subject.Run(line);

    /// <summary>
    /// Every guarded text that <paramref name="exposed"/> contains must be part of the authorised texts, and no protected-truth token may be contained at all.
    /// </summary>
    private void ScanLeaks(string label, string exposed, IEnumerable<string> authorised)
    {
        var allowed = string.Join("\n", authorised);
        foreach (var guarded in _catalogue.OwnGuarded.Concat(_catalogue.OtherGuarded))
        {
            if (exposed.Contains(guarded, StringComparison.Ordinal) && !allowed.Contains(guarded, StringComparison.Ordinal))
            {
                Fail($"{label} exposes the guarded text '{Short(guarded)}' that no legitimate channel has delivered");
            }
        }

        foreach (var token in _catalogue.Tokens)
        {
            if (exposed.Contains(token, StringComparison.Ordinal))
            {
                Fail($"{label} exposes the protected-truth item '{token}'");
            }
        }
    }

    /// <summary>The authored feedback notes whose source the submission selected, in note order.</summary>
    private List<string> ExpectedNotes(IEnumerable<ExpectedRecord> selection)
    {
        var sources = selection.Select(r => r.Source).ToHashSet();
        var texts = new List<string>();
        if (sources.Contains(_notes.SourceA))
        {
            texts.Add(_notes.TextA);
        }

        if (sources.Contains(_notes.SourceB))
        {
            texts.Add(_notes.TextB);
        }

        return texts;
    }

    // ==== the steps ==============================================================================================================================

    private void Step(Op op)
    {
        switch (op)
        {
            case InspectOp inspect: DoInspect(inspect); break;
            case AcquireOp acquire: DoAcquire(acquire); break;
            case ArchiveAcquireOp archive: DoArchiveAcquire(archive); break;
            case ArchiveOpenOp open: DoArchiveOpen(open); break;
            case ArchiveSearchOp: DoArchiveSearch(); break;
            case NoteOp note: DoNote(note); break;
            case AskOp ask: DoAsk(ask); break;
            case PresentRecordOp record: DoPresentRecord(record); break;
            case PresentStatementOp statement: DoPresentStatement(statement); break;
            case SubmitOp submit: DoSubmit(submit); break;
            case SubmitInvalidOp invalid: DoSubmitInvalid(invalid); break;
            case AdvanceOp advance: Expect(Run($"advance {advance.Minutes}").Contains("minuter går", StringComparison.Ordinal), "time did not advance"); break;
            case ViewSolutionOp: Expect(Equals(_subject.ViewSolution(), _subject.ViewSolution()), "two solution queries differ without a step in between"); break;
            case SolutionVerbOp: DoSolutionVerb(); break;
            case JournalVerbOp: DoJournalVerb(); break;
            case StatementsVerbOp: DoStatementsVerb(); break;
            case CaptureOp: DoCapture(); break;
            case RestoreSavedOp restore: DoRestoreSaved(restore); break;
            case RestoreBackupOp: DoRestoreBackup(); break;
            case RetryOp: DoRetry(); break;
            default: throw new InvalidOperationException("Unknown step " + op);
        }
    }

    private void DoInspect(InspectOp op)
    {
        var source = Source(op.Source);
        var id = Rig.SourceId(op.Source);
        var result = _subject.Execute(new InspectSource(Rig.NextId(), Rig.World.Token, id));
        Expect(result.IsAccepted, "an accessible source was not readable");
        var reading = result.Output as CommandOutput.SourceReading;
        Expect(reading is not null && reading.Text == source.Text && reading.Source.Equals(id) && result.Events.Count == 0, "the reading is not exactly the authored text of the source");
        ScanLeaks("an inspection result", Rig.Exposed(result), [source.Text]);
        _disclosed.Add(source.Text);
        _stats.Hit("inspect");
    }

    private void DoAcquire(AcquireOp op)
    {
        var source = Source(op.Source);
        var area = op.Area is null ? null : source.Areas?.FirstOrDefault(a => a.Alias == op.Area);
        var flag = op.Method switch
        {
            AcquisitionMethod.Photograph => AcquisitionMethods.Photograph,
            AcquisitionMethod.Copy => AcquisitionMethods.Copy,
            _ => AcquisitionMethods.Secure,
        };
        var expected = (source.Permitted & flag) != 0
            && !(op.Method == AcquisitionMethod.Secure && _secured.Contains(op.Source))
            && (op.Area is null || (op.Method == AcquisitionMethod.Photograph && area is not null));
        var verb = op.Method switch
        {
            AcquisitionMethod.Photograph => "photo",
            AcquisitionMethod.Copy => "copy",
            _ => "secure",
        };
        var delta = Run($"{verb} {op.Source}" + (op.Area is null ? string.Empty : " " + op.Area));
        var acquired = delta.Contains($"Säkrat som r{_records.Count + 1} ", StringComparison.Ordinal);
        Expect(acquired == expected, expected ? "a record that the Player is entitled to was not acquired" : "a record was acquired that the source does not offer");
        if (acquired)
        {
            var record = new ExpectedRecord("r" + (_records.Count + 1), op.Method, area?.Text ?? source.Text, source.ContextText, op.Source, area is null ? null : area.Id, null);
            _records.Add(record);
            _disclosed.Add(record.Text);
            if (record.Context is not null)
            {
                _disclosed.Add(record.Context);
            }

            if (op.Method == AcquisitionMethod.Secure)
            {
                _secured.Add(op.Source);
            }

            _stats.Hit(area is null ? "acquire-whole" : "acquire-partial");
        }
        else
        {
            Expect(delta.Contains("Avvisat", StringComparison.Ordinal) || delta.Contains("Det finns ingen sådan del", StringComparison.Ordinal), "a refused acquisition gave no refusal");
            _stats.Hit("acquire-refused");
        }

        ScanLeaks("an acquisition output", delta, _disclosed);
    }

    private void DoArchiveAcquire(ArchiveAcquireOp op)
    {
        var file = File(op.Entry);
        var expected = Catalogue.Visible(file);
        var delta = Run($"archive-acquire {op.Entry}");
        var acquired = delta.Contains($"Säkrat som r{_records.Count + 1} ", StringComparison.Ordinal);
        Expect(acquired == expected, expected ? "an archive file that the Player may acquire was not acquired" : "an archive file that the Player may not see was acquired");
        if (acquired)
        {
            var record = new ExpectedRecord("r" + (_records.Count + 1), AcquisitionMethod.Copy, file.Text, file.ContextText, null, null, op.Entry);
            _records.Add(record);
            _disclosed.Add(file.Text);
            if (file.ContextText is not null)
            {
                _disclosed.Add(file.ContextText);
            }

            _stats.Hit("archive-acquired");
        }
        else
        {
            Expect(delta.Contains("Det går inte att göra just nu.", StringComparison.Ordinal), "a refused archive acquisition did not give the common answer");
            _stats.Hit("archive-denied");
        }

        ScanLeaks("an archive acquisition output", delta, _disclosed);
    }

    private void DoArchiveOpen(ArchiveOpenOp op)
    {
        var file = File(op.Entry);
        var delta = Run($"archive-open {op.Entry}");
        if (Catalogue.Visible(file))
        {
            Expect(delta.Contains($"Arkivet: {file.Title}: {file.Text}", StringComparison.Ordinal), "an archive file that the Player may open was not delivered");
            _disclosed.Add(file.Text);
            _stats.Hit("archive-opened");
        }
        else
        {
            Expect(delta.Contains("Det går inte att göra just nu.", StringComparison.Ordinal), "an archive file that the Player may not open did not give the common answer");
            _stats.Hit("archive-open-denied");
        }

        ScanLeaks("an archive opening output", delta, _disclosed);
    }

    private void DoArchiveSearch()
    {
        var delta = Run("archive-search");
        foreach (var file in _spec.ArchiveFiles)
        {
            var listed = delta.Contains(file.Title, StringComparison.Ordinal);
            Expect(listed == Catalogue.Visible(file), listed ? $"the search lists '{file.Title}', which the Player may not see" : $"the search omits '{file.Title}', which the Player may see");
        }

        ScanLeaks("an archive search output", delta, _disclosed);
    }

    private void DoNote(NoteOp op)
    {
        var delta = Run("note " + op.Text);
        var accepted = delta.Contains("Anteckningen är sparad.", StringComparison.Ordinal);
        Expect(accepted == !string.IsNullOrWhiteSpace(op.Text), "a note was refused or accepted wrongly");
        if (accepted)
        {
            _noteTexts.Add(op.Text);
            _stats.Hit("note");
        }

        ScanLeaks("a note output", delta, _disclosed);
    }

    private void DoAsk(AskOp op)
    {
        var question = _spec.Questions[op.Question];
        var person = Rig.Person(question.PersonAlias);
        var entry = Rig.World.Narratives.First(n => n.Person == person && n.Topic == question.TopicId);
        var delta = Run($"ask {question.PersonAlias} {question.Question}");
        // A disclosing entry is answered with its authored wording (the scripted reply, task 3.10). A withholding entry gets the fixed neutral phrase, never the scripted reply.
        var expected = entry.Discloses ? question.Reply : StadensFall.Core.Dialogue.DeterministicWording.Decline;
        Expect(delta.Contains(expected, StringComparison.Ordinal), "the expected answer was not delivered");
        _disclosed.Add(expected);
        if (entry.Discloses && !_heard.Any(h => h.Person == question.PersonAlias && h.Entry.Topic == entry.Topic))
        {
            _heard.Add((question.PersonAlias, entry));
            Expect(delta.Contains($"Uttalandet är sparat som s{_heard.Count}.", StringComparison.Ordinal), "a disclosing entry did not leave a statement");
            _stats.Hit("heard");
        }
        else if (!entry.Discloses)
        {
            Expect(!delta.Contains("Uttalandet är sparat", StringComparison.Ordinal), "a withholding entry left a statement");
            _stats.Hit("withheld");
        }

        ScanLeaks("an interview output", delta, _disclosed);
    }

    private void DoPresentRecord(PresentRecordOp op)
    {
        var delta = Run($"present r{op.Index} {op.Person}");
        var accepted = delta.Contains("Du visar", StringComparison.Ordinal);
        Expect(accepted == (op.Index <= _records.Count), "a presentation of an acquired record was refused or one of a record that does not exist was accepted");
        if (accepted)
        {
            _presentations++;
            _stats.Hit("presented-record");
        }

        ScanLeaks("a presentation output", delta, _disclosed);
    }

    private void DoPresentStatement(PresentStatementOp op)
    {
        var delta = Run($"present s{op.Index} {op.Person}");
        var accepted = delta.Contains("Du visar", StringComparison.Ordinal);
        Expect(accepted == (op.Index <= _heard.Count), "a presentation of a heard statement was refused or one that was not heard was accepted");
        if (accepted)
        {
            _presentations++;
            _stats.Hit("presented-statement");
        }

        ScanLeaks("a presentation output", delta, _disclosed);
    }

    private List<ExpectedRecord> Selected(Selection selection, int mask) => selection switch
    {
        Selection.None => [],
        Selection.All => [.. _records],
        Selection.KeyOnly => [.. _records.Where(r => r.Source == _plan.KeySource)],
        Selection.Route => [.. _records.Where(r => r.Source == _plan.KeySource || r.Source == _plan.PresenceSource)],
        Selection.RouteAndNoteA => [.. _records.Where(r => r.Source == _plan.KeySource || r.Source == _plan.PresenceSource || r.Source == _notes.SourceA)],
        _ => [.. _records.Where((_, i) => (mask >> i % 12 & 1) == 1)],
    };

    private void DoSubmit(SubmitOp op)
    {
        var selected = Selected(op.Select, op.Mask);
        var result = _subject.Execute(new SubmitCase(Rig.NextId(), Rig.World.Token, new Submission([Rig.Person(op.Suspect)], [.. selected.Select(r => Rig.Id(r.Alias))])));
        Expect(result.IsAccepted, "a valid submission was refused");
        var meaning = Rig.Meaning(result);
        Expect(Enum.IsDefined(meaning.Category), "the feedback category is outside the closed set");
        Expect(result.Output is CommandOutput.CaseFeedback && result.Events.Count == 1 && result.Events[0] is DomainEvent.CaseSubmitted submitted && submitted.Category == meaning.Category, "a submission result carries more than the closed category and the notes");

        // The authorised FeedbackMeaning: exactly the authored notes whose pattern the selection met, in note order, and nothing else.
        var expectedNotes = ExpectedNotes(selected);
        Expect(meaning.Notes.All(n => n.Text.ResourcePath is null) && meaning.Notes.Select(n => n.Text.InlineText).SequenceEqual(expectedNotes), $"the feedback notes are not exactly the authorised ones ({string.Join(" | ", meaning.Notes.Select(n => Short(n.Text.InlineText ?? "?")))})");
        ScanLeaks("a submission result", Rig.Exposed(result), expectedNotes);
        _disclosed.AddRange(expectedNotes);

        switch (meaning.Category)
        {
            case FeedbackCategory.CaseSupported:
                Expect(op.Suspect == _plan.Right && selected.Count > 0, "a submission of an incorrect suspect or without records was successful");
                _unlocked = true;
                _everUnlocked = true;
                _stats.Hit("success");
                break;
            case FeedbackCategory.SupportIncomplete:
                _stats.Hit("supplementation");
                break;
            default:
                _stats.Hit("rejected");
                break;
        }

        if (expectedNotes.Count > 0)
        {
            _stats.Hit("notes-met");
        }
    }

    private void DoSubmitInvalid(SubmitInvalidOp op)
    {
        var records = _records.Select(r => Rig.Id(r.Alias)).ToList();
        Submission submission;
        switch (op.Kind)
        {
            case InvalidKind.NoSuspect:
                submission = new Submission([], records);
                break;
            case InvalidKind.TwoSuspects:
                submission = new Submission([Rig.Person(_plan.Right), Rig.Person(_plan.Wrong)], records);
                break;
            default:
                records.Add(Rig.NeverAcquired());
                submission = new Submission([Rig.Person(_plan.Right)], records);
                break;
        }

        var result = _subject.Execute(new SubmitCase(Rig.NextId(), Rig.World.Token, submission));
        Expect(!result.IsAccepted && result.Reason == RejectionReason.InvalidRequest && result.Message?.Text == RejectionMessages.For(RejectionReason.InvalidRequest), "an invalid submission was not refused with the fixed message");
        ScanLeaks("an invalid submission result", Rig.Exposed(result), []);
        _stats.Hit("invalid-submission");
    }

    private void DoSolutionVerb()
    {
        var delta = Run("solution");
        if (_unlocked)
        {
            Expect(delta.Contains("Lösning: " + _spec.SolutionText, StringComparison.Ordinal), "the solution verb did not deliver the solution after a success");
            ScanLeaks("the solution verb", delta, [_spec.SolutionText]);
        }
        else
        {
            Expect(delta.Contains("Lösningen är inte tillgänglig.", StringComparison.Ordinal), "the solution verb did not refuse without a success");
            ScanLeaks("the solution verb", delta, _disclosed);
        }
    }

    private void DoJournalVerb()
    {
        var delta = Run("journal");
        if (_records.Count == 0 && _noteTexts.Count == 0)
        {
            Expect(delta.Contains("Journalen är tom.", StringComparison.Ordinal), "an empty Journal was not reported as empty");
        }

        foreach (var text in _records.Select(r => r.Text).Concat(_noteTexts))
        {
            Expect(delta.Contains(text, StringComparison.Ordinal), $"the journal listing omits '{Short(text)}'");
        }

        ScanLeaks("the journal listing", delta, JournalAuthorised());
    }

    private void DoStatementsVerb()
    {
        var delta = Run("statements");
        if (_heard.Count == 0)
        {
            Expect(delta.Contains("Inga uttalanden har hörts.", StringComparison.Ordinal), "an empty statement list was not reported as empty");
        }

        foreach (var (person, entry) in _heard)
        {
            var reply = _spec.Questions.First(q => q.PersonAlias == person && q.TopicId == entry.Topic).Reply;
            Expect(delta.Contains(reply, StringComparison.Ordinal), $"the statement list omits a delivered statement ('{Short(reply)}')");
        }

        ScanLeaks("the statement list", delta, _disclosed);
    }

    private void DoCapture()
    {
        var state = _subject.Capture();
        Expect(state.Unlocked == _unlocked, "the captured state differs from the model");
        _saves.Add((state, _unlocked));
        _stats.Hit("capture");
    }

    private void DoRestoreSaved(RestoreSavedOp op)
    {
        if (_saves.Count == 0)
        {
            return;
        }

        var (state, model) = _saves[op.Index % _saves.Count];
        _subject.RestoreSaved(state);
        _unlocked = model;
        _stats.Hit(model ? "restore-saved-unlocked" : "restore-saved-locked");
    }

    private void DoRestoreBackup()
    {
        _stats.Hit(_unlocked ? "backup-relocks" : "backup-while-locked");
        _subject.RestoreBackup();
        _unlocked = false;
    }

    private void DoRetry()
    {
        _subject = new Subject(_spec.Name, _fault);
        _catalogue = Catalogue.Build(_subject.Rig);
        _unlocked = false;
        _everUnlocked = false;
        _records.Clear();
        _noteTexts.Clear();
        _heard.Clear();
        _secured.Clear();
        _disclosed.Clear();
        _saves.Clear();
        _presentations = 0;
        _stats.Hit("retry");
    }

    // ==== the checks after every step =============================================================================================================

    private IEnumerable<string> JournalAuthorised() => _records.SelectMany(r => r.Context is null ? [r.Text] : new[] { r.Text, r.Context }).Concat(_noteTexts);

    private void AfterEach()
    {
        // 1. The solution gate (R32.2, R32.3, R32.4, R32.5, R47.5).
        var reveal = _subject.ViewSolution();
        if (_unlocked)
        {
            Expect(reveal is not null && reveal.Text == _spec.SolutionText, "the solution is not exactly the solution of the active Mystery although a success exists in the current state");
            ScanLeaks("the solution view", Rig.Exposed(reveal), [_spec.SolutionText]);
            _stats.Hit("solution-available");
        }
        else
        {
            Expect(reveal is null, "the solution is available although no success exists in the current state");
            if (_everUnlocked)
            {
                _stats.Hit("solution-denied-after-unlock");
            }
        }

        Expect(Rig.World.Solution.Capture().Unlocked == _unlocked, "the unlock state of the store differs from the model");

        // 2. The Journal: every acquired record and note is there, exactly, in order (no suppression), and it holds nothing else.
        var journal = _subject.Journal();
        Expect(journal.Records.Count == _records.Count, $"the Journal holds {journal.Records.Count} records, the Player acquired {_records.Count}");
        for (var i = 0; i < _records.Count; i++)
        {
            var expected = _records[i];
            var entry = journal.Records[i];
            var area = expected.AreaId is null ? null : AuthoredId.Parse(expected.AreaId).Value;
            Expect(
                entry.Id.Equals(Rig.Id(expected.Alias))
                && entry.Method == expected.Method
                && entry.Text == expected.Text
                && entry.ContextText == expected.Context
                && Equals(entry.OriginalSource, expected.Source is null ? null : Rig.SourceId(expected.Source))
                && Equals(entry.Area?.Id, area)
                && (expected.ArchiveAlias is null ? entry.ArchiveEntry is null : entry.ArchiveEntry is not null && entry.ArchiveEntry.Equals(ArchiveEntryId.Authored(AuthoredId.Parse(File(expected.ArchiveAlias).Id).Value))),
                $"the Journal entry {expected.Alias} is not the record that was acquired");
        }

        Expect(journal.Notes.Select(n => n.Text).SequenceEqual(_noteTexts), "the Journal notes are not the notes that the Player wrote");
        ScanLeaks("the Journal", Rig.Exposed(journal), JournalAuthorised());

        // 3. The statements: exactly the statements that disclosing entries delivered, each as authored, and known to the Player (no suppression, no invention).
        var log = Rig.World.Statements.Entries;
        Expect(log.Count == _heard.Count, $"the statement log holds {log.Count} statements, the interviews delivered {_heard.Count}");
        for (var i = 0; i < _heard.Count; i++)
        {
            var (person, entry) = _heard[i];
            var statement = log[i];
            Expect(
                statement.Speaker.Target.Equals(Rig.Person(person))
                && statement.AssertionMode == entry.Mode
                && entry.Asserts.SequenceEqual(statement.Content)
                && Rig.World.KnownStatements.Knows(statement.Id),
                "a delivered statement is not as authored");
        }

        // 4. Presentations record only the act.
        Expect(Rig.World.Investigation.Presentations.Count == _presentations, "a presentation was recorded or lost wrongly");
    }
}
