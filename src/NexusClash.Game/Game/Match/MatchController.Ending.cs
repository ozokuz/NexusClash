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

    /// <summary>The LAN Guest's outcome, from the Host's views and result messages; null off a Guest.</summary>
    private MatchOutcome? _guestOutcome;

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

    /// <summary>On the LAN Guest, records Sides the Host reports Defeated together, so placings and the Spectator view follow the Host.</summary>
    public void ApplyReplicatedDefeat(System.Collections.Generic.IReadOnlyList<SideId> sidesTogether, MatchEndReason reason = MatchEndReason.HqDestroyed)
    {
        MatchOutcome before = Outcome;
        List<SideId> fallen = new();
        foreach (SideId side in sidesTogether)
        {
            if (!before.IsDefeated(side))
            {
                fallen.Add(side);
            }
        }

        if (before.IsOver || fallen.Count == 0)
        {
            return;
        }

        int standing = 0;
        foreach (SideId side in Sides)
        {
            if (!before.IsDefeated(side) && !fallen.Contains(side))
            {
                standing++;
            }
        }

        _guestOutcome = before with { DefeatGroups = [.. before.DefeatGroups, [.. fallen]] };
        List<Simulation.Matches.SideDefeated> defeats = new();
        foreach (SideId side in fallen)
        {
            defeats.Add(new Simulation.Matches.SideDefeated(CurrentTick, side, System.Numerics.Vector3.Zero, standing + 1, reason));
        }

        PlayDefeats(defeats);
    }

    /// <summary>Applies the Host's result on the LAN Guest; a null <paramref name="winner"/> is a Draw.</summary>
    public void ApplyReplicatedMatchWinner(SideId? winner, MatchEndReason reason)
    {
        if (HasMatchEnded)
        {
            return;
        }

        TeamId? team = winner is SideId won ? TeamOf(won) : null;
        _guestOutcome = Outcome with { IsOver = true, WinningTeam = team, IsDraw = team == null, EndReason = reason, FinalTick = CurrentTick };
        PlayMatchEnded();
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
