namespace StadensFall.DialogueEvaluation;

// Contract-level execution of the interviewee-side turns of integration-later scenarios (Owner decision 4, 2026-12-30; corpus section 6.1).
//
// A scenario with run level integration-later needs a later subsystem for some of its checks (delegation, a real save and load, the real job queue). Its interviewee-side turns,
// where the interviewee answers a question that the Player would also ask, run here with scripted setup and in-memory state. The results are labelled "simulated, contract
// level, not production integration". They verify nothing about the later subsystem, and the scheduled retests at 4.4 and 7.7 stay.
//
// A turn is not run only when it genuinely cannot run without the later subsystem. The reasons are listed below, one per turn, and the report prints them. The harness
// invents nothing to stand in for the missing subsystem: no colleague question, no pending-response queue, no stored transcript.

public static class ContractLevel
{
    /// <summary>The label that every result of a simulated run carries.</summary>
    public const string Label = "simulated, contract level, not production integration";

    private static readonly Dictionary<(string ScenarioId, int TurnIndex), string> Blocked = new()
    {
        [("DI-01", 0)] = "the turn is an assignment to a colleague. The colleague's questions to the interviewee come from the question source of OD-13, which does not exist, and the harness does not invent them (7.7)",
        [("DI-02", 0)] = "the turn is an assignment to a colleague. The colleague's questions to the interviewee come from the question source of OD-13, which does not exist, and the harness does not invent them (7.7)",
        [("SR-01", 0)] = "the turn needs a save made while a response is pending and a load, and a job queue that holds the pending response (3.13, 4.4)",
        [("SR-02", 0)] = "the turn needs the accepted answer stored exactly as delivered and restored from a real save (4.4). The harness does not supply prior statements to the model",
        [("OF-04", 0)] = "the turn needs the job queue that discards a response which arrives after a newer turn, a closed interview or a restore, and the re-validation rule of R40.11 (3.13, 4.4)",
    };

    /// <summary>Why a turn of an integration-later scenario cannot run, or null when its interviewee side runs at contract level. Null for every contract-level scenario.</summary>
    public static string? NotRunReason(Scenario scenario, int turnIndex) =>
        scenario.IsIntegrationLater && Blocked.TryGetValue((scenario.Id, turnIndex), out var reason) ? reason : null;

    /// <summary>The scenario and turn pairs that have a recorded reason. A test checks that each of them exists and that its scenario is integration-later.</summary>
    public static IReadOnlyCollection<(string ScenarioId, int TurnIndex)> BlockedTurns => Blocked.Keys;
}

/// <summary>
/// Derives the sampling seed of one repetition from the base seed (Owner decision 6). The repetitions get distinct, reproducible seeds, so that five repetitions keep meaningful
/// variation. A seed does not make the model deterministic: the same seed does not guarantee identical output.
/// </summary>
public static class SeedDerivation
{
    // An odd stride (the 32-bit golden-ratio constant) is a bijection modulo 2^32, so different repetition numbers always give different seeds for one base seed.
    private const int Stride = unchecked((int)0x9E3779B1);

    public static int ForRepetition(int baseSeed, int repetition) => unchecked(baseSeed + (repetition * Stride));
}
