using System.Collections.Generic;
using NexusClash.Entities.Buildings;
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
        // The Guest never receives another Side's Stockpile; its own arrives in the Host's first snapshot.
        foreach (SideId side in Sides)
        {
            sides[side] = new SideState(side, default);
        }

        foreach (SideId side in Sides)
        {
            Building? hq = GetHq(side);
            if (HoldsSeat && AreAllies(side, LocalSide))
            {
                ConfigureAndRegisterHq(hq, side);
                hq?.SetNetworkProxyMode(true);
            }
            else
            {
                MatchReplicationProxy.ConfigureHiddenEnemyHqOnGuest(hq, side, config);
            }
        }

        deposits.Clear();

        fogOfWar?.SetLanMatch(true, guestView: true);
        fogOfWar?.Initialize(this);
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
            if (!defeated.Contains(side) && Contains(sidesTogether, side))
            {
                group.Add(side);
            }
        }

        if (group.Count == 0)
        {
            return;
        }

        defeatGroups.Add(group);
        foreach (SideId side in group)
        {
            defeated.Add(side);
        }

        fogOfWar?.FollowSpectating();
        foreach (SideId side in group)
        {
            SideDefeated?.Invoke(side);
        }
    }

    private void DisableBotControllerForLan() => MatchSetup.DisableBotForLan(botController, ref botEnabledForMatch);

    private void EnsureLanSync() => lanSync = MatchSetup.EnsureLanSync(this, lanSync);

    private void SubscribeLanSession()
    {
        UnsubscribeLanSession();
        subscribedLanSession = LanSession.From(this);
        if (subscribedLanSession == null)
        {
            return;
        }

        subscribedLanSession.ConnectionInterrupted += HandleLanConnectionInterrupted;
        if (subscribedLanSession.Phase == LanSessionPhase.Interrupted)
        {
            RecordMatchInterrupted(subscribedLanSession.StatusMessage);
        }
    }

    private void UnsubscribeLanSession()
    {
        if (subscribedLanSession != null)
        {
            subscribedLanSession.ConnectionInterrupted -= HandleLanConnectionInterrupted;
            subscribedLanSession = null;
        }
    }

    private void HandleLanConnectionInterrupted(string reason)
    {
        RecordMatchInterrupted(reason);
    }
}
