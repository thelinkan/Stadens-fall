using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Investigation;

namespace StadensFall.Application.Commands;

/// <summary>
/// What a session needs to evaluate a submission (task 2.28): the evaluator, the scenario rules of the active Mystery (built from locked protected content) and the locked
/// store of that Mystery's solution. A session without it rejects <see cref="SubmitCase"/> as not available. The three belong to the active case only, so a submission can
/// never be evaluated against another case's rules, and the store can never hold a future Mystery's solution (R32.5).
/// </summary>
public sealed record CaseEvaluationAccess(ICaseEvaluator Evaluator, ScenarioRules Rules, SolutionStore Store);

/// <summary>
/// Submits a suspect with selected supporting records to the prosecutor (R31.1). The Player selects acquired records, not information items, and the evaluator reads only those
/// records (R31.9). A submission with zero or several suspects, a suspect that is not a person, or a record that was not acquired is an invalid request: it changes no state
/// and the evaluator is not called (OD-09 decision 9). Any other submission is evaluated. A rejection and a request for supplementation are not terminal, and a resubmission is
/// evaluated on its own selection only (R31.10).
/// </summary>
public sealed record SubmitCase(CommandId Id, SessionToken Session, Submission Submission) : ICommand;

internal sealed class SubmitCaseHandler : ICommandHandler<SubmitCase>
{
    public CommandResult Handle(SubmitCase command, ISessionMutator session)
    {
        if (session.CaseEvaluation is not { } evaluation)
        {
            session.Reject(command.Id, nameof(SubmitCase), "The session has no case evaluation.");
            return CommandResult.Rejected(RejectionReason.NotAvailable);
        }

        if (command.Submission is not { } submission)
        {
            session.Reject(command.Id, nameof(SubmitCase), "No submission.");
            return CommandResult.Rejected(RejectionReason.InvalidRequest);
        }

        // Every rule is checked before anything is evaluated or changed, so an invalid submission leaves the case untouched (R16.3).
        if (submission.SuspectIds.Count != 1 || submission.SuspectIds[0] is not { Kind: EntityKind.Person })
        {
            session.Reject(command.Id, nameof(SubmitCase), "A submission names exactly one suspect and the suspect is a person.");
            return CommandResult.Rejected(RejectionReason.InvalidRequest);
        }

        var records = new List<AcquiredRecord>();
        foreach (var id in submission.SupportingRecords.Where(r => r is not null).Distinct())
        {
            if (session.Investigation.FindRecord(id) is not { } record)
            {
                session.Reject(command.Id, nameof(SubmitCase), "A selected record was not acquired.");
                return CommandResult.Rejected(RejectionReason.InvalidRequest);
            }

            records.Add(record);
        }

        if (submission.SupportingRecords.Any(r => r is null))
        {
            session.Reject(command.Id, nameof(SubmitCase), "A selected record is missing.");
            return CommandResult.Rejected(RejectionReason.InvalidRequest);
        }

        var evaluated = new Submission(submission.SuspectIds, [.. records.Select(r => r.Id)]);
        var outcome = evaluation.Evaluator.Evaluate(evaluated, records, evaluation.Rules);

        // The only mutation: a successful outcome unlocks the solution for voluntary viewing. It is never shown automatically (R32.3).
        evaluation.Store.UnlockFor(outcome);
        return CommandResult.Accepted([new DomainEvent.CaseSubmitted(outcome.Feedback.Category)], new CommandOutput.CaseFeedback(outcome.Feedback));
    }
}
