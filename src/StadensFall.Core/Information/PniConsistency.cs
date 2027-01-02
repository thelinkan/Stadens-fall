using System.Collections.Immutable;
using StadensFall.Core.Identity;

namespace StadensFall.Core.Information;

public enum PniViolationKind
{
    /// <summary>An omission carries assertions.</summary>
    OmissionAssertsContent,

    /// <summary>A withholding entry is not an omission.</summary>
    WithholdMustBeOmission,

    /// <summary>A disclosing entry that is not an omission asserts nothing.</summary>
    DisclosureWithoutContent,

    /// <summary>The character could not know or hold the asserted proposition in the claimed mode and no authored constraint permits it (R9.10).</summary>
    CouldNotKnow,

    /// <summary>A belief or report asserts the opposite of what the character holds.</summary>
    ContradictsHeldInformation,

    /// <summary>A lie names no held proposition it is contrary to.</summary>
    LieHasNoContraryBasis,

    /// <summary>A lie claims to be contrary to a proposition the character neither knows nor believes.</summary>
    LieContraryToUnheldProposition,

    /// <summary>A lie asserts what the character holds, so it is not contrary to belief.</summary>
    LieAssertsHeldInformation,

    /// <summary>A lie contradicts a held proposition that the entry does not declare in <see cref="PniEntry.ContraryTo"/>.</summary>
    LieUndeclaredContradiction,

    /// <summary>A lie contradicts a standing prior statement by the same person and no authorised change has occurred (R9.10).</summary>
    ContradictsPriorStatement,
}

/// <summary>One finding of the consistency check. <see cref="Proposition"/> is null for entry-level findings.</summary>
public sealed record PniViolation(PniViolationKind Kind, PropositionId? Proposition = null);

/// <summary>What the character holds at the time of the check. All parts belong to one person.</summary>
public sealed class PniCheckContext
{
    public PniCheckContext(
        KnowledgeState knowledge,
        BeliefState beliefs,
        IEnumerable<Observation> observations,
        StatementLog statements,
        IEnumerable<EventId>? occurredEvents = null,
        IEnumerable<PniEntryId>? replacedEntries = null)
    {
        ArgumentNullException.ThrowIfNull(knowledge);
        ArgumentNullException.ThrowIfNull(beliefs);
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentNullException.ThrowIfNull(statements);
        if (!knowledge.Person.Equals(beliefs.Person))
        {
            throw new ArgumentException("Knowledge and beliefs belong to different persons.", nameof(beliefs));
        }

        Knowledge = knowledge;
        Beliefs = beliefs;
        Observations = [.. observations];
        Statements = statements;
        OccurredEvents = occurredEvents is null ? [] : [.. occurredEvents];
        ReplacedEntries = replacedEntries is null ? [] : [.. replacedEntries];
    }

    /// <summary>
    /// The accounts that the entry under check explicitly replaces (<see cref="PniEntry.Replaces"/>, task 3.12). A statement that one of them permitted is the account that is being changed, so it is
    /// not a standing statement that the replacing entry has to agree with. Every other standing statement still is.
    /// </summary>
    public ImmutableHashSet<PniEntryId> ReplacedEntries { get; }

    public KnowledgeState Knowledge { get; }

    public BeliefState Beliefs { get; }

    public ImmutableArray<Observation> Observations { get; }

    public StatementLog Statements { get; }

    /// <summary>The authored change events that have occurred (see <see cref="PniEntry.AuthorisedChange"/>).</summary>
    public ImmutableHashSet<EventId> OccurredEvents { get; }
}

/// <summary>
/// The pure consistency check of R9.10, called by the content validator (task 2.9) and by dialogue (task 3.6).
/// It takes values and returns findings. It changes nothing.
/// <para>Rules. Observation: the person holds a matching observation, or a first-hand knowledge or belief entry with the
/// same polarity. Belief and Report: the person holds a belief or knowledge entry with the same polarity, and none of the
/// opposite polarity is the only one held. Lie (<see cref="AssertionMode.IntentionallyContraryToBelief"/>): the entry names
/// at least one held proposition it is contrary to, each named proposition is held, no assertion repeats what is held,
/// every held proposition it contradicts is declared, and no assertion contradicts a standing prior statement. Every
/// assertion about a proposition the character does not hold needs the entry's <see cref="PniEntry.KnowledgeExemption"/>.
/// Omission: no assertions, and only a withholding is an omission. Once <see cref="PniEntry.AuthorisedChange"/> has
/// occurred, the contradiction rules (held information of belief and report, undeclared contradiction, prior statements)
/// no longer apply. The could-not-know rule always applies.</para>
/// <para>Limits. The check works on propositions and polarity only. It does not know that two different propositions
/// exclude each other (for example "at home" and "at the hotel"), so such a link must be declared in
/// <see cref="PniEntry.ContraryTo"/> and the invented side needs a <see cref="PniEntry.KnowledgeExemption"/>. It does not
/// evaluate <see cref="PniEntry.Condition"/>, does not check that knowledge is correct against <see cref="WorldFacts"/>,
/// does not compare wording, and does not check statements made by other people.</para>
/// </summary>
public static class PniConsistency
{
    public static ImmutableArray<PniViolation> Check(PniEntry entry, PniCheckContext context)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(context);
        if (!entry.Person.Equals(context.Knowledge.Person))
        {
            throw new ArgumentException("The context belongs to a different person than the entry.", nameof(context));
        }

        var violations = ImmutableArray.CreateBuilder<PniViolation>();
        CheckStructure(entry, violations);

        var released = entry.AuthorisedChange is not null && context.OccurredEvents.Contains(entry.AuthorisedChange);
        var exempt = entry.KnowledgeExemption is not null;

        foreach (var assertion in entry.Asserts)
        {
            switch (entry.Mode)
            {
                case AssertionMode.Observation:
                    if (!IsObserved(entry, context, assertion) && !exempt)
                    {
                        violations.Add(new(PniViolationKind.CouldNotKnow, assertion.Proposition));
                    }

                    break;

                case AssertionMode.Belief:
                case AssertionMode.Report:
                    CheckHeld(assertion, context, exempt, released, violations);
                    break;

                case AssertionMode.IntentionallyContraryToBelief:
                    CheckLieAssertion(entry, context, assertion, exempt, released, violations);
                    break;
            }
        }

        if (entry.IsLie)
        {
            CheckLieBasis(entry, context, violations);
        }

        return violations.ToImmutable();
    }

    private static void CheckStructure(PniEntry entry, ImmutableArray<PniViolation>.Builder violations)
    {
        if (entry.Mode == AssertionMode.Omission && !entry.Asserts.IsEmpty)
        {
            violations.Add(new(PniViolationKind.OmissionAssertsContent));
        }

        if (entry.Permission == DisclosurePermission.Withhold && entry.Mode != AssertionMode.Omission)
        {
            violations.Add(new(PniViolationKind.WithholdMustBeOmission));
        }

        if (entry.Permission == DisclosurePermission.Disclose && entry.Mode != AssertionMode.Omission && entry.Asserts.IsEmpty)
        {
            violations.Add(new(PniViolationKind.DisclosureWithoutContent));
        }
    }

    private static bool HeldWith(PniCheckContext context, PropositionId proposition, Polarity polarity) =>
        context.Knowledge.For(proposition).Any(k => k.Information.Content.Polarity == polarity)
        || context.Beliefs.Current(proposition)?.Information.Content.Polarity == polarity;

    private static bool IsHeld(PniCheckContext context, PropositionId proposition) =>
        context.Knowledge.Holds(proposition) || context.Beliefs.Holds(proposition);

    private static bool IsObserved(PniEntry entry, PniCheckContext context, Assertion assertion) =>
        context.Observations.Any(o => o.Observer.Equals(entry.Person.Target) && o.Perceived.Contains(assertion))
        || context.Knowledge.For(assertion.Proposition).Any(k =>
            k.Information.Source.Kind == InformationSourceKind.DirectObservation && k.Information.Content == assertion)
        || context.Beliefs.For(assertion.Proposition).Any(b =>
            b.Information.Source.Kind == InformationSourceKind.DirectObservation && b.Information.Content == assertion);

    private static void CheckHeld(
        Assertion assertion,
        PniCheckContext context,
        bool exempt,
        bool released,
        ImmutableArray<PniViolation>.Builder violations)
    {
        if (HeldWith(context, assertion.Proposition, assertion.Polarity))
        {
            return;
        }

        if (IsHeld(context, assertion.Proposition))
        {
            if (!released)
            {
                violations.Add(new(PniViolationKind.ContradictsHeldInformation, assertion.Proposition));
            }

            return;
        }

        if (!exempt)
        {
            violations.Add(new(PniViolationKind.CouldNotKnow, assertion.Proposition));
        }
    }

    private static void CheckLieAssertion(
        PniEntry entry,
        PniCheckContext context,
        Assertion assertion,
        bool exempt,
        bool released,
        ImmutableArray<PniViolation>.Builder violations)
    {
        var proposition = assertion.Proposition;
        if (IsHeld(context, proposition))
        {
            var same = HeldWith(context, proposition, assertion.Polarity);
            var opposite = HeldWith(context, proposition, assertion.Opposite);
            if (same && !opposite)
            {
                violations.Add(new(PniViolationKind.LieAssertsHeldInformation, proposition));
            }
            else if (opposite && !released && !entry.ContraryTo.Contains(proposition))
            {
                violations.Add(new(PniViolationKind.LieUndeclaredContradiction, proposition));
            }
        }
        else if (!exempt)
        {
            violations.Add(new(PniViolationKind.CouldNotKnow, proposition));
        }

        if (!released
            && context.Statements.StandingStatementsBy(entry.Person)
                .Where(s => s.PermittedBy is not { } by || !context.ReplacedEntries.Contains(by))
                .Any(s => s.Content.Any(c => c.Proposition.Equals(proposition) && c.Polarity == assertion.Opposite)))
        {
            violations.Add(new(PniViolationKind.ContradictsPriorStatement, proposition));
        }
    }

    private static void CheckLieBasis(PniEntry entry, PniCheckContext context, ImmutableArray<PniViolation>.Builder violations)
    {
        if (entry.ContraryTo.IsEmpty)
        {
            violations.Add(new(PniViolationKind.LieHasNoContraryBasis));
            return;
        }

        foreach (var proposition in entry.ContraryTo)
        {
            if (!IsHeld(context, proposition))
            {
                violations.Add(new(PniViolationKind.LieContraryToUnheldProposition, proposition));
            }
        }
    }
}
