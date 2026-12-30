using StadensFall.Core.Information;

namespace StadensFall.Core.Investigation;

/// <summary>
/// The statements that the Player has legitimately heard or acquired, and may therefore present to a character (R9.2, R9.4). The statement log
/// also holds statements that the Player has never seen, so the log is never a source of presentable statements: presentation requires that the
/// statement id is in this set, and a statement outside it is rejected exactly like one that does not exist (no existence leak).
/// <para>
/// At M01 the set is filled only by explicit setup (tests or authored scenario setup) through <see cref="Learn"/>. The interview implementation
/// (task 3.10, which commits statements and stores transcripts, and task 7.5, the in-world interview) calls <see cref="Learn"/> when a statement is
/// made in the Player's presence or is acquired in a transcript record. Nothing else adds to it.
/// </para>
/// </summary>
[NotForPlayerProjection]
public sealed class PlayerKnownStatements
{
    private readonly HashSet<StatementId> _known = [];

    /// <summary>Adds a statement that the Player has legitimately heard or acquired. Adding it twice has no further effect.</summary>
    public void Learn(StatementId statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        _known.Add(statement);
    }

    public bool Knows(StatementId statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        return _known.Contains(statement);
    }
}
