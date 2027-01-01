using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Joins what the Bot builds to its HQ where its Faction carries on roads only: without a road nothing ever reaches a Construction site or a factory, and nothing leaves it.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>How often the Bot looks for a missing road: now and then is enough where there is no way, or nothing to pay with.</summary>
    private const int RoadLookSeconds = 5;

    /// <summary>How long it leaves the roads between its buildings alone once it found none to lay: each look is a search for a way per building.</summary>
    private const int NetworkRestSeconds = 30;

    /// <summary>How long one walks to where a road is to go before the Bot asks again who can.</summary>
    private const int RoadWalkSeconds = 40;

    /// <summary>How many clear the ground for planned roads at once.</summary>
    private const int RoadHands = 3;

    private long _nextNetworkLook;

    /// <summary>The Worker that walks along a planned way, so that the rest of its road can be laid, and until when.</summary>
    private EntityId _roadWalker;
    private long _roadWalkEnds;

    /// <summary>
    /// Lays the next road that is missing: to the first Construction site, or else to the first building, that no road joins to the HQ, and then between what only the HQ would join.
    /// </summary>
    public void TickRoads(BotWorld w)
    {
        if (!IsRoadLook(w) || w.Roster.Faction.Roads is not { CarriesOnRoadsOnly: true } || w.Match.Roads is not RoadNetwork roads || w.Hq is not BuildingState hq)
        {
            return;
        }

        LayPlannedRoads(w, roads);
        foreach (BuildingState building in w.Buildings.OrderByDescending(each => each.IsUnderConstruction))
        {
            if (building is { IsAlive: true, IsDeconstructing: false } && w.Match.LacksRoad(w.Side, hq.Id, building.Id) && (TryJoinByRoad(w, hq, building) || WalkAlongWay(w, hq, building)))
            {
                return;
            }
        }

        // The roads to the HQ may end at different sides of it. What lies in a tray goes straight to a factory or a site only on a road between the two.
        if (w.Match.Tick >= _nextNetworkLook && w.Buildings.FirstOrDefault(each => each is { IsAlive: true, IsDeconstructing: false } && each != hq) is BuildingState first)
        {
            bool isJoined = w.Buildings.Any(building => building is { IsAlive: true, IsDeconstructing: false } && building != hq && building != first && w.Match.LacksRoad(w.Side, first.Id, building.Id) && TryJoinByRoad(w, first, building));
            _nextNetworkLook = isJoined ? 0 : w.Match.Tick + (NetworkRestSeconds * TickRate.TicksPerSecond);
        }
    }

    /// <summary>Sends somebody to a road that is planned but not laid, because something grows there that has to be cleared first; more of those who have nothing to do, as one alone takes minutes.</summary>
    private void LayPlannedRoads(BotWorld w, RoadNetwork roads)
    {
        int missing = roads.PlansOf(w.Side).Count == 0 ? 0 : SimMath.Min(RoadHands, roads.PlansOf(w.Side).Count) - w.Units.Count(unit => w.Match.RoadWorkOf(unit.Id) != null);
        if (missing <= 0)
        {
            return;
        }

        List<EntityId> workers = [.. _idleWorkersBuffer.Where(unit => unit is { IsAlive: true, Builder: not null } && unit.Id != _roadWalker).Take(missing).Select(unit => unit.Id)];
        if (workers.Count == 0 && missing == SimMath.Min(RoadHands, roads.PlansOf(w.Side).Count) && _gatheringWorkersBuffer.Find(unit => unit is { IsAlive: true, Builder: not null, Gathering.HasCargo: false }) is UnitState gatherer)
        {
            workers.Add(gatherer.Id);
        }

        int cell = roads.PlansOf(w.Side).Keys.Min();
        if (workers.Count > 0 && w.Match.BuildGrid.TryCellAt(roads.CenterOf(cell), out int x, out int z))
        {
            w.Submit(MatchOrder.WorkOnRoads(w.Side, workers, (x, z)));
        }
    }

    /// <summary>True for the Worker that walks along the way of a road now.</summary>
    private bool IsWalkingForRoad(BotWorld w, UnitState unit) => unit.Id == _roadWalker && w.Match.Tick < _roadWalkEnds && unit.Mover.IsMoving;

    /// <summary>
    /// Sends the nearest free Worker to where the way between two buildings is out of sight: a road can be laid only on ground that somebody sees, and those who walk to the other end may
    /// take another way. True when one goes or is on its way.
    /// </summary>
    private bool WalkAlongWay(BotWorld w, BuildingState one, BuildingState other)
    {
        if (w.Unit(_roadWalker) is { IsAlive: true } walker && IsWalkingForRoad(w, walker))
        {
            return true;
        }

        IReadOnlyList<(int X, int Z)> way = w.Match.RoadWayBetween(w.Side, one, other);
        if (FirstWithoutRoadOutOfSight(w, w.Match.Roads!, way) is not Vector3 place)
        {
            return false;
        }

        UnitState? nearest = _idleWorkersBuffer.Concat(_gatheringWorkersBuffer).Where(unit => unit is { IsAlive: true, Gathering.HasCargo: false }).MinBy(unit => BotWorld.HorizontalSqrDistance(unit.Position, place));
        if (nearest == null || !w.Move(nearest.Id, place, BuildGrid.CellSize).Applied)
        {
            return false;
        }

        (_roadWalker, _roadWalkEnds) = (nearest.Id, w.Match.Tick + (RoadWalkSeconds * TickRate.TicksPerSecond));
        return true;
    }

    private static Vector3? FirstWithoutRoadOutOfSight(BotWorld w, RoadNetwork roads, IReadOnlyList<(int X, int Z)> way)
    {
        for (int i = 1; i < way.Count; i++)
        {
            ((int fromX, int fromZ), (int toX, int toZ)) = (way[i - 1], way[i]);
            int steps = SimMath.Max(SimMath.Abs(toX - fromX), SimMath.Abs(toZ - fromZ));
            for (int step = 0; step <= steps; step++)
            {
                int cell = roads.IndexOf(fromX + ((toX - fromX) * step / SimMath.Max(1, steps)), fromZ + ((toZ - fromZ) * step / SimMath.Max(1, steps)));
                if (roads.At(cell).Code == 0 && !roads.PlansOf(w.Side).ContainsKey(cell) && !w.Match.Fog.IsVisible(w.Side, roads.CenterOf(cell)))
                {
                    return roads.CenterOf(cell);
                }
            }
        }

        return null;
    }

    private static bool IsRoadLook(BotWorld w) => w.Match.Tick / TickRate.TicksPerSecond % RoadLookSeconds == 0;

    /// <summary>Joins two buildings when Goods can't be carried between them without a road.</summary>
    private static void JoinByRoad(BotWorld w, BuildingState one, BuildingState other)
    {
        if (IsRoadLook(w) && w.Match.LacksRoad(w.Side, one.Id, other.Id))
        {
            TryJoinByRoad(w, one, other);
        }
    }

    /// <summary>Lays the cheapest Dirt road from <paramref name="one"/> to <paramref name="other"/>; true when some of it is laid or planned. What is out of sight now follows at a later look.</summary>
    private static bool TryJoinByRoad(BotWorld w, BuildingState one, BuildingState other)
    {
        IReadOnlyList<(int X, int Z)> way = w.Match.RoadWayBetween(w.Side, one, other);
        bool isLaid = false;
        for (int i = 0; i < way.Count; i++)
        {
            if (i > 0 || way.Count == 1)
            {
                isLaid |= w.Submit(MatchOrder.PlaceRoad(w.Side, RoadKind.Dirt, way[SimMath.Max(0, i - 1)], way[i])).Applied;
            }
        }

        return isLaid;
    }
}
