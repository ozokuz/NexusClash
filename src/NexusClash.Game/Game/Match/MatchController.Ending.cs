using System;
using System.Collections.Generic;
using NexusClash.App;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Victory;
using NexusClash.Systems.Lan;

namespace NexusClash.Match;

/// <summary>
/// How the match ends here. The match's victory rule Defeats a Side that loses its last finished
/// HQ or surrenders and ends the match when one Team (or, in a Draw, none) is left; the session can
/// Interrupt it. The controller only passes on what the match decided (<see cref="MatchPlacings"/>):
/// it raises <see cref="SideDefeated"/> and <see cref="MatchEnded"/>, and <see cref="Result"/> is what
/// the end means for the local Seat or Spectator.
/// </summary>
public sealed partial class MatchController
{
    private bool _interrupted;

    /// <summary>Raised once for every Side as it is Defeated, after its Robots and buildings are destroyed.</summary>
    public event Action<SideId>? SideDefeated;

    /// <summary>The match's outcome: the Defeated Sides and, once it is over, who won. The same for every viewer.</summary>
    public MatchOutcome Outcome => _simulation?.Outcome ?? _lastView?.Outcome ?? MatchOutcome.Ongoing;

    private MatchPlacings Standings => new(Outcome, Format, _interrupted);

    /// <summary>True once <paramref name="side"/> is out of the match.</summary>
    public bool IsDefeated(SideId side) => Outcome.IsDefeated(side);

    /// <inheritdoc cref="MatchPlacings.DefeatedSides"/>
    public IReadOnlyList<SideId> DefeatedSides => Standings.DefeatedSides;

    /// <inheritdoc cref="MatchPlacings.Placings"/>
    public IReadOnlyList<IReadOnlyList<SideId>> Placings => Standings.Placings;

    /// <inheritdoc cref="MatchPlacings.WinningTeam"/>
    public TeamId? WinningTeam => Standings.WinningTeam;

    /// <inheritdoc cref="MatchPlacings.WinningSide"/>
    public SideId? WinningSide => Standings.WinningSide;

    /// <inheritdoc cref="MatchPlacings.WinningSides"/>
    public IReadOnlyList<SideId> WinningSides => Standings.WinningSides;

    /// <summary>
    /// The Side whose defeat ended the match (the one that surrendered, when the match ended by
    /// Surrender), or null before the end.
    /// </summary>
    public SideId? LosingSide => Standings.LosingSide(HasMatchEnded);

    /// <summary>True when a Side of the local player's Team still plays, so a Defeated player sees only their Team's fog.</summary>
    public bool HasStandingAlly(SideId side) => Standings.HasStandingAlly(side);

    /// <summary>
    /// Surrenders for <paramref name="side"/>: its Team loses if no ally still plays. Solo and the
    /// LAN Host order it and, between ticks, run the tick it applies on at once, so a Surrender from
    /// the pause menu, Quit to title or a Guest leaving is decided before the screen moves on. The
    /// LAN Guest's Submit sends it to the Host, which applies and broadcasts it.
    /// </summary>
    public void Surrender(SideId side)
    {
        if (HasMatchEnded || IsDefeated(side))
        {
            return;
        }

        Submit(MatchOrder.Surrender(side));
        if (!IsLanGuestView && !_inTick)
        {
            RunTicks(1);
        }
    }

    /// <summary>
    /// Defeats <paramref name="sidesTogether"/> in one step for tests and staging, as the victory rule
    /// would: everything they have is destroyed and the match ends if one Team is left. The next
    /// tick runs at once to tell the screens.
    /// </summary>
    internal void DefeatSides(IReadOnlyList<SideId> sidesTogether, MatchEndReason reason)
    {
        _simulation?.DefeatTogether(sidesTogether, reason);
        RunTicks(1);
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

    /// <summary>Plays the match's Defeat events: the Spectator view follows and <see cref="SideDefeated"/> is raised per Side.</summary>
    private void PlayDefeats(List<NexusClash.Simulation.Matches.SideDefeated> defeats)
    {
        if (defeats.Count == 0)
        {
            return;
        }

        _fogOfWar?.FollowSpectating();
        foreach (NexusClash.Simulation.Matches.SideDefeated defeat in defeats)
        {
            SideDefeated?.Invoke(defeat.Side);
        }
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
