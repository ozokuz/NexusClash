using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Views;

namespace NexusClash.Match;

/// <summary>
/// What the controller hands its view syncs (<see cref="HostViewSync"/>, <see cref="GuestViewSync"/>):
/// nodes staged into the match, a LAN Guest's snapshots, and the HQ queries the UI reads off the views.
/// </summary>
public sealed partial class MatchController
{
    /// <summary>
    /// The view sync that draws views the Host sent: a LAN Guest's, made when it initializes. Tests
    /// reach it on any match to draw such views (it is made the first time they ask).
    /// </summary>
    internal GuestViewSync GuestViews => _guestViews ??= new GuestViewSync(this, _nodes);

    /// <summary>
    /// On a LAN Guest, which runs no match: the fog of <paramref name="side"/>'s Team as the views
    /// from the Host show it (<see cref="GuestViewSync.TeamFogOf"/>); null when none has.
    /// </summary>
    internal TeamFog? GuestTeamFogOf(SideId side) => IsLanGuestView ? _guestViews?.TeamFogOf(side) : null;

    /// <summary>Binds <paramref name="unit"/> to a Unit the match adds for it where the node stands.</summary>
    internal void BindUnit(Unit unit) => _hostViews?.Bind(unit);

    /// <summary>Lists <paramref name="deposit"/> in the match, adding it to the simulation (as tests stage Deposits) when no match holds it yet.</summary>
    public void RegisterDeposit(Deposit? deposit)
    {
        if (deposit == null)
        {
            return;
        }

        _hostViews?.Bind(deposit);
        if (!deposit.Id.IsNone)
        {
            _nodes.Entities.Add(deposit);
        }

        if (!_nodes.Deposits.Contains(deposit))
        {
            _nodes.Deposits.Add(deposit);
        }
    }

    /// <summary>Draws what the Host sent: the Guest's view from <see cref="MatchSnapshot.View"/>, then its events.</summary>
    internal void ShowGuestSnapshot(MatchSnapshot snapshot)
    {
        if (!_initialized)
        {
            InitializeMatch();
        }

        MatchView view = GuestViews.WithFog(snapshot.View);

        // The views read what they show from LastView, so it changes before they redraw.
        _lastView = view;
        GuestViews.Show(view, snapshot.Events, IsInsideTree());
        _nodes.ShowExchange(view);
        _fogOfWar?.Redraw();
        PlayViewedEvents(snapshot.Events);
        AnnounceLocalSide();
        ViewUpdated?.Invoke(view);
    }

    /// <summary>Draws the Guest's Units between the last two snapshots, by the time since the newest came.</summary>
    internal void InterpolateGuestViews() => _guestViews?.Interpolate();

    /// <summary>Draws the Guest's Units <paramref name="secondsSinceArrival"/> after the newest snapshot came.</summary>
    internal void InterpolateGuestViews(float secondsSinceArrival) => _guestViews?.Interpolate(secondsSinceArrival);

    /// <summary>Redraws every view after <see cref="MatchStaging"/> changed the match between ticks.</summary>
    internal void RedrawStaged()
    {
        if (_inTick || _simulation == null)
        {
            return;
        }

        _simulation.Fog.Refresh();
        _simulation.ForgetShownReasons();
        MatchView? before = _lastView;
        TakeView();
        _hostViews?.DrawStaged(before, _lastView, EffectsSuppressed);
        PublishView();
    }

    /// <summary>Raises each Side's Unit cap change once a Unit build started or ended.</summary>
    private void NotifyUnitCapChanges()
    {
        foreach (SideState side in _nodes.Sides.Values)
        {
            side.NotifyIfReservationsMoved();
        }
    }

    /// <summary>
    /// The number of finished (not under construction), live HQs <paramref name="side"/> has. A
    /// Side with none left is Defeated, and an HQ may be Deconstructed only while another stays.
    /// </summary>
    public int CountFinishedHqs(SideId side) => GetFinishedHqs(side).Count;

    /// <summary>The number of live HQs and HQ Construction sites <paramref name="side"/> has, for the HQ limit.</summary>
    public int CountHqsAndSites(SideId side) => _nodes.LiveHqsOf(side).Count();

    /// <summary>The finished, live HQs of <paramref name="side"/>, in the order they were registered.</summary>
    public IReadOnlyList<Building> GetFinishedHqs(SideId side) =>
        _nodes.LiveHqsOf(side).Where(hq => !hq.IsUnderConstruction).ToList();

    /// <summary>The finished HQ of <paramref name="side"/> nearest <paramref name="point"/> (on the ground plane), or null.</summary>
    public Building? NearestFinishedHq(SideId side, Vector3 point)
    {
        Building? nearest = null;
        float best = float.MaxValue;
        foreach (Building hq in GetFinishedHqs(side))
        {
            Vector3 offset = hq.GlobalPosition - point;
            float distanceSquared = (offset.X * offset.X) + (offset.Z * offset.Z);
            if (distanceSquared < best)
            {
                best = distanceSquared;
                nearest = hq;
            }
        }

        return nearest;
    }

    /// <summary>
    /// True when <paramref name="hq"/>'s Side has a finished HQ other than it that is not being
    /// Deconstructed itself: the condition for Deconstructing <paramref name="hq"/>.
    /// </summary>
    public bool HasAnotherStandingHq(Building hq) =>
        _nodes.LiveHqsOf(hq.Side).Any(other => other != hq && !other.IsUnderConstruction && !other.IsDeconstructing);
}
