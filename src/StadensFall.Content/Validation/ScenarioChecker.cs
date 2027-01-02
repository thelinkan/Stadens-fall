using System.Globalization;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Validation.Semantics;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Content.Validation;

/// <summary>
/// The scenario layer (<c>SFC-SCEN</c>, contracts 3.7 to 3.9, task 2.9). It reads the definitions of the kinds <c>person</c>, <c>attribute_vocabulary</c>,
/// <c>proposition</c>, <c>narrative_entry</c>, <c>cover_story</c> and <c>case_relevance</c>, converts them to the domain types of Core (<see cref="SemanticAttributes"/>,
/// <see cref="PniEntry"/>), and applies the pure rules of <c>StadensFall.Content.Validation.Semantics</c>: identity versus provenance, physical attributes against the
/// content-defined vocabulary, generation controls and generation relevance (contracts 3.9, 3.9a), permitted narrative information and cover stories, and the placement of protected propositions (design D14).
/// It runs on the chosen revision of every package only, after the reference layer: an unresolved reference is already reported there, and the rule that
/// needs the target is then skipped (a failure in a layer suppresses only the checks that need its output, contracts 6).
/// </summary>
internal sealed class ScenarioChecker(ReferenceContext references)
{
    private static readonly string[] AttributeNames = ["birth", "height_cm", "weight_kg", "eye_colour", "hair_colour", "hairstyle", "shoe_size"];

    public void Check(LoadedPackage package, DiagnosticCollector sink)
    {
        var accounts = new List<AccountCandidate>();
        foreach (var definition in package.Definitions)
        {
            var run = new Run(references, package, definition, sink);
            switch (definition.Kind)
            {
                case "person":
                    run.Person();
                    break;
                case "attribute_vocabulary":
                    run.Vocabulary();
                    break;
                case "proposition":
                    run.Proposition();
                    break;
                case "narrative_entry":
                    run.NarrativeEntry();
                    if (run.Candidate() is { } candidate)
                    {
                        accounts.Add(candidate);
                    }

                    break;
                case "information_entry":
                    run.InformationEntry();
                    break;
                case "case_relevance":
                    run.CaseRelevance();
                    break;
            }
        }

        var closure = ClosureAccounts(package, accounts);
        CheckConditions(accounts, closure, sink);
        CheckReplacements(accounts, closure, sink);
        CheckContradictoryAccounts(accounts, closure, sink);
        CheckCompetingReplacements(accounts, closure, sink);

        // The scenario rules of the Case_Evaluator (task 2.28, contracts 3.12) are checked per package, because their checks relate several definitions.
        EvaluationChecker.Check(references, package, sink);
    }

    /// <summary>A narrative entry of the package with what the pair check needs: the entry, whether it carries a condition, and where it is defined.</summary>
    private sealed record AccountCandidate(PniEntry Entry, bool Conditional, DiagnosticLocation Where);

    /// <summary>
    /// The narrative entries of the dependency closure of the package that the package does not define itself (task 3.12: the contradiction check reaches across the closure). Entries that do not
    /// read are left out, as they are reported where they are defined. The result is sorted by identifier, so it never depends on the order of packages or files.
    /// </summary>
    private List<AccountCandidate> ClosureAccounts(LoadedPackage package, List<AccountCandidate> own)
    {
        var ownIds = own.Select(a => a.Entry.Id.ToString()).ToHashSet(StringComparer.Ordinal);
        var result = new List<AccountCandidate>();
        foreach (var resolved in references.Definitions)
        {
            if (resolved.Kind != "narrative_entry"
                || ownIds.Contains(resolved.Id.Value)
                || resolved.Sources.Any(s => string.Equals(s.PackageId, package.Manifest.PackageId.Value, StringComparison.Ordinal))
                || !resolved.Sources.Any(s => references.InClosure(package.Manifest.PackageId, s.PackageId)))
            {
                continue;
            }

            var source = resolved.Sources[0];
            var loaded = new LoadedDefinition("narrative_entry", resolved.Id, source.File, 0, resolved.Body);
            if (new Run(references, package, loaded, new DiagnosticCollector()).Candidate() is { } candidate)
            {
                result.Add(candidate with { Where = new DiagnosticLocation(source.PackageId, source.Revision, source.File, source.Pointer, resolved.Id.Value) });
            }
        }

        return [.. result.OrderBy(a => a.Entry.Id.ToString(), StringComparer.Ordinal)];
    }

    /// <summary>
    /// The shape and the prior statements of the typed conditions (task 3.12, Owner decision 2027-01-01, contracts 3.13): <c>SFC-SCEN-039</c> for a condition beyond the limits or with a repeated
    /// operand, and <c>SFC-SCEN-040</c> for a prior statement of another person, of the entry itself, or of an account of which no statement can ever be made (a withholding, a cycle, a condition
    /// that can never hold), so that the entry could never apply. An unresolved reference is the reference layer's, and an unreadable condition is the schema layer's.
    /// </summary>
    private static void CheckConditions(List<AccountCandidate> own, List<AccountCandidate> closure, DiagnosticCollector sink)
    {
        var all = own.Concat(closure).ToList();
        foreach (var candidate in own.OrderBy(a => a.Entry.Id.ToString(), StringComparer.Ordinal))
        {
            var entry = candidate.Entry;
            if (entry.Condition is not { } condition || Contains<DisclosureCondition.Unevaluable>(condition))
            {
                continue;
            }

            var problems = condition.Problems();
            if (!problems.IsEmpty)
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.ScenConditionInvalid,
                    $"The condition of the entry '{entry.Id}' is outside the limits of the condition language ({string.Join(", ", problems)}): at most {DisclosureCondition.MaxDepth} levels, {DisclosureCondition.MaxNodes} nodes and {DisclosureCondition.MaxOperands} operands of an all or any, at least two operands, and no operand twice.",
                    candidate.Where));
                continue;
            }

            var ofPerson = all.Where(a => a.Entry.Person.Equals(entry.Person)).Select(a => a.Entry).ToList();
            var statable = AccountTransitions.Statable(ofPerson);
            foreach (var prior in condition.MentionedPriors().OrderBy(p => p.ToString(), StringComparer.Ordinal))
            {
                if (prior.Equals(entry.Id))
                {
                    sink.Add(Diagnostic.Create(DiagnosticCodes.ScenPriorStatementInvalid, $"The condition of the entry '{entry.Id}' requires a statement of the entry itself, so the entry could never apply.", candidate.Where));
                }
                else if (all.FirstOrDefault(a => a.Entry.Id.Equals(prior)) is not { } named)
                {
                    continue; // an unresolved reference is the reference layer's
                }
                else if (!named.Entry.Person.Equals(entry.Person))
                {
                    sink.Add(Diagnostic.Create(DiagnosticCodes.ScenPriorStatementInvalid, $"The condition of the entry '{entry.Id}' requires a statement (made or presented) that '{prior}' permitted, but that entry belongs to another person. A prior account is an account of the same person.", candidate.Where));
                }
                else if (!statable.Contains(prior))
                {
                    sink.Add(Diagnostic.Create(DiagnosticCodes.ScenPriorStatementInvalid, $"The condition of the entry '{entry.Id}' requires a statement that '{prior}' permitted, but no statement can ever be made from that entry (it withholds, asserts nothing, or itself depends on a statement that cannot be made).", candidate.Where));
                }
            }
        }

        static bool Contains<T>(DisclosureCondition node) => node is T || node.Children.Any(Contains<T>);
    }

    /// <summary>
    /// The explicit <c>replaces</c> of an entry (task 3.12, Owner decision 2027-01-01, contracts 3.13, <c>SFC-SCEN-041</c> PROPOSED). The reference must resolve to an entry of the same person and the
    /// same topic (an unresolved or wrong-kind reference is the reference layer's), the replacing entry must disclose something (a withholding or an omission cannot replace an account) and must have
    /// a condition of its own (an unconditional replacement would take effect at once and make the replaced entry dead content: rejected as the most conservative reading, an Owner question), and
    /// the replacements must not form a cycle. An entry replaces the one entry it names and nothing else.
    /// </summary>
    private static void CheckReplacements(List<AccountCandidate> own, List<AccountCandidate> closure, DiagnosticCollector sink)
    {
        var all = own.Concat(closure).ToList();
        foreach (var candidate in own.Where(a => a.Entry.Replaces is not null).OrderBy(a => a.Entry.Id.ToString(), StringComparer.Ordinal))
        {
            var entry = candidate.Entry;
            var named = entry.Replaces!;
            if (all.FirstOrDefault(a => a.Entry.Id.Equals(named)) is not { } target)
            {
                continue; // an unresolved reference is the reference layer's
            }

            string? problem = null;
            if (!target.Entry.Person.Equals(entry.Person))
            {
                problem = $"it names '{named}', which belongs to another person. Only an account of the same person can be replaced.";
            }
            else if (!target.Entry.Topic.Equals(entry.Topic))
            {
                problem = $"it names '{named}', which is about another topic. A replacement is scoped to the topic of the replaced entry.";
            }
            else if (!AccountTransitions.Discloses(entry))
            {
                problem = "it asserts nothing. Only an entry that discloses something can change an account or lift a withholding.";
            }
            else if (entry.Condition is null)
            {
                problem = "it has no condition of its own, so it would replace the earlier entry at once. Give it the condition under which the account changes (proposed rule, Owner question).";
            }
            else if (AccountTransitions.IsInReplacementCycle(entry, all.Select(a => a.Entry)))
            {
                problem = $"it is part of a cycle of replacements through '{named}'.";
            }

            if (problem is not null)
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.ScenReplacementInvalid,
                    $"The entry '{entry.Id}' cannot replace '{named}': {problem}",
                    candidate.Where,
                    [new RelatedLocation("the replaced entry", target.Where)]));
            }
        }
    }

    /// <summary>
    /// Two entries that replace the same entry with content that contradicts each other and that can apply at the same time have no resolution (task 3.12, <c>SFC-SCEN-038</c>): whichever applies,
    /// the result must not depend on an order, so the runtime planner fails closed for them and the validator rejects what is demonstrable (the two can apply together, see
    /// <see cref="AccountTransitions.CanApplyTogether"/>). A pair of the package is reported once, at the entry with the higher identifier, a pair with a dependency at the entry of the package.
    /// </summary>
    private static void CheckCompetingReplacements(List<AccountCandidate> own, List<AccountCandidate> closure, DiagnosticCollector sink)
    {
        var ordered = own.Where(a => a.Entry.Replaces is not null && AccountTransitions.Discloses(a.Entry)).OrderBy(a => a.Entry.Id.ToString(), StringComparer.Ordinal).ToList();
        var all = own.Concat(closure).ToList();
        var others = all.Where(a => a.Entry.Replaces is not null && AccountTransitions.Discloses(a.Entry)).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            var ofPerson = all.Where(a => a.Entry.Person.Equals(ordered[i].Entry.Person)).Select(a => a.Entry).ToList();
            foreach (var other in others.OrderBy(a => a.Entry.Id.ToString(), StringComparer.Ordinal))
            {
                var ownPair = own.Contains(other);
                if (other.Entry.Id.Equals(ordered[i].Entry.Id)
                    || (ownPair && string.CompareOrdinal(other.Entry.Id.ToString(), ordered[i].Entry.Id.ToString()) < 0)
                    || !other.Entry.Person.Equals(ordered[i].Entry.Person)
                    || !Equals(other.Entry.Replaces, ordered[i].Entry.Replaces)
                    || EntryCompatibility.Between(ordered[i].Entry, other.Entry) is not { } conflict
                    || EntryCompatibility.AcrossAccounts(ordered[i].Entry, other.Entry, ofPerson) is not null // already reported by the pair check
                    || !AccountTransitions.CanApplyTogether(ordered[i].Entry, other.Entry, ofPerson))
                {
                    continue;
                }

                var at = ownPair ? other : ordered[i];
                var related = ownPair ? ordered[i] : other;
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.ScenContradictoryAccounts,
                    $"The entries '{ordered[i].Entry.Id}' and '{other.Entry.Id}' both replace '{ordered[i].Entry.Replaces}' with accounts that contradict each other ({conflict}), and both can apply at the same time. Two competing replacements have no resolution: remove one, or give them conditions that cannot hold together with a single replacement.",
                    at.Where,
                    [new RelatedLocation("the other replacement", related.Where)]));
            }
        }
    }

    /// <summary>
    /// Two accounts of one person that contradict each other demonstrably (Owner decision 2027-01-01, contracts 3.13, <c>SFC-SCEN-038</c> approved): at least one is an authored lie, both
    /// disclose, and they assert the same proposition with opposite polarity or one is contrary to a proposition that the other asserts. Task 3.12 completes the check
    /// (<see cref="EntryCompatibility.AcrossAccounts(PniEntry, PniEntry, IEnumerable{PniEntry})"/>): entries WITH conditions are compared, a pair is not reported when an explicitly authored
    /// change of account separates it (one entry requires a statement of the other, in the same topic) or when one of the two can demonstrably never apply, and the entries of the dependency
    /// closure are compared with those of the package. Only what is demonstrable is rejected: where the joint satisfiability of two conditions cannot be decided the runtime planner fails closed.
    /// A pair of the package is reported once, at the entry with the higher identifier. A pair of an entry of the package and an entry of a dependency is reported at the entry of the package.
    /// The result does not depend on file, definition or package order.
    /// </summary>
    private static void CheckContradictoryAccounts(List<AccountCandidate> own, List<AccountCandidate> closure, DiagnosticCollector sink)
    {
        var ordered = own.OrderBy(a => a.Entry.Id.ToString(), StringComparer.Ordinal).ToList();
        var all = ordered.Concat(closure).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            var ofPerson = all.Where(a => a.Entry.Person.Equals(ordered[i].Entry.Person)).Select(a => a.Entry).ToList();
            for (var j = 0; j < all.Count; j++)
            {
                var other = all[j];
                var ownPair = j < ordered.Count;
                if (j == i || (ownPair && j < i))
                {
                    continue;
                }

                if (EntryCompatibility.AcrossAccounts(ordered[i].Entry, other.Entry, ofPerson) is { } conflict)
                {
                    // The pair of the package is reported at the entry with the higher identifier (j > i here), the pair with a dependency at the entry of the package.
                    var at = ownPair ? other : ordered[i];
                    var related = ownPair ? ordered[i] : other;
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.ScenContradictoryAccounts,
                        $"The entries '{ordered[i].Entry.Id}' and '{other.Entry.Id}' of one person contradict each other ({conflict}), at least one is an authored lie, and both can apply at the same time. Two incompatible accounts cannot both be authoritative: remove one, or separate them by an explicitly authorised change of account (a condition that requires a statement of the earlier account).",
                        at.Where,
                        [new RelatedLocation("the other account", related.Where)]));
                }
            }
        }
    }

    private sealed class Run(ReferenceContext references, LoadedPackage package, LoadedDefinition definition, DiagnosticCollector sink)
    {
        private ContentJsonObject Body => definition.Body;

        private DiagnosticLocation Where(string pointer = "") =>
            new(package.Manifest.PackageId.Value, package.Manifest.Revision, definition.File, definition.Pointer + pointer, definition.Id.Value);

        private void Add(IEnumerable<Diagnostic> diagnostics) => sink.AddRange(diagnostics);

        // ---- attribute vocabulary ---------------------------------------------------------------------------------------------------

        public void Vocabulary()
        {
            foreach (var name in new[] { "height_cm", "weight_kg" })
            {
                if (Body.GetObject(name) is { } range && range.Get("min") is ContentJsonNumber min && range.Get("max") is ContentJsonNumber max && min.AsInt64() > max.AsInt64())
                {
                    sink.Add(Diagnostic.Create(DiagnosticCodes.ScenVocabularyInvalid, $"Vocabulary '{definition.Id}': {name} has min {min.Token} above max {max.Token}.", Where("/" + name)));
                }
            }

            if (Body.GetObject("shoe_size") is { } shoe && shoe.Get("min") is ContentJsonNumber lo && shoe.Get("max") is ContentJsonNumber hi && shoe.Get("step") is ContentJsonNumber step)
            {
                if (lo.AsDecimal() > hi.AsDecimal())
                {
                    sink.Add(Diagnostic.Create(DiagnosticCodes.ScenVocabularyInvalid, $"Vocabulary '{definition.Id}': shoe_size has min {lo.Token} above max {hi.Token}.", Where("/shoe_size")));
                }

                if (step.AsDecimal() <= 0)
                {
                    sink.Add(Diagnostic.Create(DiagnosticCodes.ScenVocabularyInvalid, $"Vocabulary '{definition.Id}': the shoe_size step must be positive.", Where("/shoe_size/step")));
                }
            }
        }

        private PersonAttributeVocabulary? ReadVocabulary(string id)
        {
            if (references.Find(id) is not { Kind: "attribute_vocabulary" } found)
            {
                return null;
            }

            var b = found.Body;
            IEnumerable<string> Strings(string name) => b.GetArray(name)?.Items.OfType<ContentJsonString>().Select(s => s.Value) ?? [];
            if (b.GetObject("height_cm") is not { } h || b.GetObject("weight_kg") is not { } w || b.GetObject("shoe_size") is not { } s
                || h.Get("min") is not ContentJsonNumber hMin || h.Get("max") is not ContentJsonNumber hMax
                || w.Get("min") is not ContentJsonNumber wMin || w.Get("max") is not ContentJsonNumber wMax
                || s.Get("min") is not ContentJsonNumber sMin || s.Get("max") is not ContentJsonNumber sMax || s.Get("step") is not ContentJsonNumber sStep
                || sStep.AsDecimal() <= 0)
            {
                return null; // an invalid vocabulary is reported as SFC-SCEN-013 where it is defined
            }

            return new PersonAttributeVocabulary(
                id,
                Strings("eye_colours"),
                Strings("hair_colours"),
                Strings("hairstyles"),
                new IntRange((int)hMin.AsInt64(), (int)hMax.AsInt64()),
                new IntRange((int)wMin.AsInt64(), (int)wMax.AsInt64()),
                new SteppedDecimalRange(sMin.AsDecimal(), sMax.AsDecimal(), sStep.AsDecimal()));
        }

        // ---- proposition (protected information placement, design D14) --------------------------------------------------------------------

        public void Proposition()
        {
            var isProtected = Body.GetString("visibility") == "protected";
            var inProtectedPath = definition.File.StartsWith("protected/", StringComparison.Ordinal);
            if (isProtected && !(inProtectedPath && package.Manifest.PackageType == PackageType.Mystery))
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.ScenProtectedPlacement,
                    $"The protected proposition '{definition.Id}' is in '{definition.File}'. Protected mystery truth lives under a protected entry point of a mystery package, with its own access path (design D14).",
                    Where("/visibility")));
            }
            else if (!isProtected && inProtectedPath)
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.ScenProtectedPlacement,
                    $"The public proposition '{definition.Id}' is in the protected entry point '{definition.File}'. Public and protected content use separate access paths (design D14).",
                    Where("/visibility")));
            }

            CheckTerms();
        }

        /// <summary>
        /// The topic terms of a proposition (task 3.6, Owner decision 2026-12-31, contracts 3.13, <c>SFC-SCEN-036</c>, approved 2027-01-01): each term has at least one word after the same Swedish
        /// normalisation that the topic matcher uses, and no two terms are the same after it. A term only helps to name the topic and grants nothing.
        /// </summary>
        private void CheckTerms()
        {
            if (Body.GetArray("terms") is not { } terms)
            {
                return;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var index = 0;
            foreach (var item in terms.Items)
            {
                var pointer = $"/terms/{index++}";
                if (item is not ContentJsonString text)
                {
                    continue; // the schema layer reports a non-string
                }

                var words = SwedishText.Words(text.Value);
                if (words.IsEmpty)
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.ScenTopicTermInvalid,
                        $"A term of the topic '{definition.Id}' has no word after normalisation. A topic term is one or more Swedish words.",
                        Where(pointer)));
                }
                else if (!seen.Add(string.Join(' ', words)))
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.ScenTopicTermInvalid,
                        $"The topic '{definition.Id}' lists the same term twice after normalisation (case, diacritics other than å, ä and ö, and punctuation do not distinguish terms).",
                        Where(pointer)));
                }
            }
        }

        /// <summary>
        /// Placement of a holding of protected information (Owner decision, task 2.16, contracts 3.11, design D14): an <c>information_entry</c> about a protected
        /// proposition is stored under a protected entry point of a mystery package, like the proposition itself (<c>SFC-SCEN-006</c>). This concerns only where
        /// the holding is stored. It reads no permission, grants no disclosure and the narrative entry and interview path never looks at it. There is no symmetric
        /// rule: a holding of a public proposition is accepted under any entry point, because contracts 3.8 states the symmetry for propositions only.
        /// </summary>
        public void InformationEntry()
        {
            if (Body.GetString("proposition") is not { } proposition || !IsProtected(proposition))
            {
                return;
            }

            if (!(definition.File.StartsWith("protected/", StringComparison.Ordinal) && package.Manifest.PackageType == PackageType.Mystery))
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.ScenProtectedPlacement,
                    $"The information entry '{definition.Id}' holds the protected proposition '{proposition}' and is in '{definition.File}'. A holding of protected information lives under a protected entry point of a mystery package, with its own access path (design D14).",
                    Where("/proposition")));
            }
        }

        // ---- narrative entry and cover story (contracts 3.8) ------------------------------------------------------------------------------

        /// <summary>The entry of this definition for the pair check of the package, or null when the definition does not read.</summary>
        public AccountCandidate? Candidate() => TryBuildEntry(out var entry) ? new AccountCandidate(entry, Body.Get("condition") is not null, Where()) : null;

        public void NarrativeEntry()
        {
            if (!TryBuildEntry(out var entry))
            {
                return;
            }

            Add(NarrativeRules.Check(entry, BuildHeldInformation(entry), Where()));
            CheckSurface(entry);
            if (DialogueContentReader.ReadReplaces(Body) is { } replaces && replaces.Equals(new PniEntryId(definition.Id)))
            {
                sink.Add(Diagnostic.Create(DiagnosticCodes.ScenReplacementInvalid, $"The entry '{definition.Id}' cannot replace itself.", Where("/replaces")));
            }

            if (entry.KnowledgeExemption is { } exemption && references.Find(exemption.Value) is { Kind: "cover_story" } found && ReadCoverStory(found) is { } story)
            {
                var storyWhere = new DiagnosticLocation(found.Sources[0].PackageId, found.Sources[0].Revision, found.Sources[0].File, found.Sources[0].Pointer, found.Id.Value);
                Add(NarrativeRules.CheckExemption(entry, story, p => IsProtected(p.Id.Value), Where("/knowledge_exemption"), storyWhere));
            }
        }

        /// <summary>
        /// The authored surface fragments of an entry (task 3.6, Owner decision 2026-12-31, contracts 3.13, <c>SFC-SCEN-037</c>, approved 2027-01-01): each names an assertion that the entry lists, the
        /// text is Swedish prose and not an identifier, and an assertion has at most one required fragment. A fragment grants no permission and states no fact, and no rule here reads one
        /// as a disclosure permission. An entry without fragments is valid: the planner then carries the assertion as unworded.
        /// </summary>
        private void CheckSurface(PniEntry entry)
        {
            if (Body.GetArray("surface") is not { } surface)
            {
                return;
            }

            var required = new HashSet<Assertion>();
            var index = 0;
            foreach (var item in surface.Items.OfType<ContentJsonObject>())
            {
                var pointer = $"/surface/{index++}";
                if (AuthoredId.Parse(item.GetString("proposition")) is { IsSuccess: true } proposition)
                {
                    var assertion = new Assertion(new PropositionId(proposition.Value), item.GetString("polarity") == "denies" ? Polarity.Denies : Polarity.Affirms);
                    if (!entry.Asserts.Contains(assertion))
                    {
                        sink.Add(Diagnostic.Create(
                            DiagnosticCodes.ScenSurfaceInvalid,
                            $"A surface fragment of the entry '{definition.Id}' words an assertion that the entry does not list. A fragment belongs to one assertion of its own entry.",
                            Where(pointer)));
                    }
                    else if (item.Get("optional") is not ContentJsonBoolean { Value: true } && !required.Add(assertion))
                    {
                        sink.Add(Diagnostic.Create(
                            DiagnosticCodes.ScenSurfaceInvalid,
                            $"The entry '{definition.Id}' has more than one required surface fragment for one assertion. Mark the others optional or remove them.",
                            Where(pointer)));
                    }
                }

                if (item.GetString("text") is { } text && (string.IsNullOrWhiteSpace(text) || AuthoredId.Parse(text).IsSuccess))
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.ScenSurfaceInvalid,
                        $"A surface fragment of the entry '{definition.Id}' is empty or is an identifier. A fragment is Player-safe Swedish prose, never an identifier or a note.",
                        Where(pointer + "/text")));
                }
            }
        }

        /// <summary>
        /// What the person of the entry holds (task 2.16, contracts 3.11): the <c>information_entry</c> definitions of that person in the dependency closure of the
        /// package that defines the entry. Knowledge comes only from these authored definitions (R9.7). A person with none holds nothing, so an assertion that no
        /// exemption permits is a finding (R9.10). Prior statements and authorised change events have no content form yet (contracts 3.11, blocked).
        /// </summary>
        private PniCheckContext BuildHeldInformation(PniEntry entry)
        {
            var knowledge = new KnowledgeState(entry.Person);
            var beliefs = new BeliefState(entry.Person);
            foreach (var held in references.Definitions)
            {
                if (held.Kind != "information_entry"
                    || held.Body.GetString("person") != Body.GetString("person")
                    || !held.Sources.Any(s => references.InClosure(package.Manifest.PackageId, s.PackageId))
                    || AuthoredId.Parse(held.Body.GetString("proposition")) is not { IsSuccess: true } proposition)
                {
                    continue;
                }

                var assertion = new Assertion(new PropositionId(proposition.Value), held.Body.GetString("polarity") == "denies" ? Polarity.Denies : Polarity.Affirms);
                var source = new InformationSource(
                    held.Body.GetString("source") switch
                    {
                        "direct_observation" => InformationSourceKind.DirectObservation,
                        "communication" => InformationSourceKind.Communication,
                        "public_report" => InformationSourceKind.PublicReport,
                        "record" => InformationSourceKind.Record,
                        "inference" => InformationSourceKind.Inference,
                        "prior_experience" => InformationSourceKind.PriorExperience,
                        _ => InformationSourceKind.AuthoredAssignment,
                    },
                    Known.Unknown<TimeKnown>());
                var information = new InformationEntry(assertion, source);
                if (held.Body.GetString("state") == "belief")
                {
                    // The certainty is not part of the content form and the check does not read it.
                    beliefs.Add(new BeliefEntry(information, Certainty.Medium));
                }
                else
                {
                    knowledge.Grant(information, KnowledgeGrant.ByAuthoredAssignment(held.Id));
                }
            }

            return new PniCheckContext(knowledge, beliefs, [], new StatementLog());
        }

        private bool IsProtected(string proposition) => references.Find(proposition) is { Kind: "proposition" } p && p.Body.GetString("visibility") == "protected";

        private static CoverStory? ReadCoverStory(Resolution.ResolvedDefinition found)
        {
            if (found.Body.GetString("entry") is not { } entryText || !AuthoredId.Parse(entryText).IsSuccess)
            {
                return null;
            }

            return new CoverStory(found.Id, AuthoredId.Parse(entryText).Value, ReadAssertions(found.Body.GetArray("covers")));
        }

        private static List<Assertion> ReadAssertions(ContentJsonArray? array)
        {
            var result = new List<Assertion>();
            foreach (var item in array?.Items.OfType<ContentJsonObject>() ?? [])
            {
                if (item.GetString("proposition") is { } text && AuthoredId.Parse(text) is { IsSuccess: true } id)
                {
                    result.Add(new Assertion(new PropositionId(id.Value), item.GetString("polarity") == "denies" ? Polarity.Denies : Polarity.Affirms));
                }
            }

            return result;
        }

        private bool TryBuildEntry(out PniEntry entry)
        {
            entry = null!;
            if (AuthoredId.Parse(Body.GetString("person")) is not { IsSuccess: true } person
                || AuthoredId.Parse(Body.GetString("topic")) is not { IsSuccess: true } topic)
            {
                return false;
            }

            var mode = Body.GetString("mode") switch
            {
                "observation" => AssertionMode.Observation,
                "belief" => AssertionMode.Belief,
                "report" => AssertionMode.Report,
                "intentionally_contrary_to_belief" => AssertionMode.IntentionallyContraryToBelief,
                "omission" => AssertionMode.Omission,
                _ => (AssertionMode?)null,
            };
            if (mode is null)
            {
                return false;
            }

            var contraryTo = (Body.GetArray("contrary_to")?.Items.OfType<ContentJsonString>() ?? [])
                .Select(s => AuthoredId.Parse(s.Value)).Where(p => p.IsSuccess).Select(p => new PropositionId(p.Value)).ToList();
            AuthoredId? exemption = AuthoredId.Parse(Body.GetString("knowledge_exemption")) is { IsSuccess: true } e ? e.Value : null;
            entry = new PniEntry(
                new PniEntryId(definition.Id),
                new Reference<PersonKind>(EntityId.Authored(EntityKind.Person, person.Value)),
                new PropositionId(topic.Value),
                mode.Value,
                Body.GetString("permission") == "withhold" ? DisclosurePermission.Withhold : DisclosurePermission.Disclose,
                Body.GetString("authorship") == "explicitly_allowed_by_mystery" ? PniAuthorship.ExplicitlyAllowedByMystery : PniAuthorship.AuthoredByMystery,
                ReadAssertions(Body.GetArray("asserts")),
                DialogueContentReader.ReadCondition(Body, id => references.Find(id) is { } source && EntityKindNames.TryParse(source.Kind, out var sourceKind) ? sourceKind : null),
                contraryTo,
                knowledgeExemption: exemption,
                statedCertainty: DialogueContentReader.ReadStatedCertainty(Body),
                replaces: DialogueContentReader.ReadReplaces(Body) is { } replaces && !replaces.Equals(new PniEntryId(definition.Id)) ? replaces : null);
            return true;
        }

        // ---- person (contracts 3.7 and 3.9) ------------------------------------------------------------------------------------------------

        public void Person()
        {
            var provenance = Body.GetString("provenance") switch
            {
                "reviewed_generated" => PersonProvenance.ReviewedGenerated,
                "runtime_generated" => PersonProvenance.RuntimeGenerated,
                _ => PersonProvenance.Authored,
            };
            var personId = EntityId.Authored(EntityKind.Person, definition.Id);
            var generatedAttributes = (Body.GetArray("generated_attributes")?.Items.OfType<ContentJsonString>() ?? []).Select(s => s.Value).ToList();

            // Identity versus provenance (3.7). A gen: identity never loads (SFC-REF-006 at the loader), so only the authored-identity rules can fire here.
            Add(IdentityProvenanceRules.Check([new PersonIdentityDeclaration(personId, provenance, true, Where("/provenance"), generatedAttributes)]));
            if (provenance == PersonProvenance.RuntimeGenerated)
            {
                return; // not authored content: the generator attaches its attributes (task 4.9)
            }

            var attributes = Body.GetObject("attributes");
            var unknown = Body.Get("attributes_unknown") is ContentJsonBoolean { Value: true };
            if (attributes is not null && unknown)
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.ScenAttributesAndUnknown,
                    $"Person '{definition.Id}' has an attribute set and also states that its attributes are unknown. Choose one (contracts 3.7).",
                    Where("/attributes_unknown")));
            }

            if (unknown && Body.GetObject("generation") is not null)
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.ScenFixedFactConflictsWithPermission,
                    $"Person '{definition.Id}' states that its attributes are intentionally unknown and also declares generation controls for them. The statement already forbids generating or inferring them (R23.5).",
                    Where("/generation"),
                    [new RelatedLocation("attributes_unknown", Where("/attributes_unknown"))]));
            }

            PersonAttributeVocabulary? vocabulary = null;
            if (attributes is not null)
            {
                if (Body.GetString("vocabulary") is not { } vocabularyId)
                {
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.RefMissing,
                        $"The required reference 'vocabulary' of person '{definition.Id}' is missing. A person with attributes names the vocabulary that defines their allowed values.",
                        Where("/vocabulary")));
                }
                else
                {
                    vocabulary = ReadVocabulary(vocabularyId);
                }
            }

            var semantic = attributes is null ? null : BuildSemanticAttributes(attributes);
            if (semantic is null || vocabulary is not null)
            {
                var record = new PersonAttributeRecord(personId, provenance, semantic, unknown, Where("/attributes"));
                // Without attributes there is no value to compare, so any vocabulary will do for the presence check.
                var effective = vocabulary ?? new PersonAttributeVocabulary(
                    "(none)", [], [], [], new IntRange(0, 0), new IntRange(0, 0), new SteppedDecimalRange(0, 0, 1));
                Add(PersonAttributeRules.Check([record], effective));
            }

            CheckRelevanceDowngrades();
            if (attributes is not null && !unknown)
            {
                CheckControls(attributes, vocabulary, generatedAttributes);
            }
        }

        // ---- generation relevance (contracts 3.9a) -----------------------------------------------------------------------------------------
        // Relevance classifies generation only. Nothing here reads a disclosure permission, a narrative entry or a generation control mode.

        private static GenerationRelevance? ReadRelevance(string? text) => text switch
        {
            "case_relevant" => GenerationRelevance.CaseRelevant,
            "protected" => GenerationRelevance.Protected,
            "background" => GenerationRelevance.Background,
            _ => null,
        };

        private static IEnumerable<RelevanceDeclaration> Declarations(
            ContentJsonObject body, Func<string, DiagnosticLocation> where, RelevanceLevel defaultLevel, RelevanceLevel propertyLevel, string attribute)
        {
            if (ReadRelevance(body.GetString("relevance")) is { } general)
            {
                yield return new RelevanceDeclaration(defaultLevel, general, where("/relevance"));
            }

            if (ReadRelevance(body.GetObject("attribute_relevance")?.GetString(attribute)) is { } specific)
            {
                yield return new RelevanceDeclaration(propertyLevel, specific, where("/attribute_relevance/" + attribute));
            }
        }

        private IEnumerable<RelevanceDeclaration> PersonDeclarations(string attribute) =>
            Declarations(Body, p => Where(p), RelevanceLevel.PersonDefault, RelevanceLevel.Property, attribute);

        private void CheckRelevanceDowngrades()
        {
            foreach (var name in AttributeNames)
            {
                Add(RelevanceRules.CheckNoDowngrade(definition.Id.Value, name, [.. PersonDeclarations(name)]));
            }
        }

        public void CaseRelevance()
        {
            if (references.Find(Body.GetString("person") ?? string.Empty) is not { Kind: "person" } person
                || references.Find(Body.GetString("mystery") ?? string.Empty) is not { Kind: "mystery" } mystery)
            {
                return; // an unresolved or wrongly typed reference is already reported by the reference layer
            }

            var mysteryHere = mystery.Sources.Any(s => s.PackageId == package.Manifest.PackageId.Value && s.Revision == package.Manifest.Revision);
            if (package.Manifest.PackageType != PackageType.Mystery || !mysteryHere)
            {
                sink.Add(Diagnostic.Create(
                    DiagnosticCodes.ScenRelevanceOverlayScope,
                    $"The case-scoped relevance '{definition.Id}' is scoped to mystery '{mystery.Id}', which is not defined in this mystery package. A case-scoped classification lives in the package of the mystery it is scoped to (contracts 3.9a).",
                    Where("/mystery")));
            }

            DiagnosticLocation PersonWhere(string pointer) =>
                new(person.Sources[0].PackageId, person.Sources[0].Revision, person.Sources[0].File, person.Sources[0].Pointer + pointer, person.Id.Value);

            var hasAttributes = person.Body.GetObject("attributes") is not null && person.Body.Get("attributes_unknown") is not ContentJsonBoolean { Value: true };
            var reportedDowngrades = new HashSet<(string?, string?, string?, string)>();
            foreach (var name in AttributeNames)
            {
                var own = Declarations(person.Body, PersonWhere, RelevanceLevel.PersonDefault, RelevanceLevel.Property, name).ToList();
                var overlay = Declarations(Body, p => Where(p), RelevanceLevel.CaseDefault, RelevanceLevel.CaseProperty, name).ToList();
                if (overlay.Count == 0)
                {
                    continue;
                }

                // The overlay reports its own background declarations against the person's declarations and its own (contracts 3.9a). The person's
                // declarations among themselves are reported by the person. A finding between two default-level declarations does not depend on the
                // attribute, so the loop reaches it once per attribute and it is reported once.
                foreach (var finding in RelevanceRules.CheckNoDowngrade(person.Id.Value, name, overlay, applying: own))
                {
                    if (reportedDowngrades.Add((finding.Subject.Pointer, finding.Related[0].Location.File, finding.Related[0].Location.Pointer, finding.Message)))
                    {
                        sink.Add(finding);
                    }
                }

                var wasRequired = RelevanceRules.RequiresControl(RelevanceRules.Effective(own));
                var isRequired = RelevanceRules.RequiresControl(RelevanceRules.Effective([.. own, .. overlay]));
                if (hasAttributes && isRequired && !wasRequired && person.Body.GetObject("generation")?.Get(name) is null)
                {
                    var raised = overlay.OrderByDescending(d => d.Relevance).First();
                    sink.Add(Diagnostic.Create(
                        DiagnosticCodes.ScenControlRequired,
                        $"{person.Id} {name} is effectively {(RelevanceRules.Effective([.. own, .. overlay]) == GenerationRelevance.Protected ? "protected" : "case-relevant")} in mystery '{mystery.Id}' (case-scoped relevance) and has no explicit generation control. Permission to generate is never inferred from missing data (R23.3).",
                        raised.Where,
                        [new RelatedLocation("person", PersonWhere(string.Empty))]));
                }
            }
        }
        private void CheckControls(ContentJsonObject attributes, PersonAttributeVocabulary? vocabulary, List<string> generatedAttributes)
        {
            var controls = Body.GetObject("generation");
            foreach (var name in AttributeNames)
            {
                var kind = name switch
                {
                    "birth" => ControlledValueKind.Date,
                    "height_cm" or "weight_kg" or "shoe_size" => ControlledValueKind.Number,
                    _ => ControlledValueKind.Text,
                };
                var (state, values) = ReadSlot(attributes.GetObject(name), kind);
                var control = ReadControl(controls?.GetObject(name));
                var (allowed, rangeMin, rangeMax) = Limits(name, vocabulary);
                var required = RelevanceRules.RequiresControl(RelevanceRules.Effective(PersonDeclarations(name)));
                Add(GenerationControlRules.Check(new ControlledProperty(
                    definition.Id.Value,
                    name,
                    kind,
                    state,
                    values,
                    generatedAttributes.Contains(name),
                    control,
                    required,
                    Where("/attributes/" + name),
                    controls?.Get(name) is null ? null : Where("/generation/" + name),
                    allowed,
                    rangeMin,
                    rangeMax)));
            }
        }

        private static (IReadOnlySet<string>? Allowed, decimal? Min, decimal? Max) Limits(string name, PersonAttributeVocabulary? v) => (name, v) switch
        {
            (_, null) => (null, null, null),
            ("eye_colour", _) => (v.EyeColours, null, null),
            ("hair_colour", _) => (v.HairColours, null, null),
            ("hairstyle", _) => (v.Hairstyles, null, null),
            ("height_cm", _) => (null, v.HeightCm.Min, v.HeightCm.Max),
            ("weight_kg", _) => (null, v.WeightKg.Min, v.WeightKg.Max),
            ("shoe_size", _) => (null, v.ShoeSize.Min, v.ShoeSize.Max),
            _ => (null, null, null),
        };

        private static GenerationControl? ReadControl(ContentJsonObject? control)
        {
            if (control is null)
            {
                return null;
            }

            var mode = control.GetString("mode") switch
            {
                "fixed" => GenerationMode.Fixed,
                "constrained" => GenerationMode.Constrained,
                "generated" => GenerationMode.Generated,
                "excluded" => GenerationMode.Excluded,
                "intentionally_absent" => GenerationMode.IntentionallyAbsent,
                _ => GenerationMode.IntentionallyUnknown,
            };
            GenerationConstraint? constraint = null;
            if (control.GetObject("constraint") is { } c)
            {
                constraint = new GenerationConstraint(
                    c.GetArray("allowed")?.Items.OfType<ContentJsonString>().Select(s => s.Value).ToList(),
                    (c.Get("min") as ContentJsonNumber)?.AsDecimal(),
                    (c.Get("max") as ContentJsonNumber)?.AsDecimal(),
                    DateOf(c.GetString("from")),
                    DateOf(c.GetString("to")));
            }

            return new GenerationControl(mode, constraint);
        }

        private static CivilDate? DateOf(string? text) => text is not null && CivilDateText.TryParse(text, out var date, out _, out _) ? date : null;

        // ---- Known<T> slots ----------------------------------------------------------------------------------------------------------------

        private static (KnownState State, IReadOnlyList<object> Values) ReadSlot(ContentJsonObject? slot, ControlledValueKind kind)
        {
            if (slot is null)
            {
                return (KnownState.Unknown, []);
            }

            object? One(ContentJsonValue? value) => kind switch
            {
                ControlledValueKind.Text => (value as ContentJsonString)?.Value,
                ControlledValueKind.Number => (value as ContentJsonNumber)?.AsDecimal(),
                _ => (value as ContentJsonString) is { } s && CivilDateText.TryParse(s.Value, out var d, out _, out _) ? d : null,
            };

            if (slot.Get("known") is { } known)
            {
                return One(known) is { } v ? (KnownState.Known, [v]) : (KnownState.Unknown, []);
            }

            if (slot.Get("around") is { } around)
            {
                return One(around) is { } v ? (KnownState.Approximate, [v]) : (KnownState.Unknown, []);
            }

            if (slot.GetArray("between") is { } between)
            {
                return (KnownState.Approximate, between.Items.Select(One).OfType<object>().ToList());
            }

            if (slot.Get("described") is not null)
            {
                return (KnownState.Approximate, []);
            }

            return slot.Get("absent") is not null ? (KnownState.Absent, []) : (KnownState.Unknown, []);
        }

        private static SemanticAttributes BuildSemanticAttributes(ContentJsonObject a) =>
            new(
                Slot(a.GetObject("birth"), value => value is ContentJsonString s && CivilDateText.TryParse(s.Value, out var d, out _, out _) ? (true, d) : (false, default)),
                Slot(a.GetObject("height_cm"), Integer),
                Slot(a.GetObject("weight_kg"), Integer),
                Slot(a.GetObject("eye_colour"), Text),
                Slot(a.GetObject("hair_colour"), Text),
                Slot(a.GetObject("hairstyle"), Text),
                Slot(a.GetObject("shoe_size"), value => value is ContentJsonNumber n ? (true, n.AsDecimal()) : (false, default)));

        private static (bool, int) Integer(ContentJsonValue value) => value is ContentJsonNumber n && n.IsIntegerToken ? (true, (int)n.AsInt64()) : (false, default);

        private static (bool, string) Text(ContentJsonValue value) => value is ContentJsonString s ? (true, s.Value) : (false, string.Empty);

        private static Known<T> Slot<T>(ContentJsonObject? slot, Func<ContentJsonValue, (bool Ok, T Value)> read)
        {
            if (slot is null)
            {
                return Known.Unknown<T>();
            }

            if (slot.Get("known") is { } known)
            {
                return read(known) is { Ok: true } v ? Known.Of(v.Value) : Known.Unknown<T>();
            }

            if (slot.Get("around") is { } around)
            {
                return read(around) is { Ok: true } v ? Known.Approximately(Approximation<T>.Around(v.Value)) : Known.Unknown<T>();
            }

            if (slot.GetArray("between") is { Items.Count: 2 } between && read(between.Items[0]) is { Ok: true } lower && read(between.Items[1]) is { Ok: true } upper)
            {
                return Known.Approximately(Approximation<T>.Between(lower.Value, upper.Value));
            }

            if (slot.GetString("described") is { } text)
            {
                return Known.Approximately(Approximation<T>.Described(text));
            }

            return slot.Get("absent") is not null ? Known.Absent<T>() : Known.Unknown<T>();
        }
    }
}
