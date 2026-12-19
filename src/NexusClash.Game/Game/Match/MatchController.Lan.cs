using System.Collections.Generic;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.Lan;

namespace NexusClash.Match;

/// <summary>
/// The match over LAN (ADR 0001, ADR 0010): the Guest runs no simulation and starts with only its
/// Team's HQs, the other HQs hidden until a view from the Host shows them (MatchController.Guest.cs);
/// it plays each defeat and the end from the Host's snapshots, so its placings match. Only the Host
/// leaving interrupts the match.
/// </summary>
public sealed partial class MatchController
{
    private void InitializeAsLanGuest()
    {
        _lastView = null;
        _guestPoses.Clear();
        _guestEpoch = int.MinValue;
        _guestViewTick = long.MinValue;
        _guestFog = null;
        foreach (SideId side in Sides)
        {
            _sides[side] = new SideState(side);
        }

        foreach (SideId side in Sides)
        {
            Building? hq = GetHq(side);
            if (hq == null)
            {
                continue;
            }

            // The scene HQ draws the Host's starting HQ: the Guest's match holds no buildings to bind it
            // to, and it takes the Host's id from the first view that shows it.
            hq.BecomeRemoteView();
            hq.SetId(EntityId.None);
            if (HoldsSeat && AreAllies(side, LocalSide))
            {
                ConfigureAndRegisterHq(hq, side);
            }
            else
            {
                hq.ConfigureBuilding(side, BuildingType.HQ, hq.FootprintSize, _config);
                HideSceneHq(hq);
            }
        }

        _deposits.Clear();

        _fogOfWar?.SetLanMatch(true);
        _fogOfWar?.Initialize(this);
        DisableBotsForLan();
        EnsureLanSync();
        SubscribeLanSession();
    }

    private void DisableBotsForLan()
    {
        _botEnabledForMatch = false;
        _seatedBots.Clear();
    }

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
