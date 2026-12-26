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
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>Where it builds: workshops round the HQ, Stations by their Deposits, a Depot by those that are far, and roads between them.</summary>
internal sealed partial class ColonyPlayer
{
    private readonly HashSet<EntityId> _joined = [];

    /// <summary>A Station may stand as far beside its Deposit as this before a new Depot is the better answer.</summary>
    private const float LongWalk = 5f;

    private bool OnRoadsOnly => _match.FactionOf(side).Roads is { CarriesOnRoadsOnly: true };

    private float CircleReach => _match.Mode.Stores!.DepotReach;

    /// <summary>What of the plan isn't there yet, in its order; with <paramref name="isPlaced"/> a site counts as there.</summary>
    private IEnumerable<ColonyPlan.Build> Missing(bool isPlaced = false, int? tiers = null)
    {
        for (int tier = 0; tier < (tiers ?? PlanTier + 1); tier++)
        {
            foreach (ColonyPlan.Build build in plan.Builds[tier])
            {
                DefinitionId id = new(build.Building);
                if (Own().Count(building => building.Definition == id && (isPlaced || !building.IsUnderConstruction) && !IsSpent(building)) < build.Count)
                {
                    yield return build;
                }
            }
        }
    }

    /// <summary>True for a Station whose Deposits run out while there isn't enough of its Good to go on without the next one.</summary>
    private bool IsSpent(BuildingState building) => GatheredAt(building) is DefinitionId good && IsDugOut(building) && (ReserveOf(good) > 0 || Stock(good) < 20);

    /// <summary>True for a Station with so little left round it that it is time for the next one, which costs some of the same Good.</summary>
    private bool IsDugOut(BuildingState building, int left = -1) => GatheredAt(building) is DefinitionId good && _match.Deposits.Where(deposit => deposit.Good == good && Distance(deposit.Position, building.Position) <= _match.Definitions.Rules.ResourceStationDepositRange) is var round
        && (left == 0 || !round.Any(deposit => deposit.Kind != DepositKind.Finite)) && round.Sum(deposit => deposit.RemainingYield) <= (left >= 0 ? left : ReserveOf(good) > 0 ? 200 : 30);

    private void Build()
    {
        foreach (BuildingState building in Standing())
        {
            // What the plan says last goes for all of a kind: with Coal at hand nobody burns Wood any more.
            string? recipe = plan.Builds.Take(PlanTier + 1).SelectMany(builds => builds).LastOrDefault(build => build.Recipe != null && build.Building == building.Definition.Value).Recipe;
            if (recipe != null && !_switched.Contains((building.Id, recipe)) && (Tier == 0 || _match.Definitions.TryGetRecipe(new DefinitionId(recipe), out FactoryRecipeRecord? burns) && burns.Inputs.All(input => Stock(input.Good) > 0)))
            {
                _switched.Add((building.Id, recipe));
                Submit(MatchOrder.SwitchRecipe(side, building.Id, new DefinitionId(recipe)));
            }
        }

        if (Own().Count(building => building.IsUnderConstruction) >= MostSites)
        {
            return;
        }

        // Waste stops the workshop it comes from, so it goes on a heap in good time.
        DefinitionId heap = new("waste_heap");
        if (_match.Definitions.GetBuilding(heap) is BuildingRecord heaps && Own().Count(building => building.Definition == heap) < heaps.MaxPerSide
            && _match.Definitions.Goods.Any(good => good.IsWaste && Stock(good.Id) >= 12 && !Own().Any(building => building.Definition == heap && (building.IsUnderConstruction || Heaped(building) is not { Amount: > 25 }) && (Heaped(building) is not { } has || has.Good == good.Id))))
        {
            Place(heaps, Hq.Position, InReach(Hq.Position));
            return;
        }

        if (LacksPylon() is var (pole, joins))
        {
            _ = Place(_match.Definitions.GetBuilding(new DefinitionId("pylon")), pole, joins);
            return;
        }

        if (LacksRod() is BuildingState bare && Stock("planks") >= 10 && Stock("metal") >= 5)
        {
            _ = Place(_match.Definitions.GetBuilding(new DefinitionId("lightning_rod")), bare.Position, _ => true);
            return;
        }

        // The homes get a Depot of their own for the shelf of their Commons.
        DefinitionId depot = new("depot");
        if (Standing("commons").FirstOrDefault(commons => _match.Stores!.CircleOf(commons.Id) == null) is BuildingState far && !Own().Any(building => building.IsUnderConstruction)
            && CanPay(_match.Definitions.GetBuilding(depot)))
        {
            BuildingState[] served = Served();
            if (Place(_match.Definitions.GetBuilding(depot), far.Position, at => Distance(at, far.Position) < CircleReach - 1f && LeavesCircles(served, at)))
            {
                return;
            }
        }

        // It saves up for the next thing, and goes on with the one after it only where there is no place for this one.
        foreach (ColonyPlan.Build next in Missing(isPlaced: true).Take(4).ToArray())
        {
            if (!CanPay(_match.Definitions.GetBuilding(new DefinitionId(next.Building))) || TryBuild(next))
            {
                return;
            }
        }
    }

    private bool CanPay(BuildingRecord record) => LackingFor(record).Length == 0;

    /// <summary>What it lacks for a building, with what the sites take and what it keeps for the next Station.</summary>
    private DefinitionId[] LackingFor(BuildingRecord record)
    {
        bool isFirst = !Own().Any(building => building.IsUnderConstruction);
        return [.. record.Cost.Where(cost => Stock(cost.Good) - Own().Sum(site => DueAt(site)[cost.Good]) < (isFirst ? 0 : cost.Amount) + (record.StationGood == cost.Good ? 0 : ReserveOf(cost.Good))).Select(cost => cost.Good)];
    }

    /// <summary>A building of metal that no Lightning rod keeps the Lightning from.</summary>
    private BuildingState? LacksRod() => !_match.FactionOf(side).CanPlace(new DefinitionId("lightning_rod")) || Own().Any(building => building.Definition == new DefinitionId("lightning_rod") && building.IsUnderConstruction) ? null
        : Standing().FirstOrDefault(building => building.Definition.Value is "generator" or "pylon" && !Standing("lightning_rod").Any(rod => Distance(rod.Position, building.Position) < 5f));

    /// <summary>Orders <paramref name="next"/> where it belongs, or first the Depot it needs; false when there is no place for it.</summary>
    private bool TryBuild(ColonyPlan.Build next)
    {
        BuildingRecord record = _match.Definitions.GetBuilding(new DefinitionId(next.Building));
        if (record.StationGood is DefinitionId good)
        {
            return PlaceStation(record, good);
        }

        if (next.At != null && Standing().FirstOrDefault(building => GatheredAt(building) == new DefinitionId(next.At)) is BuildingState station && _match.Stores!.CircleOf(station.Id)?.Depot is BuildingStores depot)
        {
            return Place(record, depot.Position, InReach(depot.Position)) || PlaceInYard(record);
        }

        if (record.Id == new DefinitionId("commons"))
        {
            // It counts for those who live near it.
            (Vector3 At, int People)[] homes = [.. Own().Select(home => (home.Position, _match.Definitions.GetBuilding(home.Definition).Housing)).Where(home => home.Housing > 0)];
            return homes.Select(home => home.At).Prepend(Square).Any(ground => Place(record, ground, at => homes.Where(home => Distance(home.At, at) < 13f).Sum(home => home.People) * 100 > homes.Sum(home => home.People) * 55));
        }

        if (IsHome(record))
        {
            // Homes and Shelters need little brought: they leave the ground round the HQ to the workshops.
            return (record.Housing > 0 ? GroundsRound(18f).Prepend(Square) : GroundsRound(18f).Where(ground => Distance(ground, HomeGround) > 6f)).Concat(GroundsRound(28f)).Concat(GroundsRound(38f)).Any(ground => Place(record, ground, at => Distance(at, Hq.Position) > CircleReach));
        }

        return Place(record, record.Shelter != null ? Vector3.Lerp(Hq.Position, HomeGround, 0.6f) : Hq.Position, InReach(Hq.Position)) || PlaceInYard(record);
    }

    /// <summary>Where the next Pylon goes on the way from the net of the HQ to a building without power; null when the net reaches all, or once the one that isn't there yet stands.</summary>
    private (Vector3 Near, Func<Vector3, bool> Suits)? LacksPylon()
    {
        const float wire = 7.8f;
        DefinitionId pylon = new("pylon");
        if (Tier == 0 || Own().Any(building => (building.IsUnderConstruction || building.Conditions.IsBroken) && building.Definition == pylon))
        {
            return null;
        }

        // An HQ without power feeds nothing: there the first Pylon stands by the first Generator.
        BuildingState? root = _match.Definitions.GetBuilding(Hq.Definition).Power is { WireReach: > 0 } ? Hq : Standing("pylon").MinBy(each => each.Id);
        if (root == null)
        {
            return Standing("generator").FirstOrDefault() is BuildingState first ? (first.Position, at => Distance(at, first.Position) < 3.8f) : null;
        }

        // Every Pylon that hangs together with it.
        List<BuildingState> net = [root];
        List<BuildingState> loose = [.. Standing("pylon").Where(each => each != root)];
        for (int i = 0; i < net.Count; i++)
        {
            net.AddRange(loose.Where(each => Distance(each.Position, net[i].Position) <= wire));
            loose.RemoveAll(net.Contains);
        }

        bool isGeneratorOff(BuildingState building) => building.Definition == new DefinitionId("generator") && !net.Any(from => IsFed(from, building));
        BuildingState? dark = Standing().FirstOrDefault(building => building.Definition != pylon && (isGeneratorOff(building) || (building.Definition == _hall && !net.Any(from => IsFed(from, building)))
            || (_match.WhyStopped(building)?.Steps.Any(step => step.Kind is ReasonKind.NoPylonNear or ReasonKind.CutFromGenerator && step.At == building.Id) == true && !net.Any(from => IsFed(from, building)))));
        if (dark == null)
        {
            return null;
        }

        BuildingState nearest = net.MinBy(building => Distance(building.Position, dark.Position))!;
        float far = Distance(nearest.Position, dark.Position);
        return (nearest.Position + ((dark.Position - nearest.Position) * (Math.Min(6.5f, far * 0.6f) / far)), at => Distance(at, nearest.Position) < wire && Distance(at, dark.Position) < far - 0.5f);

        bool IsFed(BuildingState from, BuildingState building) => Distance(from.Position, building.Position) <= (from.Id == Hq.Id ? 7.8f : 3.8f) + (building.Footprint.X * 0.5f);
    }

    /// <summary>The one kind of waste that lies on a heap, and how much; null for an empty one.</summary>
    private GoodAmount? Heaped(BuildingState heap) => _match.Stores!.At(heap.Id)?.Heap is GoodsStore store && _match.Stores.HeldIn(store) is { Count: > 0 } held ? held[0] : null;

    /// <summary>What it keeps for the next Station once the last one runs out: without Ore nobody builds a Station for Ore.</summary>
    private int ReserveOf(DefinitionId good) => Tier > 0 && good.Value is "ore" or "wood" or "petrified_wood" ? 15 : 0;

    private Func<Vector3, bool> InReach(Vector3 depot) => at => Distance(at, depot) is >= 4.2f and var far && far <= CircleReach - 0.1f;

    /// <summary>Once there is no more room round the HQ, a second Depot takes the workshops that don't fit. Lines bring what they need.</summary>
    private bool PlaceInYard(BuildingRecord record)
    {
        BuildingState[] yards = [.. Own().Where(building => _yards.Contains(building.Id))];
        if (yards.Any(yard => !yard.IsUnderConstruction && Place(record, yard.Position, InReach(yard.Position))))
        {
            return true;
        }

        if (Own().Any(building => building.IsUnderConstruction))
        {
            return false;
        }

        BuildingState[] served = Served();
        foreach (Vector3 ground in GroundsRound(26f).Concat(GroundsRound(36f)).Where(at => Distance(at, HomeGround) > 14f && yards.All(yard => Distance(yard.Position, at) > CircleReach)))
        {
            if (Place(_match.Definitions.GetBuilding(new DefinitionId("depot")), ground, at => LeavesCircles(served, at)))
            {
                _yards.Add(Own().Last(building => building.Definition == new DefinitionId("depot")).Id);
                return true;
            }
        }

        return false;
    }

    private readonly HashSet<EntityId> _yards = [];

    private BuildingState[] Served() => [.. Own().Where(building => _match.Stores!.CircleOf(building.Id) != null)];

    /// <summary>True where a new Depot takes nothing over that another serves.</summary>
    private bool LeavesCircles(BuildingState[] served, Vector3 at) => Distance(at, Hq.Position) > CircleReach + 6f
        && served.All(building => Distance(building.Position, at) > Distance(building.Position, _match.Stores!.CircleOf(building.Id)!.Depot.Position));

    private bool IsHome(BuildingRecord record) => record.Housing > 0 || (record.Shelter != null && record.Power == null);

    private bool PlaceStation(BuildingRecord record, DefinitionId good)
    {
        DepositState[] deposits = [.. _match.Deposits.Where(deposit => deposit.Good == good && !deposit.IsLeftAlone && !deposit.IsDepleted && !Own().Any(building => GatheredAt(building) == good && Distance(building.Position, deposit.Position) <= _match.Definitions.Rules.ResourceStationDepositRange))];
        BuildingState[] depots = [.. Own().Where(building => building.Id == Hq.Id || building.Definition == new DefinitionId("depot"))];
        if (deposits.Length == 0)
        {
            return false;
        }

        // The nearest Deposits first; behind rocks or between buildings the next ones have to do.
        BuildingState[] served = Served();
        DepositState[] nearest = [.. deposits.OrderBy(deposit => depots.Min(depot => Distance(depot.Position, deposit.Position))).Take(6)];
        foreach ((DepositState deposit, bool takesOver) in nearest.Select(deposit => (deposit, false)).Concat(nearest.Select(deposit => (deposit, true))))
        {
            foreach (BuildingState depot in depots.Where(depot => Distance(depot.Position, deposit.Position) <= CircleReach + LongWalk).OrderBy(depot => Distance(depot.Position, deposit.Position)))
            {
                if (Place(record, deposit.Position, at => depots.MinBy(each => Distance(at, each.Position)) == depot && Distance(at, depot.Position) <= CircleReach - 0.5f))
                {
                    return true;
                }
            }

            // Not so near that it takes over what another Depot serves, unless there is no other place.
            var toHq = Vector3.Normalize(Hq.Position - deposit.Position);
            if (Own().Any(building => building.IsUnderConstruction)
                || Place(_match.Definitions.GetBuilding(new DefinitionId("depot")), deposit.Position + (toHq * 6f), at => (takesOver ? depots.All(each => Distance(each.Position, at) > CircleReach) : LeavesCircles(served, at)) && Distance(at, deposit.Position) < CircleReach - 2f))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Where the homes stand: beside the circle of the HQ, where the fewest Deposits are in the way.</summary>
    private Vector3 HomeGround => _homeGround ??= GroundsRound(18f).First();

    /// <summary>Places in a ring round the HQ, those with the fewest Deposits, rocks and buildings about first.</summary>
    private IEnumerable<Vector3> GroundsRound(float radius) => Enumerable.Range(0, 12).Select(i => Hq.Position + new Vector3((float)Math.Cos(i * Math.PI / 6) * radius, 0f, (float)Math.Sin(i * Math.PI / 6) * radius))
        .OrderBy(at => (_match.CheckPlacement(side, new DefinitionId("depot"), at).Rejection == PlacementRejection.OutOfBounds ? 100 : 0) + (_match.Deposits.Count(deposit => Distance(deposit.Position, at) < 9f) * 5)
            + (_match.Map?.Obstacles.Count(rock => Distance(rock.GroundCenter, at) < 9f) ?? 0) + (Own().Count(building => Distance(building.Position, at) < 9f) * 4));

    private Vector3? _homeGround;

    /// <summary>The place that is kept free for the Commons: beside the homes, but where the haulers of the HQ still bring the Bread.</summary>
    private Vector3 Square => _square ??= Enumerable.Range(0, 23 * 23).Select(i => Hq.Position + new Vector3((i % 23) - 11, 0f, (i / 23) - 11)).OrderBy(at => Distance(at, HomeGround))
        .FirstOrDefault(at => Distance(at, Hq.Position) is > 8f and < 11.4f && new[] { (-1.5f, -1.5f), (-1.5f, 1.5f), (1.5f, -1.5f), (1.5f, 1.5f), (0f, 0f) }.All(off => _match.CheckPlacement(side, new DefinitionId("house"), at + new Vector3(off.Item1, 0f, off.Item2)).IsValid
            || _match.CheckPlacement(side, new DefinitionId("wood_station"), at + new Vector3(off.Item1, 0f, off.Item2)).IsValid), HomeGround);

    private Vector3? _square;

    /// <summary>What a site still wants brought.</summary>
    private GoodAmounts DueAt(BuildingState site) => _match.Stores!.At(site.Id)?.Taker is GoodsStore store && (site.IsUnderConstruction || site.Works.Planned != UpgradeKind.None)
        ? [.. (site.IsUnderConstruction ? _match.Definitions.GetBuilding(site.Definition).Cost : _match.DueForHome(site)).Select(cost => new GoodAmount(cost.Good, cost.Amount - _match.Stores.HeldIn(store)[cost.Good])).Where(cost => cost.Amount > 0)]
        : [];

    private readonly HashSet<(EntityId Building, string Recipe)> _switched = [];
    private HashSet<DefinitionId> _atHome = [];

    /// <summary>Places a building as near to <paramref name="near"/> as it goes, with a free cell all around it.</summary>
    private bool Place(BuildingRecord record, Vector3 near, Func<Vector3, bool> suits)
    {
        // In rows of five cells first, so that a street of one cell is left beside everything and little ground is lost.
        Vector3 hq = Hq.Position;
        foreach (Vector3 spot in Enumerable.Range(-9, 19).SelectMany(x => Enumerable.Range(-9, 19).Select(z => hq + new Vector3(x * 5f, 0f, z * 5f))).Where(spot => Distance(spot, near) <= 15f).OrderBy(spot => Distance(spot, near)))
        {
            PlacementCheck check = _match.CheckPlacement(side, record.Id, spot);
            if (record.StationGood == null && record.WidthCells >= 3 && check.IsValid && suits(check.Position) && HasSpace(record, check.Position))
            {
                Raise(record, check);
                return true;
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
                    Raise(record, check);
                    return true;
                }
            }
        }

        _refused.Add($"no place for {record.Id}");
        return false;
    }

    private bool HasSpace(BuildingRecord record, Vector3 at)
    {
        Vector2 half = new Vector2(record.WidthCells, record.DepthCells) * 0.5f;
        if (record.Id.Value is not ("commons" or "pylon") && _match.Mode.People != null && plan.Builds.Any(builds => builds.Any(build => build.Building == "commons"))
            && Math.Abs(Square.X - at.X) < half.X + 3.4f && Math.Abs(Square.Z - at.Z) < half.Y + 3.4f && !Own().Any(building => building.Definition == new DefinitionId("commons")))
        {
            return false;
        }

        float margin = record.WidthCells == 1 ? 0f : 0.9f;
        if (Own().Any(building => Math.Abs(building.Position.X - at.X) < half.X + (building.Footprint.X * 0.5f) + margin && Math.Abs(building.Position.Z - at.Z) < half.Y + (building.Footprint.Y * 0.5f) + margin))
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
        BuildingState? lonely = Own().Where(building => building.Id != Hq.Id && !_joined.Contains(building.Id) && (OnRoadsOnly || building.Definition.Value is "depot" or "cart_yard")).FirstOrDefault();
        if (lonely != null)
        {
            Join(lonely);
        }

        if (_match.Tick / TickRate.TicksPerSecond % 5 != 0)
        {
            return;
        }

        CartFleet fleet = _match.Fleet!;
        if (_match.Tick / TickRate.TicksPerSecond % 30 == 0 && _match.Roads!.PlansOf(side).Count == 0)
        {
            // Something was in the way, or a tree or a site cut the road since.
            _joined.RemoveWhere(id => _match.Buildings.FirstOrDefault(building => building.Id == id) is BuildingState building && (building.Conditions.IsBroken || building.IsUnderConstruction || _match.WhyStopped(building)?.Steps.Any(step => step.Kind == ReasonKind.NoRoad) == true
                || (building.Definition == new DefinitionId("depot") && fleet.Lines.Any(line => line.From == id || line.To == id) && fleet.Carts.Any(cart => cart.Side == side && cart.Activity == CartActivity.NoRoad))));
        }

        CartLine[] lines = [.. fleet.Lines.Where(line => line.Side == side)];
        (EntityId From, EntityId To, DefinitionId Good)[] ways = [.. Ways()];
        if (Array.Find(lines, line => !ways.Contains((line.From, line.To, line.Good))) is CartLine needless)
        {
            Submit(MatchOrder.ForBuilding(MatchOrderKind.RemoveLine, side, needless.Id));
        }

        // What workshops elsewhere lack comes before what only fills the HQ.
        ways = [.. ways.OrderBy(way => way.To == Hq.Id ? Stock(way.Good) : -1)];
        if (lines.Length >= plan.Lines[PlanTier] && ways.Any(way => way.To != Hq.Id && !lines.Any(line => line.From == way.From && line.To == way.To && line.Good == way.Good))
            && lines.Where(line => line.To == Hq.Id && Stock(line.Good) >= 25).MaxBy(line => Stock(line.Good)) is CartLine idle)
        {
            Submit(MatchOrder.ForBuilding(MatchOrderKind.RemoveLine, side, idle.Id));
        }

        foreach ((EntityId from, EntityId to, DefinitionId good) in ways)
        {
            if (lines.Length < plan.Lines[PlanTier] && !lines.Any(line => line.From == from && line.To == to && line.Good == good))
            {
                Submit(MatchOrder.DrawLine(side, from, to, good));
                break;
            }
        }

        int carts = fleet.Carts.Count(cart => cart.Side == side);
        if (Standing("cart_yard").FirstOrDefault() is BuildingState yard && fleet.YardOf(yard.Id) is CartYardState state && carts + state.Wanted < lines.Length + 1)
        {
            Submit(MatchOrder.ForBuilding(MatchOrderKind.SetCartQueue, side, yard.Id, state.Wanted + 1));
        }
    }

    /// <summary>What has to go from Depot to Depot: from the HQ what the workshops of the others use up and don't get there, and to it all that is gathered and made elsewhere.</summary>
    private IEnumerable<(EntityId From, EntityId To, DefinitionId Good)> Ways()
    {
        // Water and Grain stay where the farm is, unless the HQ needs them too. All else goes home.
        _atHome = [.. _match.Stores!.Goods.Where(good => good.Value is not ("water" or "grain")),
            .. Standing().Where(building => _match.Stores!.CircleOf(building.Id)?.Depot.Building == Hq.Id).Select(_match.ActiveRecipeOf).OfType<FactoryRecipeRecord>().SelectMany(recipe => recipe.Inputs).Select(input => input.Good)];
        foreach (IGrouping<EntityId, BuildingState> circle in Standing().Where(building => _match.Stores!.CircleOf(building.Id)?.Depot.Building is EntityId depot && depot != Hq.Id).GroupBy(building => _match.Stores!.CircleOf(building.Id)!.Depot.Building))
        {
            FactoryRecipeRecord[] recipes = [.. circle.Select(_match.ActiveRecipeOf).OfType<FactoryRecipeRecord>()];
            DefinitionId[] comes = [.. circle.Select(GatheredAt).OfType<DefinitionId>(), .. recipes.SelectMany(recipe => recipe.Outputs).Select(output => output.Good).Where(good => !_match.Definitions.GetGood(good).IsWaste)];
            DefinitionId[] used = [.. recipes.SelectMany(recipe => recipe.Inputs).Select(input => input.Good), .. circle.Where(building => building.Definition == new DefinitionId("commons")).SelectMany(_ => _shelf.DefaultIfEmpty(_comforts[0]))];
            foreach (DefinitionId good in used.Except(comes))
            {
                yield return (Hq.Id, circle.Key, good);
            }

            // What is used up where it is dug stays there once the HQ has some of it.
            foreach (DefinitionId good in comes.Where(good => !used.Contains(good) || (_atHome.Contains(good) && Stock(good) < 40)))
            {
                yield return (circle.Key, Hq.Id, good);
            }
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
        // Two roads that both end at the HQ don't meet there, so everything joins the largest net at its doors.
        HashSet<int> ends = [];
        foreach (int door in DoorsOf(Hq).Where(IsRoad))
        {
            if (!ends.Contains(door) && NetFrom(door) is { } net && net.Count > ends.Count)
            {
                ends = net;
            }
        }

        if (ends.Count == 0)
        {
            ends = [.. DoorsOf(Hq)];
        }

        Dictionary<int, int> from = [];
        PriorityQueue<int, float> open = new();
        foreach (int door in DoorsOf(building).Where(ground.IsFree))
        {
            from[door] = -1;
            open.Enqueue(door, 0f);
        }

        int end = -1;
        var costs = from.Keys.ToDictionary(cell => cell, _ => 0f);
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
        }

        for (int start = 0, i = 1; i < way.Count || way.Count == 1; i++)
        {
            if (i >= way.Count - 1 || way[i + 1] - way[i] != way[i] - way[i - 1])
            {
                int last = Math.Min(i, way.Count - 1);
                Lay((way[start] % grid.CellsX, way[start] / grid.CellsX), (way[last] % grid.CellsX, way[last] / grid.CellsX));
                start = last;
                if (last == way.Count - 1)
                {
                    break;
                }
            }
        }

        HashSet<int> NetFrom(int door)
        {
            HashSet<int> net = [door];
            Queue<int> along = new(net);
            while (along.TryDequeue(out int cell))
            {
                foreach (int next in new[] { cell - 1, cell + 1, cell - grid.CellsX, cell + grid.CellsX })
                {
                    if (next >= 0 && next < roads.Codes.Length && IsRoad(next) && net.Add(next))
                    {
                        along.Enqueue(next);
                    }
                }
            }

            return net;
        }

        bool IsRoad(int cell) => roads.At(cell).Kind is RoadKind.Dirt or RoadKind.Paved || roads.PlansOf(side).ContainsKey(cell);
        IEnumerable<int> DoorsOf(BuildingState of) => RoadGround.CellsUnder(grid, of.NavFootprint, 1f).Except(RoadGround.CellsUnder(grid, of.NavFootprint));
    }

    private DefinitionId? GatheredAt(BuildingState building) => _match.Definitions.GetBuilding(building.Definition).StationGood;

}
