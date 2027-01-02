using System.Collections.Generic;
using System.Linq;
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

    /// <summary>How many clear the ground for planned roads at once.</summary>
    private const int RoadHands = 3;

    private long _nextNetworkLook;
    private long _nextRoadLook;

    /// <summary>True for the one decision in so many seconds in which the Bot looks for missing roads: each look is a search for a way per building.</summary>
    private bool _isRoadLook;

    /// <summary>
    /// Lays the next road that is missing: to the first Construction site, or else to the first building, that no road joins to the HQ, and then between what only the HQ would join.
    /// </summary>
    public void TickRoads(BotWorld w)
    {
        _isRoadLook = w.Match.Tick >= _nextRoadLook;
        _nextRoadLook = _isRoadLook ? w.Match.Tick + (RoadLookSeconds * TickRate.TicksPerSecond) : _nextRoadLook;
        if (!_isRoadLook || w.Roster.Faction.Roads is not { CarriesOnRoadsOnly: true } || w.Match.Roads is not RoadNetwork roads || w.Hq is not BuildingState hq)
        {
            return;
        }

        LayPlannedRoads(w, roads);
        foreach (BuildingState building in w.Buildings.OrderByDescending(each => each.IsUnderConstruction))
        {
            if (building is { IsAlive: true, IsDeconstructing: false } && w.Match.LacksRoad(w.Side, hq.Id, building.Id) && TryJoinByRoad(w, hq, building))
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

        List<EntityId> workers = [.. FreeForRoads(w).Where(unit => !IsRoadScout(w, unit.Id)).Take(missing).Select(unit => unit.Id)];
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

    /// <summary>Joins two buildings when Goods can't be carried between them without a road.</summary>
    private void JoinByRoad(BotWorld w, BuildingState one, BuildingState other)
    {
        if (_isRoadLook && w.Match.LacksRoad(w.Side, one.Id, other.Id))
        {
            TryJoinByRoad(w, one, other);
        }
    }

    /// <summary>Lays the cheapest Dirt road from <paramref name="one"/> to <paramref name="other"/>; true when some of it is laid or planned. What is out of sight now follows at a later look, once somebody has gone there.</summary>
    private bool TryJoinByRoad(BotWorld w, BuildingState one, BuildingState other)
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

        if (w.Match.Roads is RoadNetwork roads)
        {
            LookAlongTheWay(w, roads, way, isLaid);
        }

        return isLaid;
    }
}
