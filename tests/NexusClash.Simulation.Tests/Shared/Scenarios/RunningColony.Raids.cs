using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

internal static partial class RunningColony
{
    /// <summary>
    /// The small colony with a Cart Yard and four guards. Every two minutes Orange robs a Depot, cuts a road, attacks a Cart or attacks a Station,
    /// one after the other, and somebody on Cyan's side puts right what is broken.
    /// </summary>
    public static ScenarioBuilder Raided(DefinitionId world) => Begin(world, Elarans, Clankers).WithoutFogOfWar()
        .WithStep(match => Settle(match, SideId.Cyan, world, isTown: false, isRaided: true))
        .WithStep(match => AddHq(match, SideId.Orange))
        .WithDriver(() => new Household())
        .WithDriver(() => new Elder())
        .WithDriver(() => new Raids())
        .WithDriver(() => new Caretaker());

    private sealed class Raids : IOrderSource
    {
        private const int SecondsBetween = 120;

        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            if (phase != MatchOrderPhase.BetweenTicks || match.Tick == 0 || match.Tick % (SecondsBetween * TickRate.TicksPerSecond) != 0)
            {
                return;
            }

            // They come round the Depot on the side of their own HQ, and those who live through a raid are in the next one.
            const SideId side = SideId.Orange;
            Vector3 hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
            Vector3 from = hq + new Vector3(Out + 16f, 0f, -12f);
            EntityId[] fighters = Gather(new DefinitionId("combat_robot"), 3);
            BuildingState depot = match.Buildings.Where(building => building.Side == SideId.Cyan && building.Definition == new DefinitionId("depot")).MaxBy(building => building.Position.X)!;
            switch (match.Tick / (SecondsBetween * TickRate.TicksPerSecond) % 4)
            {
                case 1:
                    sink.Submit(side, MatchOrder.ForUnits(MatchOrderKind.Steal, side, fighters, depot.Id));
                    break;
                case 2:
                    match.BuildGrid.TryCellAt(hq + new Vector3(Out - 10f, 0f, Street), out int x, out int z);
                    sink.Submit(side, MatchOrder.TearUpRoad(side, (x, z), (x + 2, z), alongXFirst: true, Gather(match.FactionOf(side).OpeningUnits[0].Unit, 1)));
                    break;
                case 3 when match.Fleet!.Carts.Where(cart => cart.Side == SideId.Cyan).MinBy(cart => Vector3.Distance(cart.Position, from)) is CartState cart:
                    sink.Submit(side, MatchOrder.ForUnits(MatchOrderKind.Attack, side, fighters, cart.Id));
                    break;
                case 0 when match.Buildings.Where(building => building.Side == SideId.Cyan && match.Definitions.GetBuilding(building.Definition).StationGood != null).MaxBy(building => building.Position.X) is BuildingState station:
                    sink.Submit(side, MatchOrder.ForUnits(MatchOrderKind.Attack, side, fighters, station.Id));
                    break;
            }

            EntityId[] Gather(DefinitionId unit, int count)
            {
                List<EntityId> there = [.. match.Units.Where(each => each.Side == side && each.Definition == unit && !each.IsFlat).Select(each => each.Id)];
                return [.. there, .. there.Count < count ? ScenarioStaging.SpawnNear(match, side, unit, count - there.Count, from, 0f, loaded: true) : []];
            }
        }
    }

    /// <summary>Puts right what raiders broke, every ten seconds: buildings, roads and Carts. New people come for those who died, and everybody without work gets some.</summary>
    private sealed class Caretaker : IOrderSource
    {
        private const SideId Side = SideId.Cyan;
        private const int WorkersAtAStation = 3;
        private readonly List<(DefinitionId Building, Vector3 At)> _buildings = [];
        private byte[] _roads = [];
        private int _guards;

        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            if (phase != MatchOrderPhase.BetweenTicks || match.Tick % (10 * TickRate.TicksPerSecond) != 0)
            {
                return;
            }

            BuildingState[] own = [.. match.Buildings.Where(building => building.Side == Side)];
            if (_roads.Length == 0)
            {
                _buildings.AddRange(own.Select(building => (building.Definition, building.Position)));
                _roads = match.Roads!.Codes.ToArray();
                _guards = match.Units.Count(unit => unit.Side == Side && unit.Gathering == null);
            }

            EntityId hq = match.StartingHqOf(Side);
            int people = match.Units.Concat(match.UnitsInside).Count(unit => unit.Side == Side && unit.Gathering != null);
            int wanted = own.Sum(PlacesAt) + own.Sum(building => match.Stores!.At(building.Id)?.Haulers ?? 0) + match.Fleet!.Lines.Count;
            Come(match.FactionOf(Side).OpeningUnits[0].Unit, wanted - people);
            Come(new DefinitionId("guard"), _guards - match.Units.Concat(match.UnitsInside).Count(unit => unit.Side == Side && unit.Gathering == null));

            Queue<EntityId> idle = new(match.Units.Where(unit => unit.Side == Side && unit.Gathering != null && match.IsUnitIdle(unit.Id) && !match.IsHauler(unit.Id)).Select(unit => unit.Id));
            foreach ((DefinitionId building, Vector3 at) in _buildings)
            {
                if (own.FirstOrDefault(each => each.Position == at) is not BuildingState stands)
                {
                    sink.Submit(Side, MatchOrder.PlaceBuilding(Side, building, match.BuildGrid.Near(match.Definitions.GetBuilding(building), at)));
                }
                else if (stands.IsUnderConstruction && !match.Units.Any(unit => unit.Builder?.ConstructionSite == stands.Id) && idle.TryDequeue(out EntityId builder))
                {
                    sink.Submit(Side, MatchOrder.ForUnits(MatchOrderKind.Build, Side, [builder], stands.Id));
                }
            }

            int cut = 0;
            while (cut < _roads.Length && (_roads[cut] == 0 || match.Roads!.Codes[cut] != 0))
            {
                cut++;
            }

            if (cut < _roads.Length && idle.TryDequeue(out EntityId digger))
            {
                (int X, int Z) cell = (cut % match.BuildGrid.CellsX, cut / match.BuildGrid.CellsX);
                sink.Submit(Side, MatchOrder.PlaceRoad(Side, RoadKind.Dirt, cell, cell, units: [digger]));
            }

            if (match.Fleet.Carts.Count(cart => cart.Side == Side) < match.Fleet.Lines.Count && own.FirstOrDefault(building => match.Fleet.YardOf(building.Id) is { Wanted: 0 }) is BuildingState yard)
            {
                sink.Submit(Side, MatchOrder.ForBuilding(MatchOrderKind.SetCartQueue, Side, yard.Id, 1));
            }

            foreach (BuildingState building in own.Where(building => !building.IsUnderConstruction))
            {
                bool isStation = match.Definitions.GetBuilding(building.Definition).StationGood != null;
                int there = isStation ? match.Units.Count(unit => unit.Gathering?.Station == building.Id)
                    : match.UnitsInsideOf(building.Id).Count + match.CountGoingToCrew(building.Id);
                for (; there < PlacesAt(building) && idle.TryDequeue(out EntityId worker); there++)
                {
                    sink.Submit(Side, MatchOrder.ForUnits(isStation ? MatchOrderKind.AssignWorker : MatchOrderKind.Crew, Side, [worker], building.Id));
                }
            }

            int PlacesAt(BuildingState building) => match.Definitions.GetBuilding(building.Definition) is var record && record.StationGood != null ? WorkersAtAStation
                : record.Crew != null ? record.Places : 0;

            void Come(DefinitionId unit, int count)
            {
                if (count > 0)
                {
                    ScenarioStaging.SpawnNear(match, Side, unit, count, match.GetBuilding(hq).Position, 3.5f, loaded: true);
                }
            }
        }
    }
}
