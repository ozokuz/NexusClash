using System.Collections.Generic;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.Lan;

namespace NexusClash.Match;

/// <summary>
/// The match over LAN (ADR 0001, ADR 0010): the Guest runs no simulation and starts with only its
/// Team's HQs, the other HQs hidden until a view from the Host shows them (<see cref="GuestViewSync"/>);
/// it plays each defeat and the end from the Host's snapshots, so its placings match. Only the Host
/// leaving interrupts the match.
/// </summary>
public sealed partial class MatchController
{
    private void InitializeAsLanGuest()
    {
        _lastView = null;
        _guestViews = new GuestViewSync(this, _nodes);
        _guestViews.Start();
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
