namespace StadensFall.Application.Waiting;

/// <summary>
/// The seam for open decision OD-14a (how world time behaves while the Player awaits a player-facing response, R57.9 to R57.11). The clock host asks
/// the policy for the game time to add for waiting. No policy is chosen in this task: <see cref="NullAwaitedResponseTimePolicy"/> adds none, and the
/// choice is made at task 6.3 with Owner approval.
/// <para>
/// Inputs: the <paramref name="state"/> the orchestrator published, the <paramref name="elapsed"/> technical time of the wait (the frame or wait
/// length that candidate policies A and C of the design need), and the <paramref name="declaredDuration"/> that the activity itself declares
/// through an explicit duration rule (R57.5). Property 15 and R41.5 require that waiting as such adds no game time, so every implementation must
/// derive the advance only from the activity's declared duration and the activity rate, never from provider latency or hardware speed
/// (design section 3). The conformance template of the Testing Strategy checks this by replaying one trace under several latency schedules.
/// </para>
/// <para>
/// The design sketches a richer <c>ClockDirective</c> result (continue, hold, budget, assigned duration). That shape is not introduced here: it
/// belongs to 6.1 and 6.3 and would fix semantics that OD-14a leaves open. The elapsed technical time is an input to a policy only. It never
/// advances game time by itself, and the final awaited-interview policy is OD-14a (task 6.3).
/// </para>
/// </summary>
public interface IAwaitedResponseTimePolicy
{
    GameTimeAdvance AdvanceFor(AwaitState state, TechnicalDuration elapsed, GameTimeAdvance declaredDuration);
}

/// <summary>The policy that adds no game time for any input. It is the only policy until OD-14a is decided (task 6.3).</summary>
public sealed class NullAwaitedResponseTimePolicy : IAwaitedResponseTimePolicy
{
    public static NullAwaitedResponseTimePolicy Instance { get; } = new();

    public GameTimeAdvance AdvanceFor(AwaitState state, TechnicalDuration elapsed, GameTimeAdvance declaredDuration) => GameTimeAdvance.Zero;
}
