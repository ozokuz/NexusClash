using NexusClash.App;
using NexusClash.Simulation;
using NexusClash.Simulation.Victory;
using NexusClash.Systems.Lan;

namespace NexusClash.Match;

/// <summary>
/// How the match ends here: the match's victory rule ends it with a winner or a Draw (HQ destroyed or
/// Surrender), and the session can Interrupt it. <see cref="Result"/> is what that means for the
/// local Seat or Spectator.
/// </summary>
public sealed partial class MatchController
{
    private bool _interrupted;

    /// <summary>True while the match runs one of its tick phases: HQ losses then wait for the Side phase's own evaluation.</summary>
    private bool _runningTick;

    /// <summary>
    /// The Side whose defeat ended the match (the one that surrendered, when the match ended by
    /// Surrender), or null before the end.
    /// </summary>
    public SideId? LosingSide => HasMatchEnded && Outcome.DefeatGroups.Count > 0
        ? Outcome.DefeatGroups[^1][0]
        : WinningSide is SideId winner ? EnemiesOf(winner)[0] : null;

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
            _lanSync?.SendSurrenderToHost();
            return;
        }

        RecordOrder(MatchOrder.Surrender(side));
        _simulation?.Surrender(side);
        PlayTickEvents();
    }

    /// <summary>On the LAN Guest, records Sides the Host reports Defeated together, so placings and the Spectator view follow the Host.</summary>
    public void ApplyReplicatedDefeat(System.Collections.Generic.IReadOnlyList<SideId> sidesTogether, MatchEndReason reason = MatchEndReason.HqDestroyed)
    {
        _simulation?.ApplyReplicatedDefeat(sidesTogether, reason);
        PlayTickEvents();
    }

    /// <summary>Applies the Host's result on the LAN Guest; a null <paramref name="winner"/> is a Draw.</summary>
    public void ApplyReplicatedMatchWinner(SideId? winner, MatchEndReason reason)
    {
        if (HasMatchEnded)
        {
            return;
        }

        _simulation?.ApplyReplicatedEnd(winner is SideId won ? TeamOf(won) : null, reason);
        PlayTickEvents();
    }

    public void RecordMatchInterrupted(string reason)
    {
        if (HasMatchEnded)
        {
            return;
        }

        _interruptedReason = string.IsNullOrEmpty(reason)
            ? "Connection to the other player was lost."
            : reason;
        _interrupted = true;
        AnnounceMatchEnd();
    }

    /// <summary>The match's victory rule ended it: the LAN Host tells its Guests, then the end plays here.</summary>
    private void PlayMatchEnded()
    {
        LanSession? lan = ActiveLanSession;
        lan?.NotifyMatchEnded();
        if (lan != null && lan.IsLanHost && _lanSync != null)
        {
            _lanSync.SendMatchResultToGuest(WinningSide, EndReason);
        }

        AnnounceMatchEnd();
    }

    private void AnnounceMatchEnd()
    {
        MatchResult result = Result;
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
}
