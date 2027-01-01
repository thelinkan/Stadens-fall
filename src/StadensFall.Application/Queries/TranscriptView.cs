using System.Collections.Immutable;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;

namespace StadensFall.Application.Queries;

/// <summary>One line of a transcript: what the Player said or what the interviewee answered, exactly as it was delivered (R42.2). Text only.</summary>
public sealed record TranscriptLine(bool FromPlayer, string Text);

/// <summary>One committed turn of a transcript as the Player sees it: when, and the lines in order.</summary>
public sealed record TranscriptTurnView(WorldInstant At, IReadOnlyList<TranscriptLine> Lines)
{
    /// <summary>The lines, as a copy (a later change of the caller's list cannot change the view).</summary>
    public IReadOnlyList<TranscriptLine> Lines { get; } = ImmutableArray.CreateRange(Lines);
}

/// <summary>
/// The transcript of the interviews with one person as the Player sees it (task 3.10, R42.1, R42.2, R42.4). It carries time, the Player's words and the delivered answers exactly, and nothing
/// internal: no statement identifier, no entry, no assertion mode, no delivery kind, no truth value and no relevance label. It is built only from committed turns, so a rejected, discarded or
/// technical-state answer is never in it, and it is a copy of what was stored: nothing is summarised, corrected or regenerated.
/// </summary>
public sealed record TranscriptView(Reference<PersonKind> Interviewee, IReadOnlyList<TranscriptTurnView> Turns)
{
    public IReadOnlyList<TranscriptTurnView> Turns { get; } = ImmutableArray.CreateRange(Turns);
}

/// <summary>The only place that decides what a viewer sees of the transcripts (design section 5).</summary>
public static class TranscriptProjection
{
    /// <summary>The Player sees the transcript. A colleague or an interviewee gets an empty one: what they may see of it is not defined at this milestone, and an empty view discloses nothing.</summary>
    public static TranscriptView Build(ViewerContext viewer, Reference<PersonKind> interviewee, InterviewTranscripts? transcripts)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        ArgumentNullException.ThrowIfNull(interviewee);
        if (viewer is not ViewerContext.Player || transcripts is null)
        {
            return new TranscriptView(interviewee, []);
        }

        return new TranscriptView(
            interviewee,
            [.. transcripts.For(interviewee).Select(turn => new TranscriptTurnView(
                turn.At,
                [new TranscriptLine(true, turn.PlayerText), .. turn.Units.OrderBy(u => u.UnitIndex).Select(u => new TranscriptLine(false, u.DeliveredText))]))]);
    }
}
