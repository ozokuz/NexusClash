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

    private long _nextNetworkLook;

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

    /// <summary>Sends somebody to a road that is planned but not laid, because something grows there that has to be cleared first.</summary>
    private void LayPlannedRoads(BotWorld w, RoadNetwork roads)
    {
        if (roads.PlansOf(w.Side).Count == 0 || w.Units.Any(unit => w.Match.RoadWorkOf(unit.Id) != null))
        {
            return;
        }

        UnitState? worker = _idleWorkersBuffer.Find(unit => unit is { IsAlive: true, Builder: not null }) ?? _gatheringWorkersBuffer.Find(unit => unit is { IsAlive: true, Builder: not null, Gathering.HasCargo: false });
        int cell = roads.PlansOf(w.Side).Keys.Min();
        if (worker != null && w.Match.BuildGrid.TryCellAt(roads.CenterOf(cell), out int x, out int z))
        {
            w.Submit(MatchOrder.WorkOnRoads(w.Side, [worker.Id], (x, z)));
        }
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
