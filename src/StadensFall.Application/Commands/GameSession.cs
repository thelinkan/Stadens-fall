using StadensFall.Application.Queries;
using StadensFall.Core.Archive;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;

namespace StadensFall.Application.Commands;

/// <summary>
/// One game session and its single serialised mutation path (R16.6, design D2 and section 5). Every command passes through
/// <see cref="Execute{TCommand}"/>, which runs one command at a time, checks the session token, and gives the handler an <see cref="ISessionMutator"/>
/// that is valid only for that call. Queries run under the same gate and return read-only projections. A command from another session (stale) is
/// rejected without a handler running. A rejected command leaves state unchanged (R16.3): handlers check every rule before they mutate.
/// </summary>
public sealed class GameSession
{
    private readonly object _gate = new();
    private readonly SessionToken _token;
    private readonly IWorldClock _clock;
    private readonly InvestigationState _investigation;
    private readonly StatementLog _statements;
    private readonly IGeneratedIdSource _ids;
    private readonly ICommandDiagnostics _diagnostics;
    private readonly PlayerKnownStatements _known;
    private readonly ArchiveAccess? _archive;
    private readonly Dictionary<Type, object> _handlers = new()
    {
        [typeof(InspectSource)] = new InspectSourceHandler(),
        [typeof(Acquire)] = new AcquireHandler(),
        [typeof(AddNote)] = new AddNoteHandler(),
        [typeof(EditNote)] = new EditNoteHandler(),
        [typeof(DeleteNote)] = new DeleteNoteHandler(),
        [typeof(PresentRecord)] = new PresentRecordHandler(),
        [typeof(PresentStatement)] = new PresentStatementHandler(),
        [typeof(AcquireArchiveRecord)] = new AcquireArchiveRecordHandler(),
        [typeof(SubmitCase)] = new SubmitCaseHandler(),
        [typeof(CommitInterviewTurn)] = new CommitInterviewTurnHandler(),
    };
    private readonly CaseEvaluationAccess? _caseEvaluation;
    private readonly AuthoredNarrativeAccess? _narratives;
    private readonly InterviewState? _interviews;
    private readonly IAnswerValidator _answerValidator;
    private readonly IStatedCertaintySource _statedCertainty;

    private bool _executing;

    public GameSession(
        SessionToken token,
        IWorldClock clock,
        InvestigationState investigation,
        StatementLog statements,
        IGeneratedIdSource ids,
        ICommandDiagnostics? diagnostics = null,
        PlayerKnownStatements? knownStatements = null,
        ArchiveAccess? archive = null,
        CaseEvaluationAccess? caseEvaluation = null,
        AuthoredNarrativeAccess? authoredNarratives = null,
        InterviewState? interviews = null,
        IAnswerValidator? answerValidator = null,
        IStatedCertaintySource? statedCertainty = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(investigation);
        ArgumentNullException.ThrowIfNull(statements);
        ArgumentNullException.ThrowIfNull(ids);
        _token = token;
        _clock = clock;
        _investigation = investigation;
        _statements = statements;
        _ids = ids;
        _diagnostics = diagnostics ?? NullCommandDiagnostics.Instance;
        _known = knownStatements ?? new PlayerKnownStatements();
        _archive = archive;
        _caseEvaluation = caseEvaluation;
        _narratives = authoredNarratives;
        _interviews = interviews;
        _answerValidator = answerValidator ?? SemanticValidator.Default;
        _statedCertainty = statedCertainty ?? AuthoredStatedCertainty.Instance;
    }

    public SessionToken Token => _token;

    public CommandResult Execute<TCommand>(TCommand command)
        where TCommand : ICommand
    {
        ArgumentNullException.ThrowIfNull(command);
        lock (_gate)
        {
            if (_executing)
            {
                throw new InvalidOperationException("A command handler must not start another command. There is one serialised mutation path.");
            }

            if (command.Session != _token)
            {
                _diagnostics.Rejected(command.Id, typeof(TCommand).Name, "The command belongs to another session.");
                return CommandResult.Rejected(RejectionReason.StaleSession);
            }

            if (!_handlers.TryGetValue(typeof(TCommand), out var handler))
            {
                throw new InvalidOperationException($"No handler is registered for {typeof(TCommand).Name}.");
            }

            _executing = true;
            try
            {
                return ((ICommandHandler<TCommand>)handler).Handle(command, new Mutator(this));
            }
            finally
            {
                _executing = false;
            }
        }
    }

    /// <summary>The Journal as the viewer may see it (R16.4, R27.1). Only the Player sees the Journal at this milestone.</summary>
    public JournalView Journal(ViewerContext viewer)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        lock (_gate)
        {
            return JournalProjection.Build(viewer, _investigation);
        }
    }

    /// <summary>The transcript of the interviews with one person as the viewer may see it (task 3.10, R42.1, R42.2, R42.4). Only the Player sees it at this milestone.</summary>
    public TranscriptView Transcript(ViewerContext viewer, Reference<PersonKind> interviewee)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        ArgumentNullException.ThrowIfNull(interviewee);
        lock (_gate)
        {
            return TranscriptProjection.Build(viewer, interviewee, _interviews?.Transcripts);
        }
    }

    /// <summary>
    /// The conclusion of the case for voluntary viewing: available only after a successful submission, otherwise null in every state (a rejected or supplemented
    /// submission, no submission, and after the Case_Start_Backup was restored). It is never part of a command result or of the Journal (R32.3, R32.4, R32.6).
    /// </summary>
    public SolutionReveal? ViewSolution()
    {
        lock (_gate)
        {
            return _caseEvaluation?.Store.Reveal();
        }
    }

    private sealed class Mutator(GameSession owner) : ISessionMutator
    {
        public WorldInstant Now => owner._clock.Now;

        public CaseEvaluationAccess? CaseEvaluation => owner._caseEvaluation;

        public InvestigationState Investigation => owner._investigation;

        public Statement? FindPresentableStatement(StatementId id) => owner._known.Knows(id) ? owner._statements.Find(id) : null;

        public ArchiveDocument? OpenArchiveDocument(CommandId command, string commandName, ArchiveEntryId id)
        {
            try
            {
                return owner._archive?.Open(id, owner._clock.Now);
            }
            catch (LockedArchiveContentMissingException missing)
            {
                // Never substituted and never an empty answer: the player-facing result is the common NotAvailable, the cause goes to the developer log only.
                owner._diagnostics.Rejected(
                    command,
                    commandName,
                    "Locked archive content is missing, so the archive is not opened and nothing is substituted: " + string.Join(", ", missing.Missing.Select(m => $"{m.Entry}@{m.Digest}")));
                return null;
            }
        }

        public AuthoredNarrativeAccess? AuthoredNarratives => owner._narratives;

        public InterviewState? Interviews => owner._interviews;

        public IAnswerValidator AnswerValidator => owner._answerValidator;

        public IStatedCertaintySource StatedCertainty => owner._statedCertainty;

        public Statement? FindRecordedStatement(PniEntryId entry) => owner._statements.Entries.FirstOrDefault(s => entry.Equals(s.PermittedBy));

        public Statement? FindSupersedable(PniEntryId replaced) =>
            owner._statements.Entries.LastOrDefault(s => s.Kind == StatementKind.Assertion && replaced.Equals(s.PermittedBy) && owner._statements.SupersededBy(s.Id) is null);

        public StatementAppendOutcome RecordHeardStatement(Statement statement)
        {
            var outcome = owner._statements.Append(statement);
            if (outcome == StatementAppendOutcome.Appended)
            {
                owner._known.Learn(statement.Id);
            }

            return outcome;
        }

        public StatementId NewStatementId() => new(Core.Identity.EntityIdentity.From(owner._ids.Next()));

        public RecordId NewRecordId() => new(Core.Identity.EntityIdentity.From(owner._ids.Next()));

        public NoteId NewNoteId() => new(Core.Identity.EntityIdentity.From(owner._ids.Next()));

        public void Reject(CommandId command, string commandName, string detail) => owner._diagnostics.Rejected(command, commandName, detail);
    }
}
