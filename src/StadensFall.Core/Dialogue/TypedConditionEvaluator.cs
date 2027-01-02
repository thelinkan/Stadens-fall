using System.Collections.Immutable;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;

namespace StadensFall.Core.Dialogue;

/// <summary>
/// Evaluates the typed <see cref="DisclosureCondition"/> of an entry against what has ACTUALLY happened to THIS person (task 3.12, Owner decision 2027-01-01, contracts 3.13). It reads only:
/// the presentations of acquired records and of statements to the person of the entry (<see cref="InvestigationState.Presentations"/>, the presentations of the active Case's own investigation state),
/// the records as they were preserved (<see cref="AcquiredRecord"/>: provenance and the capture coverage fixed at acquisition), the authorised events that occurred
/// (<see cref="IntervieweeHoldings.OccurredEvents"/>) and the statements the person made (<see cref="IntervieweeHoldings.Statements"/>).
/// <para>
/// <b>What can never satisfy a condition.</b> A record that was acquired but not presented. A presentation to another person. A Player claim, a personal note, a quotation in free text, the
/// prosecutor's evidence evaluation (this type has no access to <c>ScenarioRules</c>), the number of records or presentations, and the mood, trust or cooperation of the person (no such input
/// exists here). Presenting the same record, source or statement again changes nothing: a condition is either satisfied or not.
/// </para>
/// <para>
/// <b>Three values.</b> The connectives follow the strong Kleene logic: <c>all</c> is not satisfied as soon as one operand is not satisfied, and is unevaluable if no operand is not
/// satisfied and one is unevaluable. <c>any</c> is satisfied as soon as one operand is, and is unevaluable if none is satisfied and one is unevaluable. An <see cref="DisclosureCondition.Unevaluable"/>
/// leaf, or an entry of another person, is unevaluable, so it never grants a disclosure (the fail-closed rule of <see cref="ConditionOutcome"/>). It changes nothing.
/// </para>
/// </summary>
public sealed class TypedConditionEvaluator(IntervieweeHoldings holdings, InvestigationState investigation) : IDisclosureConditionEvaluator
{
    public ConditionOutcome Evaluate(PniEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Condition is null)
        {
            return ConditionOutcome.Satisfied;
        }

        // The condition is about what happened to the person of the entry. An entry of somebody else is not this person's condition.
        return entry.Person.Equals(holdings.Person) ? Evaluate(entry.Condition) : ConditionOutcome.Unevaluable;
    }

    /// <summary>
    /// True when an acquired record satisfies the evidence named by the condition: it was made from that origin and it PRESERVES the named part, judged only by the coverage that the record fixed
    /// when it was acquired (<see cref="RecordPayload.PreservedAreas"/>). With no area the condition names the whole capture, and only a whole capture (no captured area) satisfies it, so a
    /// capture of one page never stands in for the book. With an area, the record satisfies it only if that area is among the areas it preserved: a capture of exactly that area, or a whole capture
    /// that preserved it. Text is never compared, so identical text in another area satisfies nothing, and the current source is never read, so an area added to or removed from the source later
    /// changes nothing. A record without recorded coverage fails closed. Provenance alone never satisfies.
    /// </summary>
    public static bool Satisfies(AcquiredRecord record, DisclosureCondition.PresentedEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(evidence);
        if (!evidence.Origin.IsOriginOf(record))
        {
            return false;
        }

        return evidence.Area is null ? record.Payload.Area is null : record.Payload.PreservedAreas.Contains(evidence.Area);
    }

    private ConditionOutcome Evaluate(DisclosureCondition condition)
    {
        switch (condition)
        {
            case DisclosureCondition.PresentedEvidence evidence:
                return Presented(evidence) ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied;
            case DisclosureCondition.EventOccurred occurred:
                return holdings.OccurredEvents.Contains(occurred.Event) ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied;
            case DisclosureCondition.PriorStatement prior:
                return OwnStatements(prior.Entry).Any() ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied;
            case DisclosureCondition.PresentedStatement shown:
                return OwnStatements(shown.Entry).Any(PresentedToPerson) ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied;
            case DisclosureCondition.AllOf all:
                return Combine(all.Operands, ConditionOutcome.NotSatisfied, ConditionOutcome.Satisfied);
            case DisclosureCondition.AnyOf any:
                return Combine(any.Operands, ConditionOutcome.Satisfied, ConditionOutcome.NotSatisfied);
            default:
                return ConditionOutcome.Unevaluable;
        }
    }

    /// <summary>The recorded statements of THIS person that the identified entry permitted. A superseded statement is still a recorded statement: it stays a historical fact.</summary>
    private IEnumerable<Statement> OwnStatements(PniEntryId entry) =>
        holdings.Statements.Entries.Where(s => s.Kind == StatementKind.Assertion && s.Speaker.Equals(holdings.Person) && entry.Equals(s.PermittedBy));

    /// <summary>True when the statement was presented to this person through the presentation of a statement. Only the act is read.</summary>
    private bool PresentedToPerson(Statement statement) =>
        investigation.Presentations.Any(p => p.To.Equals(holdings.Person) && p.Item is PresentedItem.OfStatement shown && shown.Id.Equals(statement.Id));

    /// <summary><paramref name="decisive"/> is the value that settles the result by itself (not satisfied for <c>all</c>, satisfied for <c>any</c>). An empty operand list is unevaluable.</summary>
    private ConditionOutcome Combine(ImmutableArray<DisclosureCondition> operands, ConditionOutcome decisive, ConditionOutcome otherwise)
    {
        if (operands.IsDefaultOrEmpty)
        {
            return ConditionOutcome.Unevaluable;
        }

        var unevaluable = false;
        foreach (var operand in operands)
        {
            var outcome = Evaluate(operand);
            if (outcome == decisive)
            {
                return decisive;
            }

            unevaluable |= outcome == ConditionOutcome.Unevaluable;
        }

        return unevaluable ? ConditionOutcome.Unevaluable : otherwise;
    }

    private bool Presented(DisclosureCondition.PresentedEvidence evidence)
    {
        foreach (var presentation in investigation.Presentations)
        {
            if (presentation.To.Equals(holdings.Person)
                && presentation.Item is PresentedItem.Record presented
                && investigation.FindRecord(presented.Id) is { } record
                && Satisfies(record, evidence))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// Which accounts of one person explicitly replace which (task 3.12, Owner decision 2027-01-01, contracts 3.13). An account is replaced only by an entry that names it with
/// <see cref="PniEntry.Replaces"/>: a change of account, or the authorised lifting of one specific withholding entry. It is authored and never inferred from conditions, statements or order. A
/// replacement is valid when the replacing entry discloses something, has its own condition, and names an entry of the same person and the same topic. It takes effect only while its own condition
/// is satisfied, lifts only the entry it names, and never replaces anything by negation. An earlier statement is never required: the decisive evidence may permit a changed account even if the
/// earlier account was never spoken. Reading only authored entries, never a statement log, the functions cannot depend on the order of the questions.
/// </summary>
public static class AccountTransitions
{
    /// <summary>True for an entry that asserts something (a withholding and an omission assert nothing, so no statement is ever made from them and nothing can follow them).</summary>
    public static bool Discloses(PniEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Permission == DisclosurePermission.Disclose && entry.Mode != AssertionMode.Omission && !entry.Asserts.IsEmpty;
    }

    /// <summary>
    /// The entry that <paramref name="replacer"/> validly replaces, or null. Valid means: it names an entry of the same person and the same topic (a withholding entry included, and never itself), it
    /// discloses something, and it has a condition of its own. Anything else replaces nothing (fail closed), and the content validator reports it.
    /// </summary>
    public static PniEntry? Replaced(PniEntry replacer, IEnumerable<PniEntry> entriesOfPerson)
    {
        ArgumentNullException.ThrowIfNull(replacer);
        ArgumentNullException.ThrowIfNull(entriesOfPerson);
        if (replacer.Replaces is not { } id || replacer.Condition is null || !Discloses(replacer))
        {
            return null;
        }

        return entriesOfPerson.FirstOrDefault(e => e.Id.Equals(id) && !e.Id.Equals(replacer.Id) && e.Person.Equals(replacer.Person) && e.Topic.Equals(replacer.Topic));
    }

    /// <summary>True when one of the two explicitly and directly replaces the other, so the pair is not a conflict. A replacement is not transitive here: a third entry is replaced only by the entry that names it.</summary>
    public static bool Separates(PniEntry a, PniEntry b, IEnumerable<PniEntry> entriesOfPerson)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var entries = entriesOfPerson.ToList();
        return Replaced(a, entries)?.Id.Equals(b.Id) == true || Replaced(b, entries)?.Id.Equals(a.Id) == true;
    }

    /// <summary>True when following the <see cref="PniEntry.Replaces"/> references from the entry leads back to it (a replacement cycle). A reference that leads nowhere ends the walk.</summary>
    public static bool IsInReplacementCycle(PniEntry entry, IEnumerable<PniEntry> entriesOfPerson)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(entriesOfPerson);
        var entries = entriesOfPerson.ToList();
        var seen = new HashSet<PniEntryId>();
        var current = entry;
        while (current.Replaces is { } next && entries.FirstOrDefault(e => e.Id.Equals(next)) is { } following)
        {
            if (following.Id.Equals(entry.Id))
            {
                return true;
            }

            if (!seen.Add(following.Id))
            {
                return false;
            }

            current = following;
        }

        return false;
    }

    /// <summary>
    /// The entries of the person of which a statement can ever be made: the least fixed point of "discloses, and its condition can be satisfied given the accounts already known to be statable".
    /// An entry that requires a statement, or the presentation of a statement, of an account that can never be stated (a withholding, an entry of another person, itself, or a cycle) is not in it.
    /// </summary>
    public static ImmutableHashSet<PniEntryId> Statable(IEnumerable<PniEntry> entriesOfPerson)
    {
        ArgumentNullException.ThrowIfNull(entriesOfPerson);
        var entries = entriesOfPerson.Where(Discloses).ToList();
        var statable = new HashSet<PniEntryId>();
        bool changed;
        do
        {
            changed = false;
            foreach (var entry in entries)
            {
                if (!statable.Contains(entry.Id) && (entry.Condition is null || entry.Condition.CanBeSatisfied(statable)))
                {
                    statable.Add(entry.Id);
                    changed = true;
                }
            }
        }
        while (changed);
        return [.. statable];
    }

    /// <summary>
    /// Whether both entries can apply at the same time. Conservative: it is false only when that is DEMONSTRABLE, that is when one of them can never apply (its condition can never be satisfied, or
    /// it can never be stated). In the closed language no two satisfiable conditions exclude each other, so every other pair can apply together. The runtime fails closed for what the validator
    /// could not decide.
    /// </summary>
    public static bool CanApplyTogether(PniEntry a, PniEntry b, IEnumerable<PniEntry> entriesOfPerson)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var entries = entriesOfPerson.ToList();
        var statable = Statable(entries);
        return CanApply(a, statable) && CanApply(b, statable);

        static bool CanApply(PniEntry entry, ImmutableHashSet<PniEntryId> statable) => entry.Condition is null || entry.Condition.CanBeSatisfied(statable);
    }
}
