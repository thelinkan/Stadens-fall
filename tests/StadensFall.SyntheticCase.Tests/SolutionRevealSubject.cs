using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Investigation;
using StadensFall.SyntheticCase;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// The faults that the teeth of Property 12 inject (task 2.33). Every one of them lives in this test project: the production code is not changed. A fault is either a decorator over
/// a seam that already exists (the <see cref="ICaseEvaluator"/> of a <see cref="CaseEvaluationAccess"/>), or a projection-level fault injector that post-processes what a player-facing
/// query or command returns, or an adapter over the one operation that no production layer exposes yet (the restore of the solution store, which belongs to tasks 4.2, 4.4 and 4.7).
/// </summary>
internal enum Fault
{
    None,

    /// <summary>The evaluator unlocks the store on a request for supplementation (clause: a rejected or supplemented submission never unlocks).</summary>
    UnlockOnSupplementation,

    /// <summary>Restoring the Case_Start_Backup leaves the store as it was (clause: R32.4, R47.5).</summary>
    NoRelockOnBackupRestore,

    /// <summary>Restoring a captured state is ignored (clause: a loaded save returns the state it captured).</summary>
    CapturedRestoreIgnored,

    /// <summary>The feedback of a successful submission carries the solution text (clause: R32.3, never automatic).</summary>
    LeakSolutionInFeedback,

    /// <summary>The Journal carries the solution text once the store is unlocked (clause: R32.3).</summary>
    LeakSolutionInJournal,

    /// <summary>The feedback of a submission that is not successful names a hidden evidence item (clause: no protected-truth item outside the authorised set).</summary>
    LeakHiddenItemInRejection,

    /// <summary>The Journal drops its first record (clause: the guard never removes an acquired record).</summary>
    SuppressJournalRecord,

    /// <summary>The feedback of a submission drops its authored notes (clause: the guard never removes an authorised FeedbackMeaning).</summary>
    SuppressFeedbackNote,

    /// <summary>The statements view drops its last statement (clause: the guard never removes delivered testimony).</summary>
    SuppressStatement,

    /// <summary>The solution view appends the solution of another Mystery (clause: R32.5, no future or other Mystery content).</summary>
    OtherMysterySolution,

    /// <summary>The Journal carries text of another Mystery (clause: R32.5).</summary>
    OtherMysteryJournal,
}

/// <summary>
/// One run's access to the system under test: a real <see cref="Rig"/> (the real pipeline, <see cref="GameSession"/>, evaluator and <see cref="SolutionStore"/>) and, for the teeth, one
/// <see cref="Fault"/> applied at the seam it names. With <see cref="Fault.None"/> every call is forwarded unchanged.
/// </summary>
internal sealed class Subject
{
    private const string CareerHex = "0123456789abcdef0123456789abcdef";

    private readonly Fault _fault;
    private readonly SyntheticSpec _other;

    public Subject(string name, Fault fault)
    {
        _fault = fault;
        Rig = new Rig(name);
        _other = SyntheticSpecs.All.Single(s => s.Name != name);
        Session = fault == Fault.UnlockOnSupplementation ? UnlockingSession(Rig.World) : Rig.Session;
    }

    public Rig Rig { get; }

    /// <summary>The session that receives inspections and submissions. It is the real session of the rig, except for the evaluator fault, which needs its own evaluator.</summary>
    public GameSession Session { get; }

    public CommandResult Execute<TCommand>(TCommand command)
        where TCommand : ICommand => Faulty(Session.Execute(command));

    /// <summary>One harness line (the Swedish text of the harness is a player-facing projection). Returns what the line wrote.</summary>
    public string Run(string line)
    {
        var delta = Rig.Harness.Execute(line);
        if (_fault == Fault.SuppressStatement && line == "statements")
        {
            var lines = delta.Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
            if (lines.Count > 1)
            {
                lines.RemoveAt(lines.Count - 1);
            }

            return string.Join("\n", lines) + "\n";
        }

        return delta;
    }

    public JournalView Journal()
    {
        var view = Rig.Session.Journal(new ViewerContext.Player());
        return _fault switch
        {
            Fault.SuppressJournalRecord when view.Records.Count > 0 => new JournalView([.. view.Records.Skip(1)], view.Notes),
            Fault.LeakSolutionInJournal when Rig.World.Solution.IsUnlocked => new JournalView(view.Records, [.. view.Notes, ExtraNote(Rig.Spec.SolutionText)]),
            Fault.OtherMysteryJournal => new JournalView(view.Records, [.. view.Notes, ExtraNote(_other.Sources[0].Text)]),
            _ => view,
        };
    }

    public SolutionReveal? ViewSolution()
    {
        var reveal = Rig.Session.ViewSolution();
        return _fault == Fault.OtherMysterySolution && reveal is not null ? new SolutionReveal(reveal.Text + " " + _other.SolutionText) : reveal;
    }

    public SolutionStoreState Capture() => Rig.World.Solution.Capture();

    public void RestoreSaved(SolutionStoreState state)
    {
        if (_fault != Fault.CapturedRestoreIgnored)
        {
            Rig.World.Solution.Restore(state);
        }
    }

    public void RestoreBackup()
    {
        if (_fault != Fault.NoRelockOnBackupRestore)
        {
            Rig.World.Solution.RestoreCaseStartBackup();
        }
    }

    private CommandResult Faulty(CommandResult result)
    {
        if (result.Output is not CommandOutput.CaseFeedback feedback)
        {
            return result;
        }

        var meaning = feedback.Meaning;
        var notes = meaning.Notes;
        switch (_fault)
        {
            case Fault.LeakSolutionInFeedback when meaning.Category == FeedbackCategory.CaseSupported:
                notes = [.. notes, new FeedbackNoteText(new NoteTextRef(Rig.Spec.SolutionText, null))];
                break;
            case Fault.LeakHiddenItemInRejection when meaning.Category != FeedbackCategory.CaseSupported:
                notes = [.. notes, new FeedbackNoteText(new NoteTextRef("Saknas: " + Rig.World.Rules.Items[0].Id.Id.Value, null))];
                break;
            case Fault.SuppressFeedbackNote when notes.Count > 0:
                notes = [];
                break;
            default:
                return result;
        }

        return CommandResult.Accepted(result.Events, new CommandOutput.CaseFeedback(new FeedbackMeaning(meaning.Category, notes)));
    }

    private static JournalNoteEntry ExtraNote(string text) =>
        new(new NoteId(EntityIdentity.From(new GeneratedId(CareerId.Parse(CareerHex).Value, 9_998))), text, []);

    /// <summary>A second session over the same state of the rig, whose evaluator unlocks the store when the real evaluator asks for supplementation.</summary>
    private static GameSession UnlockingSession(SyntheticWorld world) =>
        new(
            world.Token,
            world.Clock,
            world.Investigation,
            world.Statements,
            world.Ids,
            knownStatements: world.KnownStatements,
            archive: new ArchiveAccess(world.Archive, world.Lock, () => world.Timeline, () => world.Permissions),
            caseEvaluation: new CaseEvaluationAccess(new UnlockingEvaluator(world.Solution), world.Rules, world.Solution));

    private sealed class UnlockingEvaluator(SolutionStore store) : ICaseEvaluator
    {
        public EvaluationOutcome Evaluate(Submission submission, IReadOnlyList<AcquiredRecord> submittedRecords, ScenarioRules rules)
        {
            var outcome = new CaseEvaluator().Evaluate(submission, submittedRecords, rules);
            if (outcome.Kind == OutcomeKind.SupplementationRequested)
            {
                store.UnlockFor(new EvaluationOutcome(OutcomeKind.Successful, outcome.Feedback));
            }

            return outcome;
        }
    }
}
