using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>What the Company from Elsewhere does in the match (<see cref="CompanyStory"/>): it buys ground beside an HQ, builds on it, and hires Workers, who are out of the match while they work for it.</summary>
public sealed partial class Match
{
    /// <summary>How far from the HQ a plot begins at most, in cells.</summary>
    private const int PlotReach = 16;

    /// <summary>How many cells stay free between an HQ and a plot.</summary>
    private const int PlotGap = 1;

    /// <summary>How long somebody the Company hired looks for the way there, in seconds.</summary>
    private const int LongestWayToWork = 40;

    /// <summary>How many Workers a Side keeps, whoever hires.</summary>
    private const int WorkersKept = 2;

    private CompanyStory? Company => _story as CompanyStory;

    OrderRejection IEventHost.MayPay(SideId side, Payment price) =>
        price.Goods is GoodAmount goods ? Goods.Available(side, GoodsContext.SideWide, goods.Good) >= goods.Amount ? OrderRejection.None : OrderRejection.NotAffordable
        : SpendableOf(side) >= Credits.Of(price.Credits) ? OrderRejection.None : OrderRejection.NotEnoughCredits;

    void IEventHost.Take(SideId side, Payment price)
    {
        IEventHost host = this;
        if (price.Goods is GoodAmount goods)
        {
            host.TakeGoods(side, goods.Good, goods.Amount);
        }
        else
        {
            host.Charge(side, Credits.Of(price.Credits));
        }
    }

    void IEventHost.Give(SideId side, Payment payment)
    {
        IEventHost host = this;
        if (payment.Goods is GoodAmount goods)
        {
            host.GiveGoods(side, goods.Good, goods.Amount);
        }
        else
        {
            host.Pay(side, Credits.Of(payment.Credits));
        }
    }

    SideId IEventHost.PurseOf(SideId side) => OwnerOf(side);

    Vector3? IEventHost.FindPlot(SideId side, int cells)
    {
        if (_buildings.Find(building => building.Side == side && building.IsAlive && IsHq(building)) is not BuildingState hq)
        {
            return null;
        }

        int beside = ((int)(SimMath.Max(hq.Footprint.X, hq.Footprint.Y) / BuildGrid.CellSize) / 2) + PlotGap + ((cells + 1) / 2);
        Vector2 size = new(cells * BuildGrid.CellSize);
        IEnumerable<(int X, int Z)> around = Enumerable.Range(-beside - PlotReach, (2 * (beside + PlotReach)) + 1).SelectMany(x => Enumerable.Range(-beside - PlotReach, (2 * (beside + PlotReach)) + 1).Select(z => (x, z)));
        foreach ((int x, int z) in around.Where(cell => SimMath.Max(SimMath.Abs(cell.X), SimMath.Abs(cell.Z)) >= beside).OrderBy(cell => (cell.X * cell.X) + (cell.Z * cell.Z)))
        {
            Vector3 center = BuildGrid.SnapFootprint(hq.Position + (new Vector3(x, 0f, z) * BuildGrid.CellSize), size);
            if (IsPlotFree(center, cells))
            {
                return center with { Y = GroundHeightAt(center) };
            }
        }

        return null;
    }

    bool IEventHost.IsPlotFree(Vector3 center, int cells) => IsPlotFree(center, cells);

    private bool IsPlotFree(Vector3 center, int cells)
    {
        float half = cells * BuildGrid.CellSize * 0.5f;
        NavFootprint ground = new(center, new Vector2(half * 2f));
        if (SimMath.Abs(center.X) + half > Settings.MapSize.X * 0.5f || SimMath.Abs(center.Z) + half > Settings.MapSize.Y * 0.5f || OverlapsBuilding(center, half, half, _ => true) || _stakes.Exists(stake => stake.Overlaps(center, half, half))
            || _deposits.Exists(deposit => PlacementPreview.FootprintsOverlap(center, half, half, deposit.Position, Settings.DepositFootprint)) || GladeGrounds().Any(glade => PlacementPreview.FootprintsOverlap(center, half, half, glade.Center, glade.Size)))
        {
            return false;
        }

        if (Map?.Terrain is { } terrain && (!terrain.IsAreaWalkable(center, half, half) || terrain.IsNearRamp(center, half, half, Settings.RampBuildClearance) || !terrain.IsLevelArea(center, half, half)))
        {
            return false;
        }

        return !HasRoadOn(ground) && !OverlapsStaticObstacle(center, half, half) && IsBuildableGround(center with { Y = GroundHeightAt(center) }, half, half) && (!WaysStayOpen || KeepsWaysOpen(ground, AllSolids(), _ => true));
    }

    /// <summary>True over ground that somebody sold to the Company.</summary>
    private bool OverlapsPlot(Vector3 center, float halfX, float halfZ)
    {
        if (Company is not CompanyStory { Plots.Count: > 0 } company)
        {
            return false;
        }

        Vector2 size = new(company.PlotCells * BuildGrid.CellSize);
        return company.Plots.Exists(plot => PlacementPreview.FootprintsOverlap(center, halfX, halfZ, plot.Center, size));
    }

    EntityId IEventHost.Erect(DefinitionId building, Vector3 at) => Settle(SideId.Neutral, building, at);

    bool IEventHost.IsStanding(EntityId building) => _buildingsById.TryGetValue(building, out BuildingState? standing) && standing.IsAlive;

    void IEventHost.SettleAt(SideId side, DefinitionId building, Vector3 at)
    {
        LandOf(side)?.AddClaims(1);
        Settle(side, building, at);
    }

    private EntityId Settle(SideId side, DefinitionId building, Vector3 at)
    {
        BuildingRecord record = Definitions.GetBuilding(building);
        BuildingState built = CreateBuilding(side, record, BuildGrid.Near(record, at), underConstruction: false);
        Pathfinder.ApplyChanges();
        return built.Id;
    }

    void IEventHost.TakeDown(EntityId building)
    {
        if (_buildingsById.TryGetValue(building, out BuildingState? standing) && standing.IsAlive)
        {
            Remove(standing);
        }
    }

    IReadOnlyList<CompanyHand> IEventHost.Hire(SideId side, Vector3 at, int count)
    {
        List<UnitState> workers = [.. EveryUnit().Where(unit => unit.Side == side && unit.IsAlive && unit is { Gathering: not null, Hero: null, Retraining: null, Muster: null, Refuge: null, Protest: null, Hurt: null or { IsWounded: false, NeedsRemedy: false } } && !IsAwayForItself(unit))];
        UnitState[] hired =
        [
            .. workers.OrderBy(unit => unit.Inside.IsNone && IsUnitIdle(unit.Id) ? 0 : 1).ThenBy(unit => UnitMover.FlatDistance(unit.Position, at)).ThenBy(unit => unit.Id.Value).Take(SimMath.Clamp(workers.Count - WorkersKept, 0, count)),
        ];
        foreach (UnitState unit in hired)
        {
            CallOut(unit);
        }

        return [.. hired.Select(unit => new CompanyHand(side, unit.Definition, unit.Id, 0))];
    }

    bool IEventHost.GoInto(EntityId worker, EntityId building, int seconds)
    {
        if (!_unitsById.TryGetValue(worker, out UnitState? unit) || !_buildingsById.TryGetValue(building, out BuildingState? goal))
        {
            return false;
        }

        if (seconds >= LongestWayToWork || IsAtBuilding(unit, goal))
        {
            TakeOutOfMatch(unit);
            return true;
        }

        TryKeepWalkingTo(unit, goal);
        return false;
    }

    void IEventHost.BringBack(SideId side, DefinitionId worker, EntityId building)
    {
        BuildingState? door = _buildingsById.GetValueOrDefault(building) ?? _buildings.Find(each => each.Side == side && each.IsAlive && IsHq(each));
        if (door != null)
        {
            TryFindSpawnPoint(door, allowFallback: true, out Vector3 position, out float yaw);
            SpawnUnit(side, worker, position, yaw);
        }
    }

    void IEventHost.WorkFor(SideId side, DefinitionId works, int turn)
    {
        ValueList<FactoryRecipeRecord> recipes = Definitions.RecipesOf(works);
        if (recipes.Count == 0)
        {
            return;
        }

        IEventHost host = this;
        FactoryRecipeRecord recipe = recipes[turn % recipes.Count];
        if (_market != null && !recipe.Inputs.Concat(recipe.Outputs).All(each => _market.Trades(each.Good)))
        {
            return;
        }

        if (!recipe.Inputs.All(input => (_market?.ShelfOf(input.Good) ?? host.AmountOf(side, input.Good)) >= input.Amount))
        {
            return;
        }

        foreach (GoodAmount input in recipe.Inputs)
        {
            _ = _market != null ? _market.Take(input.Good, input.Amount).Hundredths : host.TakeGoods(side, input.Good, input.Amount);
        }

        foreach (GoodAmount output in recipe.Outputs)
        {
            if (_market != null)
            {
                _market.Put(output.Good, output.Amount);
            }
            else
            {
                host.GiveGoods(side, output.Good, output.Amount);
            }
        }
    }

    /// <summary>True for a Worker on its way to a job with the Company, who takes no Orders any more.</summary>
    internal bool IsHiredAway(EntityId unit) => Company?.IsHired(unit) == true;

    /// <summary>The Workers of <paramref name="side"/> that are at work for the Company: they come back, so their places stay taken.</summary>
    private IEnumerable<int> HalfPlacesOfHands(SideId side)
    {
        foreach (CompanyHand hand in Company?.Hands ?? [])
        {
            if (hand.Side == side && hand.Unit.IsNone)
            {
                yield return Definitions.GetUnit(hand.Definition).HalfPlaces;
            }
        }
    }

    /// <summary>True when the window of a shop beside its HQ shows the Seat of <paramref name="seat"/> what <paramref name="other"/> has.</summary>
    private bool SeesThroughShopWindow(SideId seat, SideId other) => Company?.ShowsStockpile(other, holder => Control.MayOrder(seat, holder)) == true;
}
