using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>Where it builds: workshops round the HQ, Stations by their Deposits, a Depot by those that are far, and roads between them.</summary>
internal sealed partial class ColonyPlayer
{
    private readonly HashSet<EntityId> _joined = [];

    /// <summary>A Station may stand as far beside its Deposit as this before a new Depot is the better answer.</summary>
    private const float LongWalk = 9f;

    private bool OnRoadsOnly => _match.FactionOf(side).Roads is { CarriesOnRoadsOnly: true };

    private float CircleReach => _match.Mode.Stores!.DepotReach;

    /// <summary>The first thing of the plan that isn't there yet; null when all of it is, or stands there to be built.</summary>
    private ColonyPlan.Build? NextBuild(bool isPlaced = false)
    {
        for (int tier = 0; tier <= PlanTier; tier++)
        {
            foreach (ColonyPlan.Build build in plan.Builds[tier])
            {
                DefinitionId id = new(build.Building);
                if (Own().Count(building => building.Definition == id && (isPlaced || !building.IsUnderConstruction)) < build.Count)
                {
                    return build;
                }
            }
        }

        return null;
    }

    private void Build()
    {
        foreach (BuildingState building in Standing())
        {
            string[] recipes = [.. plan.Builds.SelectMany(builds => builds).Where(build => build.Recipe != null && build.Building == building.Definition.Value).Select(build => build.Recipe!)];
            if (recipes.Length > 0 && recipes[Math.Min(recipes.Length - 1, Standing(building.Definition.Value).Count(other => other.Id.Value < building.Id.Value))] is string recipe && _switched.Add(building.Id))
            {
                Submit(MatchOrder.SwitchRecipe(side, building.Id, new DefinitionId(recipe)));
            }
        }

        if (Own().Count(building => building.IsUnderConstruction) >= MostSites || NextBuild(isPlaced: true) is not { } next)
        {
            return;
        }

        BuildingRecord record = _match.Definitions.GetBuilding(new DefinitionId(next.Building));
        if (Own().Any(building => building.IsUnderConstruction) && record.Cost.Any(cost => Stock(cost.Good) - Own().Sum(site => DueAt(site)[cost.Good]) < cost.Amount))
        {
            return;
        }

        if (record.StationGood is DefinitionId good)
        {
            PlaceStation(record, good);
        }
        else if (next.At != null && Standing().FirstOrDefault(building => GatheredAt(building) == new DefinitionId(next.At)) is BuildingState station && _match.Stores!.CircleOf(station.Id)?.Depot is BuildingStores depot)
        {
            Place(record, depot.Position, at => Distance(at, depot.Position) <= CircleReach - 0.5f);
        }
        else if (IsHome(record))
        {
            // Homes and Shelters need little brought: they leave the ground round the HQ to the workshops.
            Place(record, HomeGround, at => Distance(at, Hq.Position) > CircleReach);
        }
        else
        {
            Place(record, record.Shelter != null || record.Id == new DefinitionId("commons") ? Vector3.Lerp(Hq.Position, HomeGround, 0.6f) : Hq.Position, at => Distance(at, Hq.Position) is >= 4.9f and var far && far <= CircleReach - 0.1f);
        }
    }

    private bool IsHome(BuildingRecord record) => record.Housing > 0 || (record.Shelter != null && record.Power == null);

    private void PlaceStation(BuildingRecord record, DefinitionId good)
    {
        DepositState[] deposits = [.. _match.Deposits.Where(deposit => deposit.Good == good && !deposit.IsLeftAlone && !deposit.IsDepleted)];
        BuildingState[] depots = [.. Own().Where(building => building.Id == Hq.Id || building.Definition == new DefinitionId("depot"))];
        if (deposits.Length == 0)
        {
            return;
        }

        (BuildingState depot, DepositState deposit) = depots.SelectMany(depot => deposits.Select(deposit => (depot, deposit))).MinBy(pair => Distance(pair.depot.Position, pair.deposit.Position));
        if (Distance(depot.Position, deposit.Position) <= CircleReach + LongWalk)
        {
            Place(record, deposit.Position, at => depots.MinBy(each => Distance(at, each.Position)) == depot && Distance(at, depot.Position) <= CircleReach - 0.5f);
        }
        else if (!Own().Any(building => building.IsUnderConstruction))
        {
            // Not so near that it takes over what another Depot serves.
            BuildingState[] served = [.. Own().Where(building => _match.Stores!.CircleOf(building.Id) != null)];
            Vector3 toHq = Vector3.Normalize(Hq.Position - deposit.Position);
            Place(_match.Definitions.GetBuilding(new DefinitionId("depot")), deposit.Position + (toHq * 6f),
                at => Distance(at, Hq.Position) > CircleReach + 6f && served.All(building => Distance(building.Position, at) > Distance(building.Position, _match.Stores!.CircleOf(building.Id)!.Depot.Position)));
        }
    }

    /// <summary>Where the homes stand: beside the circle of the HQ, where the fewest Deposits are in the way.</summary>
    private Vector3 HomeGround => _homeGround ??= Enumerable.Range(0, 8).Select(i => Hq.Position + new Vector3((float)Math.Cos(i * Math.PI / 4) * 18f, 0f, (float)Math.Sin(i * Math.PI / 4) * 18f))
        .MinBy(at => (_match.CheckPlacement(side, new DefinitionId("depot"), at).Rejection == PlacementRejection.OutOfBounds ? 100 : 0) + (_match.Deposits.Count(deposit => Distance(deposit.Position, at) < 9f) * 5) + (_match.Map?.Obstacles.Count(rock => Distance(rock.GroundCenter, at) < 9f) ?? 0));

    private Vector3? _homeGround;

    /// <summary>What a site still wants brought.</summary>
    private GoodAmounts DueAt(BuildingState site) => _match.Stores!.At(site.Id)?.Taker is GoodsStore store && (site.IsUnderConstruction || site.Works.Planned != UpgradeKind.None)
        ? [.. (site.IsUnderConstruction ? _match.Definitions.GetBuilding(site.Definition).Cost : _match.DueForHome(site)).Select(cost => new GoodAmount(cost.Good, cost.Amount - _match.Stores.HeldIn(store)[cost.Good])).Where(cost => cost.Amount > 0)]
        : [];

    private readonly HashSet<EntityId> _switched = [];

    /// <summary>Places a building as near to <paramref name="near"/> as it goes, with a free cell all around it.</summary>
    private void Place(BuildingRecord record, Vector3 near, Func<Vector3, bool> suits)
    {
        // In rows of five cells first, so that a street of one cell is left beside everything and little ground is lost.
        Vector3 hq = Hq.Position;
        foreach (Vector3 spot in Enumerable.Range(-9, 19).SelectMany(x => Enumerable.Range(-9, 19).Select(z => hq + new Vector3(x * 5f, 0f, z * 5f))).Where(spot => Distance(spot, near) <= 15f).OrderBy(spot => Distance(spot, near)))
        {
            PlacementCheck check = _match.CheckPlacement(side, record.Id, spot);
            if (record.StationGood == null && record.WidthCells >= 3 && check.IsValid && suits(check.Position) && HasSpace(record, check.Position))
            {
                Submit(MatchOrder.PlaceBuilding(side, record.Id, check.Placement));
                return;
            }
        }

        for (float radius = 0f; radius <= 16f; radius += 1f)
        {
            int steps = Math.Max(1, (int)(radius * 5f));
            for (int i = 0; i < steps; i++)
            {
                double angle = Math.Tau * i / steps;
                Vector3 spot = near + new Vector3((float)Math.Cos(angle) * radius, 0f, (float)Math.Sin(angle) * radius);
                PlacementCheck check = _match.CheckPlacement(side, record.Id, spot);
                if (check.IsValid && suits(check.Position) && HasSpace(record, check.Position))
                {
                    Submit(MatchOrder.PlaceBuilding(side, record.Id, check.Placement));
                    return;
                }
            }
        }

        _refused.Add($"no place for {record.Id}");
    }

    private bool HasSpace(BuildingRecord record, Vector3 at)
    {
        Vector2 half = new Vector2(record.WidthCells, record.DepthCells) * 0.5f;
        if (Own().Any(building => Math.Abs(building.Position.X - at.X) < half.X + (building.Footprint.X * 0.5f) + 0.9f && Math.Abs(building.Position.Z - at.Z) < half.Y + (building.Footprint.Y * 0.5f) + 0.9f))
        {
            return false;
        }

        for (float x = -half.X + 0.5f; x < half.X; x++)
        {
            for (float z = -half.Y + 0.5f; z < half.Y; z++)
            {
                if (_match.BuildGrid.TryCellAt(at + new Vector3(x, 0f, z), out int cellX, out int cellZ) && _match.Roads!.IndexOf(cellX, cellZ) is int cell
                    && (_match.Roads.At(cell).Kind != RoadKind.None || _match.Roads.PlansOf(side).ContainsKey(cell)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Joins each Depot, and for those who carry on roads only each building, to the roads of the HQ, then draws the lines and orders Carts for them.</summary>
    private void LayWays()
    {
        BuildingState? lonely = Own().Where(building => building.Id != Hq.Id && !_joined.Contains(building.Id) && (OnRoadsOnly || building.Definition == new DefinitionId("depot"))).FirstOrDefault();
        if (lonely != null)
        {
            Join(lonely);
        }

        if (_match.Tick / TickRate.TicksPerSecond % 5 != 0)
        {
            return;
        }

        CartFleet fleet = _match.Fleet!;
        CartLine[] lines = [.. fleet.Lines.Where(line => line.Side == side)];
        foreach ((BuildingState station, DefinitionId good) in Standing().Select(building => (building, GatheredAt(building) ?? (building.Definition == new DefinitionId("bakery") ? new DefinitionId("bread") : null))).Where(pair => pair.Item2 != null).Select(pair => (pair.building, pair.Item2!.Value)))
        {
            if (lines.Length < plan.Lines[PlanTier] && _match.Stores!.CircleOf(station.Id)?.Depot.Building is EntityId depot && depot != Hq.Id && !lines.Any(line => line.From == depot && line.Good == good))
            {
                Submit(MatchOrder.DrawLine(side, depot, Hq.Id, good));
                break;
            }
        }

        int carts = fleet.Carts.Count(cart => cart.Side == side);
        if (Standing("cart_yard").FirstOrDefault() is BuildingState yard && fleet.YardOf(yard.Id) is CartYardState state && carts + state.Wanted < lines.Length + 1)
        {
            Submit(MatchOrder.ForBuilding(MatchOrderKind.SetCartQueue, side, yard.Id, state.Wanted + 1));
        }
    }

    /// <summary>Lays a Dirt road from <paramref name="building"/> the shortest way to the HQ or a road that leads there.</summary>
    private void Join(BuildingState building)
    {
        RoadNetwork roads = _match.Roads!;
        BuildGrid grid = _match.BuildGrid;
        IEnumerable<NavFootprint> solids = Own().Concat(_match.Buildings.Where(other => other.Side != side)).Select(other => other.NavFootprint)
            .Concat(_match.Deposits.Where(deposit => !deposit.IsDepleted).Select(deposit => new NavFootprint(deposit.Position, _match.Settings.DepositFootprint)))
            .Concat(RoadGround.ObstaclesOf(_match.Map));
        RoadGround ground = new(grid, roads.Cells, _match.Map?.Terrain, solids, roads.Codes.ToArray(), _ => true);
        HashSet<int> ends = [.. DoorsOf(Hq)];
        foreach (BuildingState other in Own().Where(other => _joined.Contains(other.Id)))
        {
            ends.UnionWith(DoorsOf(other).Where(cell => roads.At(cell).Kind != RoadKind.None || roads.PlansOf(side).ContainsKey(cell)));
        }

        // Every cell of a road counts: all of them lead to the HQ.
        for (int cell = 0; cell < roads.Codes.Length; cell++)
        {
            if (Distance(roads.CenterOf(cell), Hq.Position) < 80f && (roads.At(cell).Kind != RoadKind.None || roads.PlansOf(side).ContainsKey(cell)) && _ours.Contains(cell))
            {
                ends.Add(cell);
            }
        }

        Dictionary<int, int> from = [];
        PriorityQueue<int, float> open = new();
        foreach (int door in DoorsOf(building).Where(ground.IsFree))
        {
            from[door] = -1;
            open.Enqueue(door, 0f);
        }

        int end = -1;
        Dictionary<int, float> costs = from.Keys.ToDictionary(cell => cell, _ => 0f);
        while (open.TryDequeue(out int cell, out float cost))
        {
            if (ends.Contains(cell))
            {
                end = cell;
                break;
            }

            if (cost > costs[cell])
            {
                continue;
            }

            foreach (int next in new[] { cell - 1, cell + 1, cell - grid.CellsX, cell + grid.CellsX })
            {
                int back = from[cell];
                float far = cost + 1f + (back >= 0 && next - cell != cell - back ? 0.5f : 0f);
                if (next >= 0 && next < roads.Codes.Length && Math.Abs((next % grid.CellsX) - (cell % grid.CellsX)) <= 1 && ground.IsFree(next) && far < costs.GetValueOrDefault(next, float.MaxValue))
                {
                    (costs[next], from[next]) = (far, cell);
                    open.Enqueue(next, far);
                }
            }
        }

        _joined.Add(building.Id);
        if (end < 0)
        {
            _refused.Add($"no way from {building.Definition}");
            return;
        }

        List<int> way = [];
        for (int cell = end; cell >= 0; cell = from[cell])
        {
            way.Add(cell);
            _ours.Add(cell);
        }

        for (int start = 0, i = 1; i < way.Count || way.Count == 1; i++)
        {
            if (i >= way.Count - 1 || way[i + 1] - way[i] != way[i] - way[i - 1])
            {
                int last = Math.Min(i, way.Count - 1);
                Submit(MatchOrder.PlaceRoad(side, RoadKind.Dirt, (way[start] % grid.CellsX, way[start] / grid.CellsX), (way[last] % grid.CellsX, way[last] / grid.CellsX)));
                start = last;
                if (last == way.Count - 1)
                {
                    break;
                }
            }
        }

        IEnumerable<int> DoorsOf(BuildingState of) => RoadGround.CellsUnder(grid, of.NavFootprint, 1f).Except(RoadGround.CellsUnder(grid, of.NavFootprint));
    }

    private DefinitionId? GatheredAt(BuildingState building) => _match.Definitions.GetBuilding(building.Definition).StationGood;

    private readonly HashSet<int> _ours = [];
}
