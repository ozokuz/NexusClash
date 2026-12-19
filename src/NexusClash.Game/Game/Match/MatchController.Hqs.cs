using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation;

namespace NexusClash.Match;

/// <summary>
/// A Side's HQs: the starting HQ plus at most one more it builds. <see cref="GetHq"/> is the starting
/// HQ (the match records its id per Side); these queries cover every HQ of a Side. A Side is
/// Defeated once it has no finished HQ left; an HQ Construction site doesn't count.
/// </summary>
public sealed partial class MatchController
{
    /// <summary>
    /// The number of finished (not under construction), live HQs <paramref name="side"/> has. A
    /// Side with none left is Defeated, and an HQ may be Deconstructed only while another stays.
    /// </summary>
    public int CountFinishedHqs(SideId side)
    {
        int count = 0;
        foreach (Building hq in LiveHqsOf(side))
        {
            if (!hq.IsUnderConstruction)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>The number of live HQs and HQ Construction sites <paramref name="side"/> has, for the HQ limit.</summary>
    public int CountHqsAndSites(SideId side)
    {
        int count = 0;
        foreach (Building _ in LiveHqsOf(side))
        {
            count++;
        }

        return count;
    }

    /// <summary>The finished, live HQs of <paramref name="side"/>, in the order they were registered.</summary>
    public IReadOnlyList<Building> GetFinishedHqs(SideId side)
    {
        List<Building> finished = new();
        foreach (Building hq in LiveHqsOf(side))
        {
            if (!hq.IsUnderConstruction)
            {
                finished.Add(hq);
            }
        }

        return finished;
    }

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
    public bool HasAnotherStandingHq(Building hq)
    {
        foreach (Building other in LiveHqsOf(hq.Side))
        {
            if (other != hq && !other.IsUnderConstruction && !other.IsDeconstructing)
            {
                return true;
            }
        }

        return false;
    }

    private IEnumerable<Building> LiveHqsOf(SideId side)
    {
        if (!_sides.TryGetValue(side, out SideState? state))
        {
            yield break;
        }

        foreach (Building building in state.Buildings)
        {
            if (building.Type == BuildingType.HQ && GodotObject.IsInstanceValid(building) && building.IsAlive)
            {
                yield return building;
            }
        }
    }

    /// <summary>
    /// An HQ leaving the match without dying (a finished Deconstruct) Defeats its Side when it was
    /// the last finished HQ. A running HQ Deconstruct never gets there alone: losing the other HQ
    /// cancels it (<see cref="CancelHqDeconstructsWithoutAnotherHq"/>).
    /// </summary>
    private void HandleHqRemoved(Building hq) => HandleHqDied(hq);

    /// <summary>
    /// An HQ may be Deconstructed only while its Side has another finished HQ. When that HQ is lost,
    /// every running HQ Deconstruct of the Side is cancelled at no cost and the HQ goes back to
    /// working. Runs inside the simulation (on the Host and in Replays), so it stays deterministic.
    /// </summary>
    private void CancelHqDeconstructsWithoutAnotherHq(SideId side)
    {
        if (ActiveLanSession != null && ActiveLanSession.IsLanGuest)
        {
            return;
        }

        foreach (Building hq in GetFinishedHqs(side))
        {
            if (hq.IsDeconstructing && !HasAnotherStandingHq(hq))
            {
                hq.CancelDeconstruct();
            }
        }
    }

    /// <summary>
    /// Registers an HQ with the match: the starting HQ (the match's starting HQ id) becomes <see cref="GetHq"/>; a
    /// built HQ is only watched, so its damage raises the HQ alert and its loss can Defeat the Side.
    /// </summary>
    private void RegisterHq(Building hq)
    {
        if (_simulation != null && hq.NetId == _simulation.StartingHqOf(hq.Side).Value)
        {
            Building? previous = GetHq(hq.Side);
            if (previous != hq)
            {
                UnsubscribeHq(previous);
            }

            _hqs[hq.Side] = hq;
        }

        SubscribeHq(hq);
    }
}
