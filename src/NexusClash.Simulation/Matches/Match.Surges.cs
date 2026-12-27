using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Surges (<see cref="SurgeRecord"/>): a Storm that overloads what makes and carries power. Now and then each network that runs burns out at its weakest point. The answers
/// are the main switch, with which a Side has no power anywhere until it switches it on again, and cover for what hangs on the network.
/// </summary>
public sealed partial class Match
{
    /// <summary>The Sides whose power is switched off, in Seat order.</summary>
    private readonly List<int> _switchedOff = [];

    /// <summary>True while <paramref name="side"/> has its power switched off.</summary>
    internal bool IsSwitchedOff(SideId side) => _switchedOff.Contains((int)side);

    /// <summary>True where a Storm can overload power networks, and so somebody may want to switch theirs off.</summary>
    internal bool HasSurges => Mode.Power != null && _weather != null && SurgeOf(Environment.Storm!) != null;

    /// <summary>True while a Storm is on that overloads what runs.</summary>
    internal bool IsOverloading => Mode.Power != null && IsStormOn && SurgeOf(StormNow) != null;

    private static HazardRecord? SurgeOf(StormRecord storm)
    {
        foreach (HazardRecord hazard in storm.Hazards)
        {
            if (hazard.Surge != null)
            {
                return hazard;
            }
        }

        return null;
    }

    private void TickSurges(int elapsed)
    {
        if (Mode.Power == null || SurgeOf(StormNow) is not HazardRecord { Surge: SurgeRecord surge } hazard || elapsed <= 0 || elapsed % TicksIn(surge.EverySeconds) != 0)
        {
            return;
        }

        // All of them at once: what burns out in one network must not change which others there are.
        List<BuildingState> burning = [];
        foreach (SideId side in _sides)
        {
            foreach (PowerIsland island in IsSwitchedOff(side) ? [] : PowerNetworkOf(side).Islands)
            {
                if (WeakestOf(side, island, hazard) is BuildingState weakest)
                {
                    burning.Add(weakest);
                }
            }
        }

        foreach (BuildingState weakest in burning)
        {
            _tickEvents.Add(new NetworkBurnedOut(_tick, weakest.Side, weakest.Position, weakest.Id));
            AddStrangePlace(StrangePlaceKind.BurntNetwork, weakest.Position);
            HarmByStorm(weakest, (int)((long)weakest.MaxHp * surge.Harm * StormStrengthAt(weakest.Position) / 10_000L));
            if (weakest.IsAlive)
            {
                weakest.Conditions.Break();
            }
        }
    }

    /// <summary>True while a Storm is on that burns out something of <paramref name="side"/>'s, should its power stay on.</summary>
    internal bool CanBurnOut(SideId side)
    {
        if (!IsOverloading || SurgeOf(StormNow) is not HazardRecord hazard)
        {
            return false;
        }

        foreach (PowerIsland island in PowerNetworkOf(side).Islands)
        {
            if (WeakestOf(side, island, hazard) != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What of a running <paramref name="island"/> burns out first: the Pylon, Generator or Accumulator in the open with the fewest HP, never an HQ; null when it stands still or nothing is in the open.</summary>
    private BuildingState? WeakestOf(SideId side, PowerIsland island, HazardRecord hazard)
    {
        if (island.Drive != null)
        {
            return null;
        }

        PowerBalance balance = BalanceOf(island);
        if (balance.Made <= 0 && balance.Stored <= 0)
        {
            return null;
        }

        BuildingState? weakest = null;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsStanding && !IsHq(building) && Definitions.GetBuilding(building.Definition).Power is { } power
                && (power.HasWires || power.Makes > 0 || power.Stores > 0) && PowerNetworkOf(side).IslandOf(building.Id) == island
                && !IsCovered(hazard.CoveredBy, building) && !IsInShelteredTown(building.Position, building.Side)
                && (weakest == null || building.Hp < weakest.Hp
                    || (building.Hp == weakest.Hp && PowerGround.Of(building.Position, building.Footprint).CompareTo(PowerGround.Of(weakest.Position, weakest.Footprint)) < 0)))
            {
                weakest = building;
            }
        }

        return weakest;
    }

    private OrderOutcome SubmitSwitchPower(SideId side, MatchOrder order, OrderTag tag)
    {
        bool isOff = order.Value == 0;
        OrderRejection rejection = !HasSurges ? OrderRejection.NothingSurges : IsSwitchedOff(side) == isOff ? OrderRejection.AlreadySet : OrderRejection.None;
        if (rejection == OrderRejection.None && isOff)
        {
            _switchedOff.Add((int)side);
            _switchedOff.Sort();
        }
        else if (rejection == OrderRejection.None)
        {
            _switchedOff.Remove((int)side);
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    /// <summary>Whose power is switched off. Nothing where no Storm overloads networks.</summary>
    private void WalkSurges(IStateWalker walker)
    {
        if (!HasSurges)
        {
            return;
        }

        if (walker.IsReading)
        {
            // The match may have run before.
            _switchedOff.Clear();
        }

        int count = _switchedOff.Count;
        walker.Walk(ref count);
        for (int i = 0; i < count; i++)
        {
            int side = walker.IsReading ? 0 : _switchedOff[i];
            walker.Walk(ref side);
            if (walker.IsReading)
            {
                _switchedOff.Add(side);
            }
        }
    }
}
