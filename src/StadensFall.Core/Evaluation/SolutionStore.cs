using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Core.Evaluation;

/// <summary>
/// The authored solution of one Mystery (R32.3). Protected mystery truth: it is held only by a <see cref="SolutionStore"/> and is shown only through a
/// <see cref="SolutionReveal"/> after a successful investigation. The full protected-truth authoring model is M07, so the text is opaque here.
/// </summary>
[NotForPlayerProjection]
public sealed record Solution
{
    public Solution(AuthoredId mystery, string text)
    {
        ArgumentNullException.ThrowIfNull(mystery);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Mystery = mystery;
        Text = text;
    }

    public AuthoredId Mystery { get; }

    public string Text { get; }
}

/// <summary>What the Player may view after a successful investigation, on request and never automatically (R32.3). The one deliberate disclosure of the solution.</summary>
public sealed record SolutionReveal(string Text);

/// <summary>The unlock state that a save keeps and a restore replaces. It holds no solution text.</summary>
[NotForPlayerProjection]
public sealed record SolutionStoreState(bool Unlocked);

/// <summary>
/// The Solution store (design section 8, R32.3 to R32.6). It holds the solution of the <b>active</b> Mystery only, so it can never include a future Mystery (R32.5). It is
/// separate from every projection, and it is <b>locked until a <see cref="OutcomeKind.Successful"/> evaluation outcome unlocks it</b>. Rejected and supplementation outcomes, a
/// failed or closed case, a confession and a retry never unlock it (R32.6). The unlock state is part of the state that a restore replaces: restoring the Case_Start_Backup locks
/// it again unconditionally (R32.4), and restoring a save returns the state that the save captured.
/// </summary>
[NotForPlayerProjection]
public sealed class SolutionStore
{
    private readonly Solution _solution;
    private bool _unlocked;

    /// <summary>A store for the active Mystery's solution. It starts locked.</summary>
    public SolutionStore(Solution solution)
    {
        ArgumentNullException.ThrowIfNull(solution);
        _solution = solution;
    }

    public bool IsUnlocked => _unlocked;

    /// <summary>Unlocks the store when, and only when, the outcome is <see cref="OutcomeKind.Successful"/>. Returns true when the store is unlocked afterwards.</summary>
    public bool UnlockFor(EvaluationOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.Kind == OutcomeKind.Successful)
        {
            _unlocked = true;
        }

        return _unlocked;
    }

    /// <summary>The solution for voluntary viewing, or null in every state except after a successful outcome.</summary>
    public SolutionReveal? Reveal() => _unlocked ? new SolutionReveal(_solution.Text) : null;

    /// <summary>The state that a save keeps.</summary>
    public SolutionStoreState Capture() => new(_unlocked);

    /// <summary>Restores a state that <see cref="Capture"/> returned for this store (for example when a save is loaded).</summary>
    public void Restore(SolutionStoreState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _unlocked = state.Unlocked;
    }

    /// <summary>Restores the Case_Start_Backup: the store is locked again, whatever it was before (R32.4). A backup is taken before the investigation, so it never holds an unlocked solution.</summary>
    public void RestoreCaseStartBackup() => _unlocked = false;
}
