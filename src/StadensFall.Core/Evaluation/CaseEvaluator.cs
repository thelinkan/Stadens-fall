using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;

namespace StadensFall.Core.Evaluation;

/// <summary>
/// What the Player submits to the prosecutor (design section 8, R31.1): the suspects and the selected supporting records, by identifier only. It carries no record content,
/// so a submission can never smuggle in material that was not acquired. The suspect list is a list for a later policy on several culpable persons (OD-28, R31.8). Under
/// the current single-perpetrator policy exactly one suspect is valid. Anything else is an invalid command and never reaches the evaluator (OD-09 decision 9).
/// </summary>
public sealed record Submission
{
    public Submission(IReadOnlyList<EntityId> suspectIds, IReadOnlyList<RecordId> supportingRecords)
    {
        ArgumentNullException.ThrowIfNull(suspectIds);
        ArgumentNullException.ThrowIfNull(supportingRecords);

        // Copies, so that a later change of the caller's lists cannot change what was submitted (M01 post-gate review, 2026-12-30).
        SuspectIds = ImmutableArray.CreateRange(suspectIds);
        SupportingRecords = ImmutableArray.CreateRange(supportingRecords);
    }

    public IReadOnlyList<EntityId> SuspectIds { get; }

    public IReadOnlyList<RecordId> SupportingRecords { get; }

    /// <summary>Value equality over the suspects and the records in order (the lists are copies, so reference equality would no longer hold for equal submissions).</summary>
    public bool Equals(Submission? other) => other is not null && SuspectIds.SequenceEqual(other.SuspectIds) && SupportingRecords.SequenceEqual(other.SupportingRecords);

    public override int GetHashCode() => SupportingRecords.Aggregate(SuspectIds.Aggregate(0, (hash, s) => HashCode.Combine(hash, s)), (hash, r) => HashCode.Combine(hash, r));
}

/// <summary>
/// The outcomes of the evidence evaluator for a valid submission (OD-09 decision 9). The values are ordered by strength for tests (Property 38):
/// <c>Successful &gt; SupplementationRequested &gt; Rejected</c>. <c>Continue</c> is not an evaluator result, and closing or failing a case at its deadline belongs to the case
/// lifecycle (R33, a later task), never to <see cref="ICaseEvaluator.Evaluate"/>.
/// </summary>
public enum OutcomeKind
{
    Rejected = 0,
    SupplementationRequested = 1,
    Successful = 2,
}

/// <summary>
/// The closed qualitative categories of feedback (OD-09 decision 11). They are identical for a correct and an incorrect suspect: a rejection says the same whichever suspect
/// was submitted, and a request for supplementation never confirms that the suspect is right. Only <see cref="CaseSupported"/> follows from the evaluation being successful.
/// </summary>
public enum FeedbackCategory
{
    NoCaseEstablished,
    SupportIncomplete,
    CaseSupported,
}

/// <summary>An authored feedback note that was met by the submission. Only the authorised text reference is carried, never a rule, combination or requirement identifier.</summary>
public sealed record FeedbackNoteText(NoteTextRef Text);

/// <summary>
/// The only text-bearing output of the evaluator (R31.7): a closed category and the authored notes whose pattern the submitted items met. A language model may phrase it and
/// never evaluates. It names no perpetrator, no correctness, no undiscovered evidence, no hidden combination, no missing-clue location, no strength level and no score.
/// </summary>
public sealed record FeedbackMeaning(FeedbackCategory Category, IReadOnlyList<FeedbackNoteText> Notes)
{
    /// <summary>The authored notes that were met, as a copy (a later change of the caller's list cannot change the meaning).</summary>
    public IReadOnlyList<FeedbackNoteText> Notes { get; } = ImmutableArray.CreateRange(Notes);

    /// <summary>Value equality including the notes in order, so that two evaluations of one submission can be compared.</summary>
    public bool Equals(FeedbackMeaning? other) => other is not null && Category == other.Category && Notes.SequenceEqual(other.Notes);

    public override int GetHashCode() => Notes.Aggregate(Category.GetHashCode(), (hash, note) => HashCode.Combine(hash, note));
}

/// <summary>The result of evaluating one valid submission.</summary>
public sealed record EvaluationOutcome(OutcomeKind Kind, FeedbackMeaning Feedback);

/// <summary>The Case_Evaluator: a scenario-rule component. It is not a language model and it receives only the submission (C-17).</summary>
public interface ICaseEvaluator
{
    /// <summary>
    /// Evaluates only the submitted suspect and the selected records (R31.1, R31.9). <paramref name="submittedRecords"/> are exactly the records that
    /// <paramref name="submission"/> selects, so no other acquired record can strengthen or weaken the result. The submission is valid: one suspect (the command boundary rejects
    /// anything else without calling this method).
    /// </summary>
    EvaluationOutcome Evaluate(Submission submission, IReadOnlyList<AcquiredRecord> submittedRecords, ScenarioRules rules);
}

/// <summary>
/// The scenario-rule evaluator of OD-09 (design section 8, contracts 3.12). Deterministic and independent of the order of records, items and rules, and the outcome is
/// <b>non-positive</b> with respect to counter-evidence by construction:
/// <list type="number">
/// <item>Support is computed from <c>supports</c> relations only, over the distinct items that the submitted records contain. Contradicting and qualifying relations are never inputs to it.</item>
/// <item>Counter-evidence rules are then applied as a <b>set of restrictions</b>: a rule is triggered or not by the set of submitted items, applies once however many items or
/// copies trigger it, and only removes (a combination, the support of one requirement above <c>indication</c>, the possibility to succeed). No effect adds or raises anything.</item>
/// <item>The outcome is a monotone function of which combinations are satisfied, the suspect and the defeat flag.</item>
/// </list>
/// Nothing is counted: not items, not records, not sources, and nothing is shown as a score. A requirement is satisfied by one contained item at the required strength.
/// Corroboration is only the authored <c>independent_of</c> relation over root origins.
/// </summary>
public sealed class CaseEvaluator : ICaseEvaluator
{
    public EvaluationOutcome Evaluate(Submission submission, IReadOnlyList<AcquiredRecord> submittedRecords, ScenarioRules rules)
    {
        ArgumentNullException.ThrowIfNull(submission);
        ArgumentNullException.ThrowIfNull(submittedRecords);
        ArgumentNullException.ThrowIfNull(rules);
        if (submission.SuspectIds.Count != 1 || submission.SuspectIds[0] is null)
        {
            throw new ArgumentException("A submission with zero or several suspects is invalid and is rejected before evaluation (OD-09 decision 9).", nameof(submission));
        }

        var selected = submission.SupportingRecords.ToHashSet();
        if (submittedRecords.Any(r => r is null || !selected.Contains(r.Id)) || selected.Any(id => submittedRecords.All(r => !r.Id.Equals(id))))
        {
            throw new ArgumentException("The records to evaluate must be exactly the records that the submission selects (C-17).", nameof(submittedRecords));
        }

        var suspect = submission.SuspectIds[0];
        var items = rules.ItemsContainedIn(submittedRecords);

        // Counter-evidence: a set of restrictions from the triggered rules.
        var removed = new HashSet<string>(StringComparer.Ordinal);
        var lowered = new HashSet<(string Combination, string Requirement)>();
        var defeated = false;
        foreach (var rule in rules.CounterEvidence)
        {
            if ((rule.AppliesTo is not null && !rule.AppliesTo.Contains(suspect)) || !Triggered(rule.Trigger, items))
            {
                continue;
            }

            switch (rule.Target)
            {
                case SubmissionTarget:
                    defeated = true;
                    break;
                case CombinationsTarget combinations:
                    removed.UnionWith(combinations.Combinations);
                    break;
                case RequirementTarget requirement:
                    lowered.Add((requirement.Combination, requirement.Requirement));
                    break;
            }
        }

        bool Satisfied(EvidenceCombination combination) => !removed.Contains(combination.Id) && CanAssign(combination, items, rules, lowered);

        var kind = OutcomeKind.Rejected;
        if (suspect.Equals(rules.Suspect) && !defeated && rules.Combinations.Any(Satisfied))
        {
            kind = OutcomeKind.Successful;
        }
        else if (rules.Supplementation.Any(c => (c.Suspects is null || c.Suspects.Contains(suspect)) && Satisfied(c)))
        {
            kind = OutcomeKind.SupplementationRequested;
        }

        return new EvaluationOutcome(kind, new FeedbackMeaning(CategoryOf(kind), Notes(rules, items)));
    }

    /// <summary>
    /// True when some choice among all authored items satisfies the combination, ignoring counter-evidence (contracts 3.12 check 7, attainability). For the content validator.
    /// It reads only authored items and answers nothing about any submission.
    /// </summary>
    public static bool CanBeSatisfied(EvidenceCombination combination, ScenarioRules rules)
    {
        ArgumentNullException.ThrowIfNull(combination);
        ArgumentNullException.ThrowIfNull(rules);
        return CanAssign(combination, rules.Items, rules, []);
    }

    /// <summary>True when some authored item would trigger the rule (contracts 3.12 check 9: a rule that no item can trigger is dead). For the content validator.</summary>
    public static bool CanBeTriggered(CounterEvidenceRule rule, ScenarioRules rules)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(rules);
        return Triggered(rule.Trigger, rules.Items);
    }

    private static FeedbackCategory CategoryOf(OutcomeKind kind) => kind switch
    {
        OutcomeKind.Successful => FeedbackCategory.CaseSupported,
        OutcomeKind.SupplementationRequested => FeedbackCategory.SupportIncomplete,
        _ => FeedbackCategory.NoCaseEstablished,
    };

    private static ImmutableArray<FeedbackNoteText> Notes(ScenarioRules rules, IReadOnlyList<EvidenceItem> items) =>
        [.. rules.FeedbackNotes.Where(n => Matches(n.When, items)).Select(n => new FeedbackNoteText(n.Text))];

    private static bool Matches(PropositionPattern pattern, EvidenceItem item) =>
        item.Relations.Any(r =>
            r.Proposition.Equals(pattern.Proposition) && r.Polarity == pattern.Polarity && (pattern.MinStrength is not { } min || r.Strength >= min));

    private static bool Matches(PropositionPattern pattern, IReadOnlyList<EvidenceItem> items) => items.Any(i => Matches(pattern, i));

    private static bool Matches(OriginPattern pattern, EvidenceItem item) =>
        item.Origin.Equals(pattern.Origin)
        && item.Relations.Any(r => r.Polarity == pattern.Polarity && (pattern.Proposition is null || r.Proposition.Equals(pattern.Proposition)));

    /// <summary>
    /// A trigger is met when <b>one and the same</b> evidence item satisfies every pattern the trigger names (Owner decision 4 of 2026-12-30). Two unrelated items that each meet
    /// one of the patterns never activate it together. A rule that needs several distinct items would need an explicit representation, which does not exist.
    /// </summary>
    private static bool Triggered(CounterTrigger trigger, IReadOnlyList<EvidenceItem> items) =>
        items.Any(i => (trigger.Proposition is null || Matches(trigger.Proposition, i)) && (trigger.Origin is null || Matches(trigger.Origin, i)));

    /// <summary>
    /// True when an assignment of contained items to the requirements exists that satisfies every requirement and every <c>independent_of</c> pair. A bounded backtracking
    /// search (at most <see cref="ScenarioRules.MaxRequirementsPerCombination"/> requirements). Only existence matters, so the result does not depend on the order of the
    /// search. One item may serve several requirements unless an <c>independent_of</c> pair separates them (an item is not independent of itself).
    /// </summary>
    private static bool CanAssign(
        EvidenceCombination combination,
        IReadOnlyList<EvidenceItem> items,
        ScenarioRules rules,
        HashSet<(string Combination, string Requirement)> lowered)
    {
        var requirements = combination.Requires;
        var candidates = new List<EvidenceItem>[requirements.Length];
        for (var i = 0; i < requirements.Length; i++)
        {
            var requirement = requirements[i];

            // A lowered requirement (weaken, target requirement) only accepts support at indication level: a requirement for strong support is then not met.
            var effectiveMax = lowered.Contains((combination.Id, requirement.Id)) ? EvidenceStrength.Indication : EvidenceStrength.Strong;
            if (requirement.MinStrength > effectiveMax)
            {
                return false;
            }

            candidates[i] = [.. items.Where(item => item.Relations.Any(r =>
                r.Polarity == RelationKind.Supports && r.Proposition.Equals(requirement.Proposition) && r.Strength >= requirement.MinStrength))];
            if (candidates[i].Count == 0)
            {
                return false;
            }
        }

        // The pairs that must be independent, in both directions.
        var pairs = new List<(int, int)>();
        for (var i = 0; i < requirements.Length; i++)
        {
            foreach (var other in requirements[i].IndependentOf)
            {
                var j = requirements.ToList().FindIndex(r => r.Id == other);
                pairs.Add((i, j));
            }
        }

        var chosen = new EvidenceItem?[requirements.Length];

        bool Search(int index)
        {
            if (index == requirements.Length)
            {
                return true;
            }

            foreach (var item in candidates[index])
            {
                chosen[index] = item;
                var consistent = pairs
                    .Where(p => (p.Item1 == index && p.Item2 < index) || (p.Item2 == index && p.Item1 < index) || (p.Item1 == index && p.Item2 == index))
                    .All(p => chosen[p.Item1] is { } a && chosen[p.Item2] is { } b && rules.AreIndependent(a, b));
                if (consistent && Search(index + 1))
                {
                    return true;
                }
            }

            chosen[index] = null;
            return false;
        }

        return Search(0);
    }
}
