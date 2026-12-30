namespace StadensFall.Core.Investigation;

/// <summary>
/// Marks a type or member that carries information the Player created or that is explicitly authorised for the Player (for example a future
/// Player-created suspect list, which is a Player note and not engine-generated metadata). It is the only way past the player-projection safety test's
/// forbidden-name scan, which targets hidden engine metadata (relevance, importance, ranking, suspect or solution labels). The exemption covers the
/// name check only for the marked type or member itself. It never overrides <see cref="Information.NotForPlayerProjectionAttribute"/>, the forbidden
/// type list, or the ban on <c>History&lt;T&gt;</c>. Using it needs a reviewed reason in the declaring comment, and the Journal rule that it must not
/// list only the relevant persons or generate a suspect list (R27.5) still applies.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method | AttributeTargets.Parameter, AllowMultiple = false)]
public sealed class PlayerAuthoredContentAttribute : Attribute
{
}
