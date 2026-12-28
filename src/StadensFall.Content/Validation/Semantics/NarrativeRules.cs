using StadensFall.Content.Diagnostics;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Content.Validation.Semantics;

/// <summary>
/// The validation rules for Permitted_Narrative_Information that content contracts 3.8 assigns to task 2.9 (Owner decision 2026-12-22), as pure functions over
/// <see cref="PniEntry"/>. The consistency check of R9.10 itself is <see cref="PniConsistency"/> in Core. This class adds the rules that the entry type
/// cannot enforce in its constructor:
/// <list type="bullet">
/// <item><c>ContraryTo</c> belongs only to an explicitly authored lie (mode <see cref="AssertionMode.IntentionallyContraryToBelief"/>). A mistaken belief is a
/// <c>Belief</c> entry and is never a lie, and withholding (<see cref="AssertionMode.Omission"/>) needs and may have no <c>ContraryTo</c>.</item>
/// <item><c>KnowledgeExemption</c> permits invented details of a cover story. It is not allowed on an <see cref="AssertionMode.Observation"/> entry, because
/// it would waive the rule that an observation must have been observed (contracts 3.8: "the validator must restrict" it).</item>
/// </list>
/// <para><b>Why an exemption on an observation is an error (Owner decision, task 2.9).</b> An observation asserts what the character perceived. A lie about an
/// observation is a different thing: it is an authored statement (mode <c>IntentionallyContraryToBelief</c>) and belongs to the statement and narrative layer,
/// not to the observation. Letting an exemption waive the rule would turn "the character claims to have seen X" into a way to give the character an observation
/// that it never made (R9.10, contracts 3.8).</para>
/// <para>The content form (task 2.9) resolves <c>KnowledgeExemption</c> to an authored <see cref="CoverStory"/> and <see cref="CheckExemption"/> applies the
/// remaining rules: the exemption covers every listed assertion of its one entry and nothing else (<c>SFC-SCEN-004</c>, <c>SFC-SCEN-007</c>), and it never bypasses
/// protected information (<c>SFC-SCEN-005</c>). It cannot grant knowledge or change an objective fact, because neither a cover story nor a narrative entry has a member that could.</para>
/// </summary>
public static class NarrativeRules
{
    /// <summary>
    /// The scope of the exemption rules (contracts 3.8). Protected status comes from <paramref name="isProtected"/>, which the caller answers from the
    /// proposition definitions (design D14), so that this function holds no content knowledge.
    /// </summary>
    public static IReadOnlyList<Diagnostic> CheckExemption(
        PniEntry entry,
        CoverStory? story,
        Func<PropositionId, bool> isProtected,
        DiagnosticLocation where,
        DiagnosticLocation? storyWhere = null)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(isProtected);
        var findings = new List<Diagnostic>();
        if (entry.KnowledgeExemption is null || story is null)
        {
            return findings; // an unresolved exemption is reported by the reference layer
        }

        IReadOnlyList<RelatedLocation> related = storyWhere is null ? [] : [new RelatedLocation("cover_story", storyWhere)];
        var listed = entry.Asserts.ToHashSet();
        if (story.Entry != entry.Id.Id)
        {
            findings.Add(Diagnostic.Create(
                DiagnosticCodes.ScenCoverStoryScope,
                $"Entry '{entry.Id}' uses the cover story '{story.Id}', which belongs to the entry '{story.Entry}'. An exemption is scoped to the one entry that it belongs to (contracts 3.8).",
                where,
                related));
        }

        foreach (var extra in story.Covers.Where(c => !listed.Contains(c)))
        {
            findings.Add(Diagnostic.Create(
                DiagnosticCodes.ScenCoverStoryScope,
                $"The cover story '{story.Id}' covers '{extra.Proposition}' ({extra.Polarity}), which entry '{entry.Id}' does not list in its assertions. An exemption covers the listed assertions of its one entry only.",
                where,
                related));
        }

        var covered = story.Covers.ToHashSet();
        foreach (var missing in entry.Asserts.Where(a => !covered.Contains(a)))
        {
            findings.Add(Diagnostic.Create(
                DiagnosticCodes.ScenExemptionNotCoveringAssertions,
                $"Entry '{entry.Id}' has a KnowledgeExemption, but the cover story '{story.Id}' does not cover its assertion '{missing.Proposition}' ({missing.Polarity}). The exemption must explicitly cover every statement of the entry.",
                where,
                related));
        }

        foreach (var protectedAssertion in entry.Asserts.Where(a => isProtected(a.Proposition)))
        {
            findings.Add(Diagnostic.Create(
                DiagnosticCodes.ScenExemptionBypassesProtected,
                $"Entry '{entry.Id}' has a KnowledgeExemption and asserts the protected proposition '{protectedAssertion.Proposition}'. An exemption never bypasses protected information (contracts 3.8, design D14).",
                where,
                related));
        }

        return findings;
    }

    public static IReadOnlyList<Diagnostic> Check(PniEntry entry, DiagnosticLocation where)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(where);
        var findings = new List<Diagnostic>();
        if (!entry.ContraryTo.IsEmpty && !entry.IsLie)
        {
            findings.Add(Diagnostic.Create(
                DiagnosticCodes.ScenContraryToWithoutLie,
                $"Entry '{entry.Id}' (mode {entry.Mode}) declares ContraryTo, but only an entry authored as a lie (mode IntentionallyContraryToBelief) may. A mistaken belief is not a lie, and withholding is not lying (contracts 3.8).",
                where));
        }

        if (entry.KnowledgeExemption is not null && entry.Mode == AssertionMode.Observation)
        {
            findings.Add(Diagnostic.Create(
                DiagnosticCodes.ScenExemptionOnObservation,
                $"Entry '{entry.Id}' has mode Observation and a KnowledgeExemption. An exemption never lets a character claim an observation that it did not make (contracts 3.8).",
                where));
        }

        return findings;
    }

    /// <summary>The structural rules above and the consistency findings of <see cref="PniConsistency"/> for the character that the context describes.</summary>
    public static IReadOnlyList<Diagnostic> Check(PniEntry entry, PniCheckContext context, DiagnosticLocation where)
    {
        var findings = Check(entry, where).ToList();
        foreach (var violation in PniConsistency.Check(entry, context))
        {
            findings.Add(Diagnostic.Create(
                DiagnosticCodes.ScenPniInconsistent,
                $"Entry '{entry.Id}' is inconsistent with what the character holds: {violation.Kind}" + (violation.Proposition is null ? "." : $" ({violation.Proposition})."),
                where));
        }

        return findings;
    }
}

/// <summary>An authored cover story as the rules see it: the one entry it belongs to and the assertions that its exemption covers.</summary>
public sealed record CoverStory(AuthoredId Id, AuthoredId Entry, IReadOnlyList<Assertion> Covers);