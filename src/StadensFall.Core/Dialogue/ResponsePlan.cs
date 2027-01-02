using System.Collections.Immutable;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.Dialogue;

/// <summary>
/// The topic that one question unit was mapped to: a topic of the interviewee's Permitted_Narrative_Information (a <see cref="PropositionId"/>, contracts 3.10). The mapping from a
/// Player question to a topic is the deterministic <see cref="TopicMatcher"/> (Owner decision 2026-12-31), or a suggested question that carries its topic. The planner itself decides
/// nothing about it, and a selection is never a disclosure authorisation: the entries of the topic decide. A unit with no selection gets <see cref="NoContentReason.TopicNotIdentified"/>,
/// which asserts nothing and implies nothing.
/// </summary>
/// <param name="UnitIndex">The unit of the <see cref="ValidatedInterpretation"/>.</param>
/// <param name="Topic">The topic of the interviewee's entries that the unit asks about.</param>
/// <param name="Period">
/// The period that the question names, as the engine resolved it (task 3.9 follow-up B, <see cref="PeriodOfReference"/>). Null or unknown: the question names no period and the answer comes from
/// what the person holds, with the period of what is held kept in the answer's basis. An exact interval is resolved against the period of the person's entries and holdings, never against
/// objective history, and a period that cannot be shown to be covered fails closed (<see cref="NoContentReason.PeriodNotResolved"/>). No parser exists yet: the Player's words stay in
/// <see cref="QuestionUnit.Time"/>.
/// </param>
public sealed record TopicSelection(int UnitIndex, PropositionId Topic, Known<TimeInterval>? Period = null);

/// <summary>What kind of developer diagnostic a plan carries.</summary>
public enum PlanDiagnosticKind
{
    /// <summary>Applicable disclosing entries of the topic conflict and no authorised resolution exists. Nothing is disclosed for the topic.</summary>
    ConflictingEntries,

    /// <summary>A permitted assertion has no authored required surface meaning. The content is incomplete for wording (task 3.10).</summary>
    SurfaceMissing,

    /// <summary>An authored surface fragment names an assertion that its entry does not list. It is ignored.</summary>
    SurfaceNotAnAssertion,

    /// <summary>The question names a period and an entry or holding of the topic cannot be shown to cover it (approximate, unknown, missing or partly overlapping). Nothing is disclosed for the topic.</summary>
    PeriodNotResolved,
}

/// <summary>
/// A developer diagnostic of a plan. It is internal: it can name entries and propositions that the Player must never see, so it is never Player-facing, never part of a prompt and never
/// shown in a Player message.
/// </summary>
[NotForPlayerProjection]
public sealed record PlanDiagnostic(PlanDiagnosticKind Kind, PropositionId Topic, ImmutableArray<PniEntryId> Entries, string Detail);

/// <summary>The meaning of one topic together with its developer diagnostics.</summary>
[NotForPlayerProjection]
public sealed record TopicPlan(ResponseMeaning Meaning, ImmutableArray<PlanDiagnostic> Diagnostics);

/// <summary>The permitted meaning of one unit.</summary>
[NotForPlayerProjection]
public sealed record UnitPlan
{
    public UnitPlan(int unitIndex, ResponseMeaning meaning, IEnumerable<PlanDiagnostic>? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(meaning);
        UnitIndex = unitIndex;
        Meaning = meaning;
        Diagnostics = diagnostics is null ? [] : [.. diagnostics];
    }

    public int UnitIndex { get; }

    public ResponseMeaning Meaning { get; }

    public ImmutableArray<PlanDiagnostic> Diagnostics { get; }
}

/// <summary>
/// The response plan of one Player text: one permitted meaning per unit, selected by Game_Core before any wording (design section 9 item 1, R38.1, R38.9, R40.1). It is a value. Making it
/// changes no state: the effects of a delivered answer (a recorded statement, an acquisition, a claim record, a change of interpersonal state) are applied by the single commit of task 3.10, never
/// by planning, and a retry re-uses the same plan (R40.6). The plan holds no mood, trust or cooperation value and is not derived from one (R39.2): <see cref="CooperationShaping"/> shapes the
/// DELIVERY of a plan afterwards and can only drop optional elaboration.
/// </summary>
[NotForPlayerProjection]
public sealed record ResponsePlan
{
    public ResponsePlan(IEnumerable<UnitPlan> units)
    {
        ArgumentNullException.ThrowIfNull(units);
        Units = [.. units];
    }

    public ImmutableArray<UnitPlan> Units { get; }

    /// <summary>The developer diagnostics of every unit. Internal.</summary>
    public IEnumerable<PlanDiagnostic> Diagnostics => Units.SelectMany(u => u.Diagnostics);

    public UnitPlan? ForUnit(int unitIndex) => Units.FirstOrDefault(u => u.UnitIndex == unitIndex);
}

/// <summary>
/// Chooses the permitted response meaning of each question unit from the interviewee's holdings and Permitted_Narrative_Information (task 3.6, R38.1 to R38.11). It is deterministic
/// and takes no model, no clock, no cooperation state and no <see cref="WorldFacts"/>.
/// <para>
/// <b>Rules (all of them, in order).</b>
/// <list type="number">
/// <item>A unit that needs a clarification gets <see cref="ResponseMeaning.Clarify"/> and nothing else.</item>
/// <item>A Player assertion gets <see cref="ResponseMeaning.ClaimReceived"/>, whatever it claims. A remark that is neither gets <see cref="NoContentReason.NotAQuestion"/>.</item>
/// <item>A question with no topic selection gets <see cref="NoContentReason.TopicNotIdentified"/>.</item>
/// <item>A question about a topic is decided from the entries of that topic only (the scope of every rule below is the topic). An entry on one topic never answers another topic,
/// whatever its exemption says, and a withhold on one topic never touches another unit or topic.</item>
/// <item>No entry for the topic: if the person holds something on it, <see cref="AvoidanceReason.HoldsWithoutPermission"/> (an information entry grants no permission). If the person is
/// involved in the active case and has no authored narrative entry ON THIS TOPIC, <see cref="AvoidanceReason.InvolvedWithoutAccount"/> (an unrelated entry, knowledge or belief is not
/// an authored account of this topic). Otherwise <see cref="ResponseMeaning.HasNothingToTell"/>.</item>
/// <item>An entry with a condition is evaluated as <see cref="ConditionOutcome.Satisfied"/> (it applies), <see cref="ConditionOutcome.NotSatisfied"/> (it does not apply) or
/// <see cref="ConditionOutcome.Unevaluable"/>. Unevaluable fails closed, meaning the most restrictive outcome: a DISCLOSING entry does not apply, a WITHHOLDING entry (permission withhold
/// or mode omission) DOES apply within its own topic, so the topic is avoided. With no evaluator every condition is unevaluable. The condition is the closed typed language of task 3.12
/// (<see cref="DisclosureCondition"/>, evaluated by <see cref="TypedConditionEvaluator"/>). A change of account, or the authorised lifting of ONE withholding entry, is an entry that names the entry
/// it replaces with <see cref="PniEntry.Replaces"/> (same person, same topic) and whose OWN condition is satisfied (<see cref="AccountTransitions"/>): only that entry stops applying, every other
/// withholding of the topic still applies, and nothing is inferred from a statement or its order. Without an explicit replacement two applicable contradicting accounts conflict, and two applicable
/// replacements of the same entry that contradict each other conflict too, so the result never depends on the order of the entries.</item>
/// <item>Entries of the topic that exist but none that applies: <see cref="AvoidanceReason.ConditionNotMet"/>. Observably the same as an authored withhold.</item>
/// <item>A withholding entry (permission withhold, or mode omission) that applies wins within its topic: <see cref="AvoidanceReason.AuthoredWithhold"/>, whatever its knowledge exemption says.</item>
/// <item>Every applicable disclosing entry is checked: a generated resident gets nothing from a lie, an exemption or a protected assertion
/// (<see cref="NoContentReason.GeneratedResidentRestricted"/>), and each entry is re-checked against what the person holds NOW with <see cref="PniConsistency"/>
/// (<see cref="NoContentReason.InconsistentEntry"/> on any finding, and on an exemption that sits on an observation).</item>
/// <item>Several applicable disclosing entries: if any pair conflicts (<see cref="EntryCompatibility"/>) the topic gets <see cref="NoContentReason.ConflictingEntries"/> and a developer diagnostic.
/// Otherwise they are combined, equivalent assertions listed once. The one rule that reads another topic (Owner decision 2027-01-01): if an applicable disclosing entry contradicts an
/// applicable entry of the same person on ANOTHER topic (<see cref="EntryCompatibility.AcrossAccounts"/>, at least one an authored lie, no authorised change between them), both topics get
/// <see cref="NoContentReason.ConflictingEntries"/> and a developer diagnostic, whatever was asked or recorded before. The order of the questions never decides which account is authoritative.</item>
/// <item>The meaning is <see cref="ResponseMeaning.Assert"/> with exactly the assertions of the entries, their basis and their authored surface fragments.</item>
/// <item>A question that names an exact period (task 3.9 follow-up B, Owner decision 2027-01-01) is resolved before rules 5 to 11 against the period of the person's OWN entries and holdings, and
/// never against the objective history (the planner has no such input): entries of a disjoint period are not about the question, and what cannot be shown to cover the period gives
/// <see cref="NoContentReason.PeriodNotResolved"/>. A withholding entry still applies unless its period is disjoint. No period, or an unknown one, changes nothing.</item>
/// </list>
/// </para>
/// A lie is only ever an authored entry in mode <see cref="AssertionMode.IntentionallyContraryToBelief"/>. The planner has no path that produces an assertion that no entry lists, so no
/// new case-relevant lie, cover story or alternative account exists in any plan (R38.4, R38.10), and avoidance defines no fact (R38.11).
/// </summary>
public static class ResponsePlanner
{
    public static ResponsePlan Plan(
        IntervieweeHoldings holdings,
        ValidatedInterpretation interpretation,
        IEnumerable<TopicSelection> topics,
        IDisclosureConditionEvaluator? conditions = null)
    {
        ArgumentNullException.ThrowIfNull(holdings);
        ArgumentNullException.ThrowIfNull(interpretation);
        ArgumentNullException.ThrowIfNull(topics);
        var selected = new Dictionary<int, TopicSelection>();
        foreach (var selection in topics)
        {
            ArgumentNullException.ThrowIfNull(selection);
            if (interpretation.Units.All(u => u.Index != selection.UnitIndex) || !selected.TryAdd(selection.UnitIndex, selection))
            {
                throw new ArgumentException("A topic selection must name an existing unit, once.", nameof(topics));
            }
        }

        var plans = new List<UnitPlan>();
        foreach (var unit in interpretation.Units)
        {
            if (unit.Clarification is { } clarification)
            {
                plans.Add(new UnitPlan(unit.Index, new ResponseMeaning.Clarify(clarification)));
            }
            else if (unit.Intent == UnitIntent.Assertion)
            {
                plans.Add(new UnitPlan(unit.Index, new ResponseMeaning.ClaimReceived()));
            }
            else if (unit.Intent == UnitIntent.Other)
            {
                plans.Add(new UnitPlan(unit.Index, new ResponseMeaning.NoContent(NoContentReason.NotAQuestion)));
            }
            else if (selected.TryGetValue(unit.Index, out var selection))
            {
                var planned = PlanTopicDetailed(holdings, selection.Topic, conditions, selection.Period);
                plans.Add(new UnitPlan(unit.Index, planned.Meaning, planned.Diagnostics));
            }
            else
            {
                plans.Add(new UnitPlan(unit.Index, new ResponseMeaning.NoContent(NoContentReason.TopicNotIdentified)));
            }
        }

        return new ResponsePlan(plans);
    }

    /// <summary>The meaning of one topic for the interviewee (rules 4 to 11 of the type summary).</summary>
    public static ResponseMeaning PlanTopic(IntervieweeHoldings holdings, PropositionId topic, IDisclosureConditionEvaluator? conditions = null, Known<TimeInterval>? period = null) =>
        PlanTopicDetailed(holdings, topic, conditions, period).Meaning;

    /// <summary>
    /// The meaning of one topic and its developer diagnostics. <paramref name="period"/> is the period that the question names (task 3.9 follow-up B). Null or unknown changes nothing. An exact
    /// period restricts the entries of the topic to those that cover it, judged only by the period of the entry and of the person's own holdings (never by objective history): an entry of another
    /// period is not about the question, a withholding entry applies unless its period is disjoint (fail closed), and a disclosing entry that cannot be shown to cover the period (approximate,
    /// unknown or missing period, partial overlap, or a holding whose period does not cover it) gives <see cref="NoContentReason.PeriodNotResolved"/> and nothing is substituted.
    /// </summary>
    public static TopicPlan PlanTopicDetailed(IntervieweeHoldings holdings, PropositionId topic, IDisclosureConditionEvaluator? conditions = null, Known<TimeInterval>? period = null)
    {
        ArgumentNullException.ThrowIfNull(holdings);
        ArgumentNullException.ThrowIfNull(topic);
        conditions ??= UnevaluableConditions.Instance;
        IReadOnlyList<PniEntry> entries = holdings.Narratives.For(holdings.Person, topic);
        var unresolved = new List<PniEntry>();
        if (PeriodOfReference.IsQualified(period))
        {
            var kept = new List<PniEntry>();
            foreach (var entry in entries)
            {
                var relation = PeriodOfReference.Relate(period, entry.AppliesDuring);
                if (relation == PeriodRelation.Disjoint)
                {
                    continue;
                }

                if (IsWithholding(entry) || (relation == PeriodRelation.Covers && HoldingsCover(holdings, entry, period)))
                {
                    kept.Add(entry);
                }
                else
                {
                    unresolved.Add(entry);
                }
            }

            entries = kept;
        }

        if (entries.Count == 0 && unresolved.Count == 0)
        {
            if (HoldsFor(holdings, topic, period))
            {
                return Without(new ResponseMeaning.Avoid(AvoidanceReason.HoldsWithoutPermission));
            }

            return holdings.IsInvolved && !holdings.HasAuthoredAccountOn(topic)
                ? Without(new ResponseMeaning.Avoid(AvoidanceReason.InvolvedWithoutAccount))
                : Without(new ResponseMeaning.HasNothingToTell());
        }

        // Task 3.12 (Owner decision 2027-01-01): an entry whose OWN condition is satisfied and that names an earlier entry with <see cref="PniEntry.Replaces"/> explicitly replaces exactly that entry
        // (same person, same topic, a withholding entry included). Nothing else separates two accounts, and nothing is inferred from a statement, its order or a prior statement. Only the entry
        // that is named is lifted: every other withholding of the topic still applies. It reads the authored entries and their conditions only, never the order of the questions.
        var personEntries = holdings.Narratives.For(holdings.Person);

        // Each condition is evaluated at most once in one plan, so the answer cannot differ between the places that read it.
        var evaluated = new Dictionary<PniEntryId, ConditionOutcome>();
        ConditionOutcome Outcome(PniEntry entry)
        {
            if (!evaluated.TryGetValue(entry.Id, out var outcome))
            {
                outcome = entry.Condition is null ? ConditionOutcome.Satisfied : conditions.Evaluate(entry);
                evaluated[entry.Id] = outcome;
            }

            return outcome;
        }

        bool Applying(PniEntry entry) => Outcome(entry) switch
        {
            ConditionOutcome.Satisfied => true,
            ConditionOutcome.Unevaluable => IsWithholding(entry),
            _ => false,
        };

        // A replacement counts only when the replacing entry's condition is POSITIVELY satisfied: an unevaluable condition applies a withholding entry but never lifts anything.
        var replaced = new HashSet<PniEntryId>();
        foreach (var replacer in personEntries.Where(e => e.Replaces is not null && Outcome(e) == ConditionOutcome.Satisfied))
        {
            if (AccountTransitions.Replaced(replacer, personEntries) is { } target)
            {
                replaced.Add(target.Id);
            }
        }
        var applicable = entries.Where(e => Applying(e) && !replaced.Contains(e.Id)).OrderBy(e => e.Id.ToString(), StringComparer.Ordinal).ToArray();
        var unresolvedApplicable = unresolved.Where(e => Applying(e) && !replaced.Contains(e.Id)).OrderBy(e => e.Id.ToString(), StringComparer.Ordinal).ToArray();
        if (applicable.Length == 0)
        {
            return unresolvedApplicable.Length > 0
                ? PeriodNotResolved(topic, unresolvedApplicable)
                : Without(new ResponseMeaning.Avoid(AvoidanceReason.ConditionNotMet));
        }

        if (applicable.Any(IsWithholding))
        {
            return Without(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold));
        }

        if (unresolvedApplicable.Length > 0)
        {
            return PeriodNotResolved(topic, unresolvedApplicable);
        }

        // The authored data is checked for conflicts first: that is a property of the content alone, whatever the person holds now.
        var conflicts = EntryCompatibility.Conflicts(applicable);
        if (!conflicts.IsEmpty)
        {
            return new TopicPlan(
                new ResponseMeaning.NoContent(NoContentReason.ConflictingEntries),
                [.. conflicts.Select(c => new PlanDiagnostic(
                    PlanDiagnosticKind.ConflictingEntries,
                    topic,
                    [c.First.Id, c.Second.Id],
                    $"The applicable entries conflict ({c.Conflict}) and no authorised resolution exists, so nothing is disclosed for this topic."))]);
        }

        // Owner decision 2027-01-01: two accounts of the person that can apply now and contradict each other on ANOTHER topic are also a conflict, and both topics fail closed. The rule reads
        // only the authored entries and their conditions, never the statement log, so the order of the questions cannot decide which of two incompatible accounts becomes authoritative.
        var crossConflicts = new List<(PniEntry Here, PniEntry There, EntryConflict Conflict)>();
        // The accounts of other topics that an applicable replacement of THEIR topic replaces do not contradict anything any more (the set above covers every topic of the person).
        foreach (var other in personEntries.Where(e => !e.Topic.Equals(topic) && !replaced.Contains(e.Id) && Applying(e)).OrderBy(e => e.Id.ToString(), StringComparer.Ordinal))
        {
            foreach (var entry in applicable)
            {
                if (EntryCompatibility.AcrossAccounts(entry, other) is { } conflict)
                {
                    crossConflicts.Add((entry, other, conflict));
                }
            }
        }

        if (crossConflicts.Count > 0)
        {
            return new TopicPlan(
                new ResponseMeaning.NoContent(NoContentReason.ConflictingEntries),
                [.. crossConflicts.Select(c => new PlanDiagnostic(
                    PlanDiagnosticKind.ConflictingEntries,
                    topic,
                    [c.Here.Id, c.There.Id],
                    $"An applicable entry contradicts an applicable entry of another topic ({c.Conflict}) and no authorised change of account separates them, so nothing is disclosed for this topic."))]);
        }

        foreach (var entry in applicable)
        {
            if (holdings.IsRuntimeGenerated
                && (entry.IsLie || entry.KnowledgeExemption is not null || entry.Asserts.Any(a => holdings.IsProtected(a.Proposition))))
            {
                return Without(new ResponseMeaning.NoContent(NoContentReason.GeneratedResidentRestricted));
            }

            // Defence in depth: the content validator rejects an exemption on an observation (SFC-SCEN-002), and the run-time check does not trust that it ran.
            if (entry.KnowledgeExemption is not null && entry.Mode == AssertionMode.Observation)
            {
                return Without(new ResponseMeaning.NoContent(NoContentReason.InconsistentEntry));
            }

            // The account that this entry explicitly replaces is the one being changed, so its own statements are not standing statements that the new account has to agree with.
            var replacing = entry.Replaces is { } named && replaced.Contains(named) ? [named] : Array.Empty<PniEntryId>();
            if (!PniConsistency.Check(entry, holdings.ConsistencyContext(replacing)).IsEmpty)
            {
                return Without(new ResponseMeaning.NoContent(NoContentReason.InconsistentEntry));
            }
        }

        return Combine(holdings, topic, applicable);

        static TopicPlan Without(ResponseMeaning meaning) => new(meaning, []);
    }

    private static bool IsWithholding(PniEntry entry) => entry.Permission == DisclosurePermission.Withhold || entry.Mode == AssertionMode.Omission;

    private static TopicPlan PeriodNotResolved(PropositionId topic, IEnumerable<PniEntry> entries) =>
        new(
            new ResponseMeaning.NoContent(NoContentReason.PeriodNotResolved),
            [new PlanDiagnostic(PlanDiagnosticKind.PeriodNotResolved, topic, [.. entries.Select(e => e.Id)], "The asked period cannot be shown to be covered by the entry or by what the person holds (approximate, unknown, missing or partly overlapping period), so nothing is disclosed and nothing is substituted.")]);

    /// <summary>
    /// Whether the person holds something on the topic that could be about the asked period. With no period it is the plain holding of the topic. With an exact period a holding whose exact period is
    /// disjoint from it is about something else and does not count, so a person whose only holding is about another period has nothing to tell about this one. A holding whose period is
    /// approximate, unknown, missing or partly overlapping counts (fail closed).
    /// </summary>
    private static bool HoldsFor(IntervieweeHoldings holdings, PropositionId topic, Known<TimeInterval>? period)
    {
        if (!PeriodOfReference.IsQualified(period))
        {
            return holdings.Holds(topic);
        }

        var periods = holdings.Knowledge.For(topic).Select(k => k.Information.AppliesDuring).ToList();
        if (holdings.Beliefs.Current(topic) is { } belief)
        {
            periods.Add(belief.Information.AppliesDuring);
        }

        return periods.Any(held => PeriodOfReference.Relate(period, held) != PeriodRelation.Disjoint);
    }

    /// <summary>The information entry that the person holds for the assertion: knowledge first, otherwise the current belief with the same content. Null when the person holds nothing of it.</summary>
    private static InformationEntry? HeldEntry(IntervieweeHoldings holdings, Assertion assertion)
    {
        if (holdings.Knowledge.For(assertion.Proposition).FirstOrDefault(k => k.Information.Content == assertion) is { } known)
        {
            return known.Information;
        }

        return holdings.Beliefs.Current(assertion.Proposition) is { } belief && belief.Information.Content == assertion ? belief.Information : null;
    }

    /// <summary>A sincere entry is about the asked period only if what the person holds for each assertion also covers it. A lie holds nothing, so only its own period counts. A missing holding is left to the consistency check.</summary>
    private static bool HoldingsCover(IntervieweeHoldings holdings, PniEntry entry, Known<TimeInterval>? period) =>
        entry.IsLie || entry.Asserts.All(a => HeldEntry(holdings, a) is not { } held || PeriodOfReference.Relate(period, held.AppliesDuring) == PeriodRelation.Covers);

    private static TopicPlan Combine(IntervieweeHoldings holdings, PropositionId topic, PniEntry[] entries)
    {
        var diagnostics = new List<PlanDiagnostic>();
        var content = new List<Assertion>();
        var basis = new List<AssertionBasis>();
        var required = new List<SurfaceFragment>();
        var optional = new List<SurfaceFragment>();
        foreach (var entry in entries)
        {
            foreach (var assertion in entry.Asserts)
            {
                if (!content.Contains(assertion))
                {
                    content.Add(assertion);
                    basis.Add(BasisOf(holdings, entry, assertion));
                }
            }

            foreach (var fragment in entry.Surface)
            {
                if (!entry.Asserts.Contains(fragment.About))
                {
                    diagnostics.Add(new PlanDiagnostic(PlanDiagnosticKind.SurfaceNotAnAssertion, topic, [entry.Id], "A surface fragment names an assertion that the entry does not list. It is ignored."));
                }
                else if (fragment.IsOptional)
                {
                    if (!optional.Contains(fragment))
                    {
                        optional.Add(fragment);
                    }
                }
                else if (!required.Any(r => r.About == fragment.About))
                {
                    // Equivalent assertions are one meaning: the first required fragment in the fixed entry order is kept.
                    required.Add(fragment);
                }
            }
        }

        var unworded = content.Where(a => !required.Any(r => r.About == a)).ToImmutableArray();
        foreach (var assertion in unworded)
        {
            diagnostics.Add(new PlanDiagnostic(PlanDiagnosticKind.SurfaceMissing, topic, [.. entries.Where(e => e.Asserts.Contains(assertion)).Select(e => e.Id)], "A permitted assertion has no authored required surface meaning."));
        }

        return new TopicPlan(
            new ResponseMeaning.Assert([.. entries.Select(e => e.Id)], [.. content], [.. basis], [.. required], [.. optional], unworded),
            [.. diagnostics]);
    }

    private static AssertionBasis BasisOf(IntervieweeHoldings holdings, PniEntry entry, Assertion assertion)
    {
        if (entry.IsLie)
        {
            return new AssertionBasis(assertion, entry.Mode, HeldAs.NotHeld, null, null, null, null, null, entry.AppliesDuring);
        }

        var observation = holdings.Observations.FirstOrDefault(o => o.Observer.Equals(holdings.Person.Target) && o.Perceived.Contains(assertion));
        if (holdings.Knowledge.For(assertion.Proposition).FirstOrDefault(k => k.Information.Content == assertion) is { } known)
        {
            return new AssertionBasis(assertion, entry.Mode, HeldAs.Knowledge, known.Information.Source.Kind, known.Information.Source.From, null, known.Information.Limitations ?? observation?.Limitations, observation?.ObservedAt, known.Information.AppliesDuring ?? entry.AppliesDuring, known.Information.Source.ObtainedAt);
        }

        if (holdings.Beliefs.Current(assertion.Proposition) is { } belief && belief.Information.Content == assertion)
        {
            return new AssertionBasis(assertion, entry.Mode, HeldAs.Belief, belief.Information.Source.Kind, belief.Information.Source.From, belief.Certainty, belief.Information.Limitations ?? observation?.Limitations, observation?.ObservedAt, belief.Information.AppliesDuring ?? entry.AppliesDuring, belief.Information.Source.ObtainedAt);
        }

        return new AssertionBasis(assertion, entry.Mode, HeldAs.NotHeld, null, null, null, null, observation?.ObservedAt, entry.AppliesDuring);
    }
}
