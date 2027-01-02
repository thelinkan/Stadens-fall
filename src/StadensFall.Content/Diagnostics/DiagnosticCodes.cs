namespace StadensFall.Content.Diagnostics;

/// <summary>
/// Diagnostic codes of content contracts section 9.2 that tasks up to 2.8 use. The table is extended by later tasks without renumbering.
/// Codes are strings of the form <c>SFC-&lt;LAYER&gt;-&lt;nnn&gt;</c>.
/// </summary>
public static class DiagnosticCodes
{
    public const string FileBadEncoding = "SFC-FILE-001";
    public const string FileSyntax = "SFC-FILE-002";
    public const string FileDuplicateMember = "SFC-FILE-003";
    public const string FileLimitExceeded = "SFC-FILE-004";
    public const string FileUnsafePath = "SFC-FILE-005";
    public const string FileNotNfc = "SFC-FILE-006";
    public const string FileNotCanonical = "SFC-FILE-007";
    public const string FileIntegrityMismatch = "SFC-FILE-008";
    public const string FileMissingOrUnlisted = "SFC-FILE-009";
    public const string FileMissingManifestOrNestedRoot = "SFC-FILE-010";
    public const string FileLink = "SFC-FILE-011";

    public const string SchemaViolation = "SFC-SCHEMA-001";
    public const string SchemaUnsupportedVersion = "SFC-SCHEMA-002";
    public const string SchemaNullOrUnknownMember = "SFC-SCHEMA-003";
    public const string SchemaInvalidIdentifier = "SFC-SCHEMA-004";
    public const string SchemaInvalidTime = "SFC-SCHEMA-005";
    public const string SchemaTimeOutOfRange = "SFC-SCHEMA-006";
    public const string SchemaOffsetMismatch = "SFC-SCHEMA-007";
    public const string SchemaNonexistentLocalTime = "SFC-SCHEMA-008";
    public const string SchemaInvalidInterval = "SFC-SCHEMA-009";
    public const string SchemaNumberForm = "SFC-SCHEMA-010";

    public const string RefMissing = "SFC-REF-001";
    public const string RefWrongKind = "SFC-REF-002";

    /// <summary>
    /// Contracts 3.2 and 9.2 (Owner decision of task 2.10): a reference names an identifier that is defined more than once, so it matches more than one definition.
    /// One finding per reference, naming every conflicting definition. The duplicate definitions themselves stay <see cref="RefDuplicateDefinition"/>.
    /// </summary>
    public const string RefAmbiguous = "SFC-REF-003";

    public const string RefDuplicateDefinition = "SFC-REF-004";
    public const string RefReservedNamespace = "SFC-REF-005";
    public const string RefGeneratedIdentity = "SFC-REF-006";
    public const string RefOptionalAbsent = "SFC-REF-007";

    /// <summary>Contracts 4.3: an identifier of the declared-compatible earlier revision is missing, or has another kind, in this revision.</summary>
    public const string RefIdentifierChangedKind = "SFC-REF-008";

    /// <summary>Contracts 3.7, assigned at task 2.9: an authored identity on an entity whose provenance is <c>RuntimeGenerated</c>.</summary>
    public const string RefAuthoredIdentityRuntimeProvenance = "SFC-REF-009";

    /// <summary>Contracts 3.7, assigned at task 2.9: a <c>gen:</c> identity on an entity whose provenance is not <c>RuntimeGenerated</c>.</summary>
    public const string RefGeneratedIdentityWrongProvenance = "SFC-REF-010";

    /// <summary>Contracts 3.7, assigned at task 2.9: a template identifier used where an entity identifier is required.</summary>
    public const string RefTemplateUsedAsEntity = "SFC-REF-011";

    public const string DepMissing = "SFC-DEP-001";
    public const string DepNoSatisfyingRevision = "SFC-DEP-002";
    public const string DepConflictingConstraints = "SFC-DEP-003";
    public const string DepCycle = "SFC-DEP-004";
    public const string DepUnsupportedCapability = "SFC-DEP-005";
    public const string DepEngineVersion = "SFC-DEP-006";
    public const string DepDigestMismatch = "SFC-DEP-007";
    public const string DepRevisionUnavailable = "SFC-DEP-008";

    /// <summary>Contracts 4.3: the declared <c>backward_compatible_since</c> is not verified by the published revisions.</summary>
    public const string DepCompatibilityNotVerified = "SFC-DEP-009";

    /// <summary>Assigned at task 2.9: a typed behaviour needs a capability that the manifest does not list in <c>required_capabilities</c>.</summary>
    public const string DepBehaviourCapabilityNotDeclared = "SFC-DEP-010";

    /// <summary>Contracts 4.6 and 7.9 (task 2.18, round 2, approved by the Owner): a Content_Lock records a temporal policy version or a TZDB version that the running implementation does not support. There is no silent fallback.</summary>
    public const string DepUnsupportedTemporalPolicy = "SFC-DEP-011";

    /// <summary>Contracts 4.6 and 9.2 (task 2.18, round 2, approved by the Owner): an applied dependency recorded in a Content_Lock matches no dependency declared by the locked package, or an optional one whose target is locked at a revision that does not satisfy the declared range. The lock is inconsistent and unusable.</summary>
    public const string DepRecordedEdgeInconsistent = "SFC-DEP-012";

    public const string HistMissingWindow = "SFC-HIST-001";
    public const string HistDeadlineNotAfterStart = "SFC-HIST-002";
    public const string HistSuccessorNotAfterPredecessor = "SFC-HIST-003";
    public const string HistDuplicateOrUnlistedEntry = "SFC-HIST-004";
    public const string HistInvalidSequence = "SFC-HIST-005";
    public const string HistSequenceNotAppendOnly = "SFC-HIST-006";
    /// <summary>Contracts 8.4 rule 7 and 9.2 (task 2.18, R20.6): a package correction would change a deadline that a Content_Lock has locked. The locked revision and deadline are kept.</summary>
    public const string HistLockedDeadlineChanged = "SFC-HIST-007";
    public const string HistSupportedRevisionsShrank = "SFC-HIST-008";

    /// <summary>Contracts 8.7 and 9.2 (task 2.18): a campaign revision cannot be adopted by the career at the transition. The message names the locked revision, the candidate and the cause.</summary>
    public const string HistCampaignNotAdoptable = "SFC-HIST-009";

    /// <summary>Contracts 8.4a and 9.2 (task 2.18, round 2, approved by the Owner): the locked revision of the active mystery's package is not among the supported revisions of its entry in the locked campaign.</summary>
    public const string HistRevisionNotSupported = "SFC-HIST-010";

    /// <summary>Contracts 8.4a and 9.2 (task 2.18, round 2, approved by the Owner): the active mystery of a Content_Lock is not an entry (with its package) of the locked campaign revision.</summary>
    public const string HistActiveMysteryNotInSequence = "SFC-HIST-011";

    /// <summary>Assigned at task 2.9 (contracts 3.8): <c>ContraryTo</c> on an entry that is not an authored lie.</summary>
    public const string ScenContraryToWithoutLie = "SFC-SCEN-001";

    /// <summary>Assigned at task 2.9 (contracts 3.8): <c>KnowledgeExemption</c> on an entry of mode Observation.</summary>
    public const string ScenExemptionOnObservation = "SFC-SCEN-002";

    /// <summary>Assigned at task 2.9 (contracts 3.8): a finding of <c>PniConsistency</c> (R9.10).</summary>
    public const string ScenPniInconsistent = "SFC-SCEN-003";

    /// <summary>Assigned at task 2.9 (contracts 3.7): a person without a semantic attribute set that is not explicitly marked Unknown.</summary>
    public const string ScenPersonWithoutAttributes = "SFC-SCEN-010";

    /// <summary>Assigned at task 2.9 (contracts 3.7): a known attribute value outside the content-defined vocabulary.</summary>
    public const string ScenAttributeOutsideVocabulary = "SFC-SCEN-011";

    /// <summary>Contracts 3.8, task 2.9: a KnowledgeExemption (cover story) does not cover every assertion of its entry.</summary>
    public const string ScenExemptionNotCoveringAssertions = "SFC-SCEN-004";

    /// <summary>Contracts 3.8, task 2.9: an entry with a KnowledgeExemption asserts a protected proposition. An exemption never bypasses protected information.</summary>
    public const string ScenExemptionBypassesProtected = "SFC-SCEN-005";

    /// <summary>Contracts 3.8, design D14, task 2.9: a protected proposition outside a protected entry point of a mystery package, or a public one inside it.</summary>
    public const string ScenProtectedPlacement = "SFC-SCEN-006";

    /// <summary>Contracts 3.8, task 2.9: a cover story is not scoped to the one entry that uses it, or covers assertions that the entry does not list.</summary>
    public const string ScenCoverStoryScope = "SFC-SCEN-007";

    /// <summary>Contracts 3.7, task 2.9: a person carries both an attribute set and the statement that the attributes are unknown.</summary>
    public const string ScenAttributesAndUnknown = "SFC-SCEN-012";

    /// <summary>Contracts 3.7, task 2.9: a content-defined attribute vocabulary is itself invalid (range with min above max, step not positive).</summary>
    public const string ScenVocabularyInvalid = "SFC-SCEN-013";

    /// <summary>Contracts 3.9 (R23): a Fixed control on a property without a value.</summary>
    public const string ScenFixedWithoutValue = "SFC-SCEN-020";

    /// <summary>Contracts 3.9 (R23): a Constrained control whose constraint is invalid.</summary>
    public const string ScenInvalidConstraint = "SFC-SCEN-021";

    /// <summary>Contracts 3.9 (R23): an Excluded or IntentionallyUnknown property that carries a generated value.</summary>
    public const string ScenGeneratedValueForbidden = "SFC-SCEN-022";

    /// <summary>Contracts 3.9 (R23): an IntentionallyUnknown property whose value is not Known.Unknown.</summary>
    public const string ScenIntentionallyUnknownHasValue = "SFC-SCEN-023";

    /// <summary>Contracts 3.9 (R23.5): a fixed fact and a generation permission conflict.</summary>
    public const string ScenFixedFactConflictsWithPermission = "SFC-SCEN-024";

    /// <summary>Contracts 3.9 (R23.3): a case-relevant or protected property without an explicit generation control.</summary>
    public const string ScenControlRequired = "SFC-SCEN-025";
    /// <summary>Contracts 3.9, Owner decision 2026-12-28 (relevance): a more specific or case-scoped <c>background</c> classification would downgrade a <c>protected</c> one.</summary>
    public const string ScenRelevanceDowngrade = "SFC-SCEN-026";
    /// <summary>Contracts 3.9 (R23.1): an <c>intentionally_absent</c> property whose value is not the explicit absence <c>Known.Absent</c>.</summary>
    public const string ScenIntentionallyAbsentHasNoAbsence = "SFC-SCEN-027";
    /// <summary>Contracts 3.9a: a <c>case_relevance</c> overlay that is not scoped to a mystery defined in its own package, or names a person without attributes to classify.</summary>
    public const string ScenRelevanceOverlayScope = "SFC-SCEN-028";

    // Task 2.28 (OD-09, contracts 3.12): the scenario-rule model of the Case_Evaluator. Approved by the Owner 2026-12-30. Placement of the three
    // kinds reuses SFC-SCEN-006 (the documented meaning is extended, as at contracts 3.11). Checks 7 (structural part), 8 and 12 of contracts 3.12 are scheduled: see the tracker.

    /// <summary>(Task 2.28, approved 2026-12-30; contracts 3.12 check 2): a <c>case_evaluation</c> whose mystery is not defined in its own package, or a mystery with more than one <c>case_evaluation</c>.</summary>
    public const string ScenEvaluationScope = "SFC-SCEN-030";

    /// <summary>(Task 2.28, approved 2026-12-30; contracts 3.12 checks 4 and 5): a malformed evidence item, origin dependency or case evaluation: a reused identifier, a relation stated twice or both supporting and contradicting, an <c>independent_of</c> that names itself or another combination's requirement, an empty trigger or an effect that does not fit its target, a rule or note naming an unknown combination or requirement, an area on an archive-entry origin, or two dependencies for one origin.</summary>
    public const string ScenEvaluationInvalid = "SFC-SCEN-031";

    /// <summary>(Task 2.28, approved 2026-12-30; contracts 3.12 check 6): <c>derived_from</c> or <c>origin_dependency</c> forms a cycle.</summary>
    public const string ScenEvaluationDerivationCycle = "SFC-SCEN-032";

    /// <summary>(Task 2.28, approved 2026-12-30; contracts 3.12 check 7, structural part): a requirement or combination cannot be satisfied by any authored item set, or an <c>independent_of</c> pair needs items of different root origins that do not exist.</summary>
    public const string ScenEvaluationUnattainable = "SFC-SCEN-033";

    /// <summary>(Task 2.28, approved 2026-12-30; contracts 3.12 check 9, a warning): a counter-evidence trigger that no authored item can satisfy (a dead rule).</summary>
    public const string ScenEvaluationDeadRule = "SFC-SCEN-034";

    /// <summary>(Task 2.28, approved 2026-12-30; contracts 3.12 check 10, interpretation (c), severity error: every supplementation combination applies only to the correct suspect, so a request for supplementation would reveal that the suspect is correct (OD-09 decision 1).</summary>
    public const string ScenEvaluationCorrectnessOracle = "SFC-SCEN-035";

    // Task 3.6 (contracts 3.13, Owner decision 2026-12-31 on the content extension). The codes SFC-SCEN-036 and SFC-SCEN-037 were approved by the Owner on 2027-01-01.

    /// <summary>(Task 3.6, approved 2027-01-01; contracts 3.13): a topic term of a <c>proposition</c> that has no word after Swedish normalisation, or two terms of one proposition that are the same after it.</summary>
    public const string ScenTopicTermInvalid = "SFC-SCEN-036";

    /// <summary>(Task 3.6, approved 2027-01-01; contracts 3.13): a malformed <c>surface</c> fragment of a <c>narrative_entry</c>: it words an assertion that the entry does not list, more than one required fragment for one assertion, or a text that is empty or an identifier.</summary>
    public const string ScenSurfaceInvalid = "SFC-SCEN-037";

    /// <summary>(Follow-up A to tasks 3.6 to 3.9, Owner decision 2027-01-01; contracts 3.13, approved by the Owner 2027-01-01, second round): two accounts of one person, at least one an authored lie, that contradict each other demonstrably (the same proposition with opposite polarity, or one contrary to a proposition that the other asserts). Task 3.12 makes it condition-aware (a pair is not reported when an authored change of account separates it or one of the two can never apply) and extends it to the dependency closure.</summary>
    public const string ScenContradictoryAccounts = "SFC-SCEN-038";

    // Task 3.12 (contracts 3.13, Owner decision 2027-01-01 on the condition language). SFC-SCEN-039 and SFC-SCEN-040 were approved by the Owner on 2027-01-01. SFC-SCEN-041 is PROPOSED.

    /// <summary>(Task 3.12, approved 2027-01-01; contracts 3.13): the <c>condition</c> of a <c>narrative_entry</c> that is outside the limits of the closed condition language (more than 3 levels, 16 nodes or 8 operands, fewer than 2 operands of an all or any, or an operand twice).</summary>
    public const string ScenConditionInvalid = "SFC-SCEN-039";

    /// <summary>(Task 3.12, approved 2027-01-01; contracts 3.13): a <c>prior_statement</c> or <c>presented_statement</c> condition that names the entry itself, an entry of another person, or an account of which no statement can ever be made (a withholding, a cycle), so that the entry could never apply.</summary>
    public const string ScenPriorStatementInvalid = "SFC-SCEN-040";

    /// <summary>(Task 3.12, PROPOSED; contracts 3.13): an invalid <c>replaces</c> of a <c>narrative_entry</c>: it names the entry itself, an entry of another person or of another topic, it is on an entry that asserts nothing or has no condition of its own, or the replacements form a cycle.</summary>
    public const string ScenReplacementInvalid = "SFC-SCEN-041";

    /// <summary>The layer encoded in a code (<c>SFC-FILE-001</c> gives <see cref="DiagnosticLayer.File"/>).</summary>
    public static DiagnosticLayer LayerOf(string code)
    {
        var parts = code.Split('-');
        if (parts.Length != 3 || parts[0] != "SFC")
        {
            throw new ArgumentException($"'{code}' is not a diagnostic code of the form SFC-<LAYER>-<nnn>.", nameof(code));
        }

        return parts[1] switch
        {
            "FILE" => DiagnosticLayer.File,
            "SCHEMA" => DiagnosticLayer.Schema,
            "REF" => DiagnosticLayer.Ref,
            "DEP" => DiagnosticLayer.Dep,
            "HIST" => DiagnosticLayer.Hist,
            "SCEN" => DiagnosticLayer.Scen,
            "WORLD" => DiagnosticLayer.World,
            "SAVE" => DiagnosticLayer.Save,
            _ => throw new ArgumentException($"Unknown diagnostic layer in '{code}'.", nameof(code)),
        };
    }

    /// <summary>Default severity from the table of contracts 9.2. <c>SFC-FILE-007</c> is a warning here (an error in the Release profile, applied by the caller).</summary>
    public static DiagnosticSeverity DefaultSeverity(string code) => code switch
    {
        FileNotCanonical => DiagnosticSeverity.Warning,
        RefOptionalAbsent => DiagnosticSeverity.Info,
        ScenEvaluationDeadRule => DiagnosticSeverity.Warning,
        _ => DiagnosticSeverity.Error,
    };
}
