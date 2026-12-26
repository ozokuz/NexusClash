using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Catchers (<see cref="CatcherRecord"/>): buildings that keep what a Storm brings until somebody goes out into it and empties them. Who does is a Unit with work by hand
/// (<see cref="SubmitEmptyCatcher"/>); called in by the bell, it goes back inside afterwards.
/// </summary>
public sealed partial class Match
{
    /// <summary>Who went out in this Storm for what a catcher holds. They knew what they went into: they lose HP as everybody does, but the Storm doesn't catch them.</summary>
    private readonly List<EntityId> _sentOut = [];

    private CatcherRecord? CatcherOf(BuildingState building) => Definitions.GetBuilding(building.Definition).KnowHow?.Catcher;

    internal bool IsCatcher(EntityId id) => _buildingsById.TryGetValue(id, out BuildingState? building) && CatcherOf(building) != null;

    /// <summary>How full <paramref name="building"/> is of what it caught; null for no catcher.</summary>
    internal int? CaughtPercentOf(BuildingState building) => CatcherOf(building) is CatcherRecord catcher ? building.KnowHow.Caught * 100 / catcher.Room : null;

    private bool HasRoomToCatch(BuildingState building) => building.IsOperational && CatcherOf(building) is CatcherRecord catcher && building.KnowHow.Caught < catcher.Room;

    /// <summary>What <paramref name="store"/> takes of power that is left over: no more than it has, for one that only a Storm fills.</summary>
    private int RoomOf(BuildingState store, int holds) => CatcherOf(store) != null ? store.Power.Charge : holds;

    /// <summary>The nearest catcher that draws a strike coming down at <paramref name="place"/>, one with room before a full one; null when none does.</summary>
    private BuildingState? CatcherDrawing(System.Numerics.Vector3 place)
    {
        BuildingState? nearest = null;
        (bool IsFull, float Distance) best = (true, float.MaxValue);
        foreach (BuildingState building in _buildings)
        {
            if (!building.IsOperational || CatcherOf(building) is not { DrawsFrom: > 0f, PerStrike: > 0 } catcher)
            {
                continue;
            }

            (bool IsFull, float Distance) at = (building.KnowHow.Caught >= catcher.Room, UnitMover.FlatDistance(building.Position, place));
            if (at.Distance <= catcher.DrawsFrom && at.CompareTo(best) < 0)
            {
                (nearest, best) = (building, at);
            }
        }

        return nearest;
    }

    /// <summary><paramref name="order"/> for the nearest Worker that has nothing to do or waits inside for the end of the Storm; as it was when there is none.</summary>
    private MatchOrder WithNearestHand(SideId side, MatchOrder order)
    {
        if (!_buildingsById.TryGetValue(order.Target, out BuildingState? building))
        {
            return order;
        }

        UnitState? nearest = null;
        float closest = float.MaxValue;
        foreach (UnitState unit in _units)
        {
            Consider(unit, unit.Refuge == null && IsUnitIdle(unit.Id));
        }

        foreach (UnitState unit in _unitsInside)
        {
            Consider(unit, unit.Refuge != null && !IsShutIn(unit));
        }

        return nearest == null ? order : order with { Units = [nearest.Id] };

        void Consider(UnitState unit, bool isFree)
        {
            float distance = UnitMover.FlatDistance(unit.Position, building.Position);
            if (isFree && distance < closest && unit.Side == side && unit is { IsAlive: true, Builder: not null, Gathering: not null, Muster: null, Hurt: null, Protest: null, CanWork: true })
            {
                (nearest, closest) = (unit, distance);
            }
        }
    }

    private void Catch(BuildingState building, int amount) =>
        building.KnowHow.Caught = SimMath.Min(CatcherOf(building)!.Room, building.KnowHow.Caught + amount);

    /// <summary>One tick of a catcher: it fills in a Storm, somebody at it empties it, and what is still in it when the Storm ends is lost.</summary>
    private void TickCatcher(BuildingState building)
    {
        if (CatcherOf(building) is not CatcherRecord catcher)
        {
            return;
        }

        KnowHowState now = building.KnowHow;
        if (!IsStormOn)
        {
            (now.Caught, now.CaughtRest, now.TicksEmptied) = (0, 0, 0);
            return;
        }

        if (HasRoomToCatch(building))
        {
            const int full = 100 * 60 * TickRate.TicksPerSecond;
            now.CaughtRest += PerMinuteOf(catcher) * StormStrength;
            Catch(building, now.CaughtRest / full);
            now.CaughtRest %= full;
        }

        if (now.Caught == 0 || CountAtWheel(building, withComing: false) == 0)
        {
            now.TicksEmptied = 0;
        }
        else if (++now.TicksEmptied >= catcher.EmptySeconds * TickRate.TicksPerSecond)
        {
            Empty(building, catcher);
        }
    }

    /// <summary>What a minute of the Storm that is on brings into it, besides strikes.</summary>
    private int PerMinuteOf(CatcherRecord catcher)
    {
        int brought = 0;
        foreach (HazardRecord hazard in StormNow.Hazards)
        {
            brought += (hazard.Surge != null ? catcher.PerSurgeMinute : 0) + (hazard.WetHarmPerMinute > 0 ? catcher.PerRainMinute : 0);
        }

        return brought;
    }

    private void Empty(BuildingState building, CatcherRecord catcher)
    {
        if (catcher.Good is DefinitionId good)
        {
            Goods.Deposit(building.Side, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.InTray }, good, building.KnowHow.Caught);
        }
        else
        {
            int room = Definitions.GetBuilding(building.Definition).Power!.Stores * TickRate.TicksPerSecond;
            building.Power.Charge = SimMath.Min(room, building.Power.Charge + (building.KnowHow.Caught * TickRate.TicksPerSecond));
        }

        (building.KnowHow.Caught, building.KnowHow.TicksEmptied) = (0, 0);
        LeaveWheel(building.Id);
        NoteDeed(building.Side, DeedKind.EmptyCatcher, what: building.Id.Value);
    }
}
