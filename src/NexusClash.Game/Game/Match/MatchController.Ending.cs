using System.Collections.Generic;
using NexusClash.App;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;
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

    /// <summary>
    /// The Side whose defeat ended the match (the one that surrendered, when the match ended by
    /// Surrender), or null before the end.
    /// </summary>
    public SideId? LosingSide => HasMatchEnded && Outcome.DefeatGroups.Count > 0
        ? Outcome.DefeatGroups[^1][0]
        : WinningSide is SideId winner ? EnemiesOf(winner)[0] : null;

    /// <summary>
    /// Surrenders for <paramref name="side"/>: its Team loses if no ally still plays. Solo and the
    /// LAN Host order it and, between ticks, run the tick it applies on at once, so a Surrender from
    /// the pause menu, Quit to title or a Guest leaving is decided before the screen moves on. The
    /// LAN Guest sends it to the Host, which applies and broadcasts it.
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

        Submit(MatchOrder.Surrender(side));
        if (!_inTick)
        {
            RunTicks(1);
        }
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
        // An Interrupted match is over: no further tick runs.
        HaltSimulation();
        AnnounceMatchEnd();
    }

    /// <summary>
    /// The match's victory rule ended it: the end plays here. The LAN Host sends its Guests the
    /// snapshot of the ending tick at once, before the session leaves play, so each Guest plays the
    /// same end from its events.
    /// </summary>
    private void PlayMatchEnded()
    {
        LanSession? lan = ActiveLanSession;
        if (lan != null && lan.IsLanHost && _lanSync != null)
        {
            _lanSync.SendSnapshotToGuest();
        }

        lan?.NotifyMatchEnded();

        AnnounceMatchEnd();
    }

    private void AnnounceMatchEnd()
    {
        MatchResult result = Result;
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
