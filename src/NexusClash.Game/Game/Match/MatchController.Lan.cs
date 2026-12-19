using System.Collections.Generic;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;

namespace NexusClash.Match;

/// <summary>
/// The match over LAN (ADR 0001, ADR 0010): the Guest runs no simulation and starts with only its
/// Team's HQs, the other HQs hidden until a snapshot shows them; it learns each defeat from the
/// Host so its placings match. Only the Host leaving interrupts the match.
/// </summary>
public sealed partial class MatchController
{
    private void InitializeAsLanGuest()
    {
        foreach (SideId side in Sides)
        {
            _sides[side] = new SideState(side);
        }

        foreach (SideId side in Sides)
        {
            Building? hq = GetHq(side);
            if (HoldsSeat && AreAllies(side, LocalSide))
            {
                // A proxy under the Host's starting HQ id: the Guest's match holds no buildings to bind it to.
                hq?.SetNetworkProxyMode(true);
                hq?.SetNetId(MatchReplicationProxy.HostStartingHqNetId(side));
                ConfigureAndRegisterHq(hq, side);
            }
            else
            {
                MatchReplicationProxy.ConfigureHiddenEnemyHqOnGuest(hq, side, _config);
            }
        }

        _deposits.Clear();

        _fogOfWar?.SetLanMatch(true, guestView: true);
        _fogOfWar?.Initialize(this);
        DisableBotControllerForLan();
        EnsureLanSync();
        SubscribeLanSession();
    }

    /// <summary>
    /// On the LAN Guest, records Sides the Host reports Defeated together, so placings and the
    /// Spectator view follow the Host. Their Robots and buildings vanish with the next snapshot.
    /// </summary>
    public void ApplyReplicatedDefeat(IReadOnlyList<SideId> sidesTogether)
    {
        List<SideId> group = new();
        foreach (SideId side in Sides)
        {
            if (!_defeated.Contains(side) && Contains(sidesTogether, side))
            {
                group.Add(side);
            }
        }

        if (group.Count == 0)
        {
            return;
        }

        _defeatGroups.Add(group);
        foreach (SideId side in group)
        {
            _defeated.Add(side);
        }

        _fogOfWar?.FollowSpectating();
        foreach (SideId side in group)
        {
            SideDefeated?.Invoke(side);
        }
    }

    private void DisableBotControllerForLan() => MatchSetup.DisableBotForLan(_botController, ref _botEnabledForMatch);

    private void EnsureLanSync() => _lanSync = MatchSetup.EnsureLanSync(this, _lanSync);

    private void SubscribeLanSession()
    {
        UnsubscribeLanSession();
        _subscribedLanSession = LanSession.From(this);
        if (_subscribedLanSession == null)
        {
            return;
        }

        _subscribedLanSession.ConnectionInterrupted += HandleLanConnectionInterrupted;
        if (_subscribedLanSession.Phase == LanSessionPhase.Interrupted)
        {
            RecordMatchInterrupted(_subscribedLanSession.StatusMessage);
        }
    }

    private void UnsubscribeLanSession()
    {
        if (_subscribedLanSession != null)
        {
            _subscribedLanSession.ConnectionInterrupted -= HandleLanConnectionInterrupted;
            _subscribedLanSession = null;
        }
    }

    private void HandleLanConnectionInterrupted(string reason)
    {
        RecordMatchInterrupted(reason);
    }
}
