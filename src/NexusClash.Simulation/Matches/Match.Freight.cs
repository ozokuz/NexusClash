using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Freight: Goods a building makes or takes in are in the Stockpile at once, and their Side pays for the way from there to its nearest
/// HQ or Warehouse. A Side always pays, and goes below zero when it must. The ways of a Side are searched once and kept
/// until a building, a Deposit or one of its stores changes, never for a load.
/// </summary>
public sealed partial class Match
{
    private readonly Dictionary<SideId, SideWays> _ways = new();
    private GroundCorners? _groundCorners;

    /// <summary>How often the ways of a Side were searched; tests ask it.</summary>
    internal int WaySearches { get; private set; }

    /// <summary>What <paramref name="side"/> pays for each piece that comes in at <paramref name="building"/>; nothing without Freight.</summary>
    public Credits FreightOf(EntityId building) => _buildingsById.TryGetValue(building, out BuildingState? state) ? FreightOf(state) : default;

    /// <summary>The Freight of a piece that comes in at <paramref name="building"/> with the toll on its way.</summary>
    private Credits FreightOf(BuildingState building)
    {
        Credits each = FreightWithoutToll(building);
        return _cards.Count == 0 ? each : each + (TollOf(building, each)?.Toll ?? default);
    }

    private Credits FreightWithoutToll(BuildingState building) =>
        Mode.Logistics == LogisticsKind.FreightedStockpile && Mode.Economy?.Freight is FreightRecord freight
            ? Lowered(freight.CostOf(WaysOf(building.Side).From(building.NavFootprint)), CostPerMilleOf(building.Side, LoweredCost.Freight, building))
            : default;

    /// <summary>Puts what came in at <paramref name="building"/> into its Side's Goods, or its Out-tray, and charges the Freight.</summary>
    private void Deliver(BuildingState building, GoodAmounts goods)
    {
        Credits each = FreightWithoutToll(building);
        PayToll(building, each, PiecesOf(goods));
        Deliver(building.Side, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.Building }, goods, each);
    }

    private static long PiecesOf(GoodAmounts goods) => goods.Sum(amount => (long)SimMath.Max(0, amount.Amount));

    /// <summary>Puts <paramref name="goods"/> into <paramref name="side"/>'s and charges <paramref name="each"/> a piece for their way.</summary>
    private void Deliver(SideId side, GoodsContext at, GoodAmounts goods, Credits each)
    {
        foreach (GoodAmount amount in goods)
        {
            NoteUsed(side, amount.Good);
        }

        Goods.Deposit(side, at, goods);
        if (BooksOf(side) is SideBooks books)
        {
            books.Owe(new Credits(each.Hundredths * PiecesOf(goods)));
            SellForDebt(side, books, goods);
        }
    }

    /// <summary>Puts <paramref name="amount"/> of <paramref name="good"/> that a Unit brought to <paramref name="building"/> into its Side's Goods, with the Freight and the scent of it.</summary>
    /// <param name="fromWorker">True for the cargo of a Worker, which the match counts already where Goods lie in stores.</param>
    private void HandIn(BuildingState building, DefinitionId good, int amount, bool fromWorker = false)
    {
        GoodsContext at = new(building.Id, building.Position);
        if (_stores != null && fromWorker)
        {
            _stores.PutAway(building.Side, at, good, amount);
        }
        else
        {
            Deliver(building.Side, at, [new GoodAmount(good, amount)], FreightOf(building));
        }

        LeaveScent(building.Id, good, amount);
    }

    private SideWays WaysOf(SideId side)
    {
        List<NavFootprint> stores = [];
        List<EntityId> ids = [];
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && IsStore(building))
            {
                stores.Add(building.NavFootprint);
                ids.Add(building.Id);
            }
        }

        if (_ways.TryGetValue(side, out SideWays? known) && known.IsStill(Pathfinder, _leaving.Count, ids))
        {
            return known;
        }

        WaySearches++;
        WalkingGround ground = new(GroundCorners, AllSolids());
        SideWays ways = new(ground, ground.DistancesFrom(stores), Pathfinder.NavigationVersion, Pathfinder.PendingRemovals.Count, _leaving.Count, ids);
        _ways[side] = ways;
        return ways;
    }

    /// <summary>True for a finished HQ or Warehouse, where Goods can go.</summary>
    private bool IsStore(BuildingState building) =>
        building.IsAlive && !building.IsUnderConstruction && Definitions.GetBuilding(building.Definition).IsStore;

    private GroundCorners GroundCorners => _groundCorners ??= new GroundCorners(BuildGrid, Map?.Terrain);

    /// <summary>Everything that stands on the Map, whoever knows of it. With <paramref name="near"/> it leaves out Deposits too far from there to matter to walking round it.</summary>
    private IEnumerable<NavFootprint> AllSolids(NavFootprint? near = null)
    {
        IEnumerable<NavFootprint> solids = _buildings.Where(building => building.IsAlive && building.IsSolid).Select(building => building.NavFootprint)
            .Concat(DepositsRound(near).Where(deposit => !deposit.IsDepleted).Select(FootprintOf))
            .Concat(CoverSolids());
        return _exchange is Exchange exchange ? solids.Append(exchange.NavFootprint) : solids;
    }

    /// <summary>What <paramref name="side"/>'s Team knows to stand on the Map, as its view shows it. With <paramref name="near"/> as <see cref="AllSolids"/>.</summary>
    /// <param name="withPieces">False to leave out the pieces of a fill, which Workers clear away.</param>
    private IEnumerable<NavFootprint> KnownSolids(SideId side, NavFootprint? near = null, bool withPieces = true)
    {
        IEnumerable<NavFootprint> solids = _buildings.Where(building => building.IsAlive && building.IsSolid && Fog.HasDiscovered(side, building.Id)).Select(building => building.NavFootprint)
            .Concat(DepositsRound(near).Where(deposit => !deposit.IsDepleted && (withPieces || deposit.Fill == null) && KnowsDeposit(side, deposit.Id)).Select(FootprintOf))
            .Concat(KnownCoverSolids(side));
        return _exchange is Exchange exchange ? solids.Append(exchange.NavFootprint) : solids;
    }

    /// <summary>In a mode with an economy no building may close the last way between the HQs, with Claims or without: Freight, Traders and races need it.</summary>
    private bool WaysStayOpen => Mode.Economy != null;

    private IEnumerable<DepositState> DepositsRound(NavFootprint? near) => near is NavFootprint place
        ? DepositsTouching(place.Center, (place.Size.X * 0.5f) + WalkingGround.RoundReach, (place.Size.Y * 0.5f) + WalkingGround.RoundReach)
        : _deposits;

    /// <summary>True when a building on <paramref name="added"/> leaves a way between the HQs, among all that stands or only what <paramref name="knownTo"/>'s Team knows of.</summary>
    private bool KeepsWaysOpen(NavFootprint added, SideId? knownTo = null)
    {
        using FogOfWar.StillScope still = Fog.WhileNothingMoves();
        return CanWalkRound(added, knownTo) || new WalkingGround(GroundCorners, knownTo is SideId side ? KnownSolids(side) : AllSolids()).KeepsWaysOpen(
            added,
            [.. _buildings.Where(building => building.IsAlive && IsHq(building) && (knownTo is not SideId viewer || Fog.HasDiscovered(viewer, building.Id))).Select(building => building.NavFootprint)]);
    }

    /// <summary>True when <paramref name="added"/> closes no way because one can walk round it, which most places are and takes no search.</summary>
    private bool CanWalkRound(NavFootprint added, SideId? knownTo = null) =>
        new WalkingGround(GroundCorners, knownTo is SideId side ? KnownSolids(side, added) : AllSolids(added)).CanWalkRound(added);

    /// <summary>The ways of one Side to its stores, and what they were searched for.</summary>
    private sealed record SideWays(WalkingGround Ground, int[] Distances, int NavigationVersion, int PendingRemovals, int LeavingDeposits, List<EntityId> Stores)
    {
        public bool IsStill(IPathfinder pathfinder, int leavingDeposits, List<EntityId> stores) =>
            NavigationVersion == pathfinder.NavigationVersion && PendingRemovals == pathfinder.PendingRemovals.Count && LeavingDeposits == leavingDeposits && Stores.SequenceEqual(stores);

        public int? From(NavFootprint building) => Ground.WayFrom(Distances, building);

        public bool Pass(NavFootprint building, System.Numerics.Vector3 place, float within) => Ground.WayPasses(Distances, building, place, within);
    }
}
