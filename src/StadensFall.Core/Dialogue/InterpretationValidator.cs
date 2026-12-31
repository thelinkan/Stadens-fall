namespace StadensFall.Core.Dialogue;

/// <summary>
/// Validates a model's interpretation proposal against the bounded permitted context (task 3.5, R37.1 to R37.7, design.md section 9 item 12). The proposal is never trusted
/// as state. The rules, all deterministic:
/// <list type="number">
/// <item>A model can only make the engine more cautious. It can ask for a clarification, but it can never make a reference more resolved than the engine's own checks allow.</item>
/// <item>Everything the proposal quotes (units, mentions, times) must be found in the Player's text. A proposal that quotes words the Player did not write is unusable as a whole.</item>
/// <item>A handle that the context did not issue resolves to nothing: <see cref="ReferenceStatus.Unknown"/>. A hidden, a real but unlisted and a made-up entity give the same result, because the validator holds no world data (R37.3).</item>
/// <item>A named reference is decided by the engine, by matching the Player's words against the names of the permitted entries. One match is resolved, several are <see cref="ReferenceStatus.Ambiguous"/>, none is unknown. The model's handle is not used for a name.</item>
/// <item>A description (<see cref="ReferenceHow.Descriptive"/>) resolves to the handle the model gave when the context issued it. Two or more valid handles are ambiguous. Nothing more can be checked without semantic data.</item>
/// <item>A pronoun or an elided referent resolves only to something in the interview's own focus, or to something named earlier in the same Player text. Otherwise it is <see cref="ReferenceStatus.Unresolved"/> and needs a clarification. No hidden or authored default is used.</item>
/// <item>"du" is the interviewee. A unit may continue a clarification only if one is pending, and the continued unit's words come from the interview's own record.</item>
/// </list>
/// Material ambiguity (rules 4 to 6, or a model that says the request is unclear) is the only reason for a clarification. An unknown reference is not one: the Player gets an
/// answer to the question as it stands, which cannot confirm anything hidden. What the answer says is task 3.6.
/// </summary>
public static class InterpretationValidator
{
    public static InterpretationValidation Validate(ProposedInterpretation proposal, InterpretationContext context, string playerText)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(playerText);

        var proposed = proposal.Units;
        if (proposed is null || proposed.Count == 0)
        {
            return new InterpretationValidation.Unusable(UnusableReason.NoUnits);
        }

        if (proposed.Count > InterpretationLimits.MaxUnits)
        {
            return new InterpretationValidation.Unusable(UnusableReason.TooManyUnits);
        }

        var text = DialogueText.Normalize(playerText);
        var textTokens = DialogueText.Tokens(playerText);
        var units = new List<QuestionUnit>();
        var antecedents = new HashSet<string>(StringComparer.Ordinal);
        var continued = false;
        for (var index = 0; index < proposed.Count; index++)
        {
            var unit = proposed[index];
            if (unit is null || string.IsNullOrWhiteSpace(unit.Span))
            {
                return new InterpretationValidation.Unusable(UnusableReason.EmptyUnit);
            }

            if (!Enum.IsDefined(unit.Intent))
            {
                return new InterpretationValidation.Unusable(UnusableReason.UndefinedValue);
            }

            var span = DialogueText.Normalize(unit.Span);
            if (span.Length == 0 || !text.Contains(span, StringComparison.Ordinal))
            {
                return new InterpretationValidation.Unusable(UnusableReason.UnitNotFromPlayerText);
            }

            var references = unit.References ?? [];
            if (references.Count > InterpretationLimits.MaxReferencesPerUnit)
            {
                return new InterpretationValidation.Unusable(UnusableReason.TooManyReferences);
            }

            string? continuesSpan = null;
            if (unit.ContinuesPending)
            {
                if (context.Pending is null)
                {
                    return new InterpretationValidation.Unusable(UnusableReason.ContinuationWithoutPendingClarification);
                }

                if (continued)
                {
                    return new InterpretationValidation.Unusable(UnusableReason.MoreThanOneContinuation);
                }

                continued = true;
                continuesSpan = context.Pending.UnitSpan;
            }

            string? time = null;
            if (!string.IsNullOrWhiteSpace(unit.Time))
            {
                var normalised = DialogueText.Normalize(unit.Time);
                if (normalised.Length == 0 || !text.Contains(normalised, StringComparison.Ordinal))
                {
                    return new InterpretationValidation.Unusable(UnusableReason.CitedTextNotFromPlayerText);
                }

                time = unit.Time.Trim();
            }

            var resolved = new List<ResolvedReference>();
            foreach (var reference in references)
            {
                var outcome = Resolve(reference, context, text, textTokens, antecedents);
                if (outcome.Failure is { } failure)
                {
                    return new InterpretationValidation.Unusable(failure);
                }

                resolved.Add(outcome.Reference!);

                // A thing that was named earlier in this same text can be the antecedent of a pronoun later in it ("... vid Båthuset ... och vem mer var där?").
                if (outcome.Reference is { Status: ReferenceStatus.Resolved, How: not ReferenceHow.Addressee } named
                    && context.ForReferent(named.Target!) is { } entry
                    && !entry.Handle.Equals(context.IntervieweeEntry.Handle, StringComparison.Ordinal))
                {
                    antecedents.Add(entry.Handle);
                }
            }

            units.Add(new QuestionUnit(index, unit.Span.Trim(), unit.Intent, resolved, time, continuesSpan, ClarificationFor(index, unit, resolved)));
        }

        return new InterpretationValidation.Valid(new ValidatedInterpretation(playerText, units));
    }

    private static ClarificationMeaning? ClarificationFor(int index, ProposedUnit unit, List<ResolvedReference> references)
    {
        if (references.FirstOrDefault(r => r.Status == ReferenceStatus.Ambiguous) is { } ambiguous)
        {
            return new ClarificationMeaning(index, ClarificationReason.AmbiguousReference, ambiguous.Mention);
        }

        if (references.FirstOrDefault(r => r.Status == ReferenceStatus.Unresolved) is { } unresolved)
        {
            return new ClarificationMeaning(index, ClarificationReason.UnresolvedReference, unresolved.Mention);
        }

        return unit.Clear ? null : new ClarificationMeaning(index, ClarificationReason.UnclearRequest, null);
    }

    private readonly record struct Outcome(ResolvedReference? Reference, UnusableReason? Failure);

    private static Outcome Resolve(ProposedReference? reference, InterpretationContext context, string text, string[] textTokens, HashSet<string> antecedents)
    {
        if (reference is null)
        {
            return new(null, UnusableReason.UndefinedValue);
        }

        if (!Enum.IsDefined(reference.How))
        {
            return new(null, UnusableReason.UndefinedValue);
        }

        var mention = string.IsNullOrWhiteSpace(reference.Mention) ? null : reference.Mention.Trim();
        var mentionText = mention is null ? string.Empty : DialogueText.Normalize(mention);
        if (mention is not null && mentionText.Length == 0)
        {
            mention = null;
        }

        var needsMention = reference.How is ReferenceHow.Named or ReferenceHow.Descriptive or ReferenceHow.Pronoun;
        if (needsMention && mention is null)
        {
            return new(null, UnusableReason.MentionMissing);
        }

        if (mention is not null)
        {
            // A name is cited as whole words, so "ek" never matches "ekorre". Other mentions only have to occur in the text, which allows the model to quote a stem.
            var cited = reference.How == ReferenceHow.Named
                ? DialogueText.CitesAsWords(textTokens, DialogueText.Tokens(mention))
                : text.Contains(mentionText, StringComparison.Ordinal);
            if (!cited)
            {
                return new(null, UnusableReason.CitedTextNotFromPlayerText);
            }
        }

        ResolvedReference Make(ReferenceStatus status, Referent? target = null) => new(mention, reference.How, status, target);

        switch (reference.How)
        {
            case ReferenceHow.Addressee:
                return new(Make(ReferenceStatus.Resolved, context.IntervieweeEntry.Referent), null);

            case ReferenceHow.Named:
            {
                var mentionTokens = DialogueText.Tokens(mention!);
                var matches = context.Entries
                    .Where(e => e.Referent.Kind is ReferentKind.Person or ReferentKind.Place or ReferentKind.Thing)
                    .Where(e => new[] { e.Label }.Concat(e.Aliases).Any(name => DialogueText.IsPartOfName(mentionTokens, name)))
                    .ToList();
                return new(
                    matches.Count switch
                    {
                        0 => Make(ReferenceStatus.Unknown),
                        1 => Make(ReferenceStatus.Resolved, matches[0].Referent),
                        _ => Make(ReferenceStatus.Ambiguous),
                    },
                    null);
            }

            case ReferenceHow.Descriptive:
            {
                var valid = ValidEntries(reference, context);
                return new(
                    valid.Count switch
                    {
                        0 => Make(ReferenceStatus.Unknown),
                        1 => Make(ReferenceStatus.Resolved, valid[0].Referent),
                        _ => Make(ReferenceStatus.Ambiguous),
                    },
                    null);
            }

            default:
            {
                // Pronoun or elided referent: only the interview's own focus, or a thing named earlier in the same text, can supply it.
                var valid = ValidEntries(reference, context);
                if (valid.Count >= 2)
                {
                    return new(Make(ReferenceStatus.Ambiguous), null);
                }

                return new(
                    valid.Count == 1 && (context.FocusHandles.Contains(valid[0].Handle) || antecedents.Contains(valid[0].Handle))
                        ? Make(ReferenceStatus.Resolved, valid[0].Referent)
                        : Make(ReferenceStatus.Unresolved),
                    null);
            }
        }
    }

    /// <summary>The distinct entries that the context issued among the handles the model named. A handle that the context did not issue counts for nothing.</summary>
    private static List<ContextEntry> ValidEntries(ProposedReference reference, InterpretationContext context) =>
        (reference.Candidates ?? [])
            .Prepend(reference.Handle ?? string.Empty)
            .Select(context.Find)
            .Where(e => e is not null)
            .Select(e => e!)
            .DistinctBy(e => e.Handle)
            .ToList();
}
