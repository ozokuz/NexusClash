using NexusClash.App;
using NexusClash.Systems.Lan;

namespace NexusClash.Match;

/// <summary>How the match ends: a winner with its end reason (HQ destroyed or Surrender), or Interrupted.</summary>
public sealed partial class MatchController
{
    /// <summary>
    /// The Side whose defeat ended the match (the one that surrendered, when the match ended by
    /// Surrender), or null before the end. A LAN Guest, which only hears the winner, names its enemy.
    /// </summary>
    public SideId? LosingSide => defeatGroups.Count > 0 && HasMatchEnded
        ? defeatGroups[^1][0]
        : winningSide is SideId winner ? EnemiesOf(winner)[0] : null;

    /// <summary>
    /// Surrenders for <paramref name="side"/>: it is Defeated at once, and its Team loses if no ally
    /// still plays. Solo and the LAN Host apply it here; the LAN Guest sends it to the Host, which
    /// applies and broadcasts it.
    /// </summary>
    public void Surrender(SideId side)
    {
        if (HasMatchEnded || IsDefeated(side))
        {
            return;
        }

        LanSession? lan = ActiveLanSession;
        if (lan != null && lan.IsLanGuest)
        {
            lanSync?.SendSurrenderToHost();
            return;
        }

        RecordOrder(MatchOrder.Surrender(side));
        DefeatSides([side], MatchEndReason.Surrendered);
    }

    public void RecordAuthoritativeMatchWinner(SideId winner, MatchEndReason reason) => RecordAuthoritativeOutcome(winner, reason);

    /// <summary>Ends the match with no winner: the last Teams standing were all Defeated in the same tick.</summary>
    public void RecordAuthoritativeMatchDraw(MatchEndReason reason) => RecordAuthoritativeOutcome(null, reason);

    private void RecordAuthoritativeOutcome(SideId? winner, MatchEndReason reason)
    {
        if (HasMatchEnded)
        {
            return;
        }

        LanSession? lan = ActiveLanSession;
        lan?.NotifyMatchEnded();
        if (lan != null && lan.IsLanHost && lanSync != null)
        {
            lanSync.SendMatchResultToGuest(winner, reason);
        }

        RecordWinner(winner, reason);
    }

    /// <summary>Applies the Host's result on the LAN Guest; a null <paramref name="winner"/> is a Draw.</summary>
    public void ApplyReplicatedMatchWinner(SideId? winner, MatchEndReason reason)
    {
        if (HasMatchEnded)
        {
            return;
        }

        ActiveLanSession?.NotifyMatchEnded();
        RecordWinner(winner, reason);
    }

    public void RecordMatchResult(MatchResult outcome)
    {
        if (outcome == MatchResult.None || HasMatchEnded)
        {
            return;
        }

        result = outcome;
        StopAllRobotsOnMatchEnd();
        if (result == MatchResult.Victory || result == MatchResult.Spectated)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Victory);
        }
        else if (result == MatchResult.Defeat || result == MatchResult.Draw)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Defeat);
        }
        else if (result == MatchResult.Interrupted)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Error);
        }

        MatchEnded?.Invoke(result);
    }

    public void RecordMatchInterrupted(string reason)
    {
        if (HasMatchEnded)
        {
            return;
        }

        interruptedReason = string.IsNullOrEmpty(reason)
            ? "Connection to the other player was lost."
            : reason;
        RecordMatchResult(MatchResult.Interrupted);
    }

    private void RecordWinner(SideId? winner, MatchEndReason reason)
    {
        winningSide = winner;
        endReason = reason;
        RecordMatchResult(!HoldsSeat ? (winner == null ? MatchResult.Draw : MatchResult.Spectated)
            : winner is not SideId won ? MatchResult.Draw
            : AreAllies(won, LocalSide) ? MatchResult.Victory : MatchResult.Defeat);
    }
}
