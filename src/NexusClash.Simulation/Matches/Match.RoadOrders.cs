using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Orders about roads. A road is drawn along cells, and its Goods are paid at once from wherever the Side has them: Depots first. Those
/// that can't take it are left out. Workers then lay it cell by cell, or it lies there at once for a Faction that does it so. Tearing up is
/// Workers' work for every Faction, as anyone's road may go, and gives nothing back; a cell that was paid and never laid does.
/// </summary>
public sealed partial class Match
{
    private OrderOutcome SubmitRoadOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = _roads == null || !_roads.Contains(order.Placement.GridX, order.Placement.GridZ) ? OrderRejection.InvalidOrder : OrderRejection.None;
        List<UnitState> units = [];
        if (rejection == OrderRejection.None && order.Units.Count > 0)
        {
            rejection = ResolveOwnUnits(issuer, order, out units);
            units.RemoveAll(unit => unit.Builder == null);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        int at = _roads!.IndexOf(order.Placement.GridX, order.Placement.GridZ);
        rejection = order.Kind switch
        {
            MatchOrderKind.WorkOnRoads => units.Count == 0 ? OrderRejection.CannotBuild : OrderRejection.None,
            _ when !_roads.Contains(order.RoadEnd.X, order.RoadEnd.Z) => OrderRejection.InvalidOrder,
            MatchOrderKind.PlaceRoad => PlaceRoad(issuer, order),
            _ => TearUpRoad(issuer, order),
        };
        if (rejection == OrderRejection.None && !SendToRoads(issuer, units, at) && order.Kind == MatchOrderKind.WorkOnRoads)
        {
            rejection = OrderRejection.NoRoadWork;
        }

        return OrderOutcome.Of(tag, order.Kind, rejection, refused: order.Units.Count);
    }

    /// <summary>
    /// What a road of <paramref name="kind"/> along <paramref name="cells"/> would lay on each, as far as <paramref name="side"/> knows, without
    /// changing anything. One that is there at once needs ground its Team sees; Workers may be sent where it has been.
    /// </summary>
    private List<DraftCell> DraftRoad(SideId side, RoadKind kind, IReadOnlyList<int> cells)
    {
        RoadNetwork roads = _roads ?? throw new InvalidOperationException("No roads in this Match mode.");
        byte[] codes = KnownRoads(side).ToArray();
        foreach ((int cell, RoadPlan plan) in roads.PlansOf(side))
        {
            if (!plan.IsTearUp)
            {
                codes[cell] = plan.Becomes.Code;
            }
        }

        VisibilityState least = LaysAtOnce(side) ? VisibilityState.Visible : VisibilityState.Explored;
        RoadGround ground = new(
            BuildGrid, roads.Cells, Map?.Terrain, KnownSolids(side).Concat(RoadGround.ObstaclesOf(Map)), codes,
            cell => !Fog.Enabled || Fog.TeamOf(side).Cells[cell] >= least);
        return ground.Draft(kind, cells);
    }

    /// <summary>What <paramref name="side"/> has to pay for <paramref name="draft"/>: a price for the road, by its number from 1, and what it and its crossings cost together; 0 when it can pay none of them.</summary>
    private (int Paid, GoodAmounts Cost) PriceRoad(SideId side, RoadKind kind, IReadOnlyList<DraftCell> draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return RoadPrices.Choose(_roads!.Rules, FactionOf(side), kind, draft, cell => RoadOrPlanAt(side, cell), cost => Goods.CanAfford(side, GoodsContext.SideWide, cost));
    }

    /// <summary>The roads as <paramref name="side"/> knows them: what an Order costs and does must not tell it more.</summary>
    private ReadOnlySpan<byte> KnownRoads(SideId side) => Fog.Enabled ? _roads!.SeenBy(Fog.TeamOf(side).Team.Index) : _roads!.Codes;

    private RoadCell RoadOrPlanAt(SideId side, int cell) =>
        _roads!.PlansOf(side).TryGetValue(cell, out RoadPlan plan) && !plan.IsTearUp ? plan.Becomes : new RoadCell(KnownRoads(side)[cell]);

    private bool LaysAtOnce(SideId side) => FactionOf(side).Roads is { LaysAtOnce: true };

    private OrderRejection PlaceRoad(SideId side, MatchOrder order)
    {
        RoadNetwork roads = _roads!;
        RoadKind kind = order.Road;
        if (kind == RoadKind.None)
        {
            return OrderRejection.InvalidOrder;
        }

        if (!MayMake(side, BuildRights.IdOf(kind)).IsAllowed)
        {
            return OrderRejection.NeedsTier;
        }

        if (Fog.Enabled)
        {
            // What it sees now, and not a few ticks ago.
            roads.Look(Fog.TeamOf(side));
        }

        List<DraftCell> draft = DraftRoad(side, kind, LineOf(order));
        List<DraftCell> laid = draft.FindAll(cell => cell.Answer == RoadAnswer.Free);
        if (RoadGround.RefusalOf(draft) is var refusal and not OrderRejection.None)
        {
            return refusal;
        }

        if (laid.Exists(cell => cell.Becomes.IsBarrier) && ShutsSomethingIn(side, laid.Where(cell => cell.Becomes.IsBarrier).Select(cell => cell.Cell)))
        {
            return OrderRejection.RailShutsIn;
        }

        (int paid, GoodAmounts cost) = PriceRoad(side, kind, laid);
        if (paid == 0 || !Goods.TryCharge(side, GoodsContext.SideWide, cost))
        {
            return OrderRejection.NotAffordable;
        }

        // A road over Rail-bed that is planned only adds the crossing to it.
        CancelPlans(side, [.. laid.Where(cell => RoadOrPlanAt(side, cell.Cell).Kind != cell.Becomes.Kind).Select(cell => cell.Cell)]);
        bool atOnce = LaysAtOnce(side);
        foreach (DraftCell cell in laid)
        {
            // What the fog hides may stand there: then that cell isn't laid, and its price is lost with the news.
            if (atOnce && IsRoadGroundFree(cell.Cell))
            {
                roads.Set(cell.Cell, cell.Becomes);
            }
            else if (!atOnce)
            {
                bool isKept = roads.PlansOf(side).TryGetValue(cell.Cell, out RoadPlan kept);
                int paidFor = isKept ? kept.Paid : RoadOrPlanAt(side, cell.Cell).Kind == cell.Becomes.Kind ? 0 : paid;
                roads.SetPlan(side, cell.Cell, new RoadPlan(cell.Becomes, paidFor, cell.Becomes.IsCrossing, 0f));
            }
        }

        return OrderRejection.None;
    }

    private OrderRejection TearUpRoad(SideId side, MatchOrder order)
    {
        RoadNetwork roads = _roads!;
        List<int> cells = LineOf(order);
        bool found = CancelPlans(side, cells) > 0;
        foreach (int cell in cells)
        {
            // It knows of the road and sees it; one it only remembers may be gone.
            if (roads.At(cell).Kind == RoadKind.None || !Fog.IsVisible(side, roads.CenterOf(cell)))
            {
                continue;
            }

            found = true;
            roads.SetPlan(side, cell, default);
        }

        return found ? OrderRejection.None : OrderRejection.NoRoadThere;
    }

    private List<int> LineOf(MatchOrder order) =>
        RoadGround.CellsBetween(BuildGrid, (order.Placement.GridX, order.Placement.GridZ), order.RoadEnd, order.RoadGoesAlongXFirst);

    /// <summary>Takes back what <paramref name="side"/> has planned on <paramref name="cells"/> with what was paid for it, and says on how many that was. A price is for a lot of cells, so it comes back for as many whole lots as there are fewer planned now.</summary>
    private int CancelPlans(SideId side, IReadOnlyList<int> cells)
    {
        RoadNetwork roads = _roads!;
        if (cells.Count == 0)
        {
            return 0;
        }

        Dictionary<(RoadKind Kind, int Paid), int> planned = PaidPlansOf(side);
        List<RoadPlan> cancelled = [];
        foreach (int cell in cells)
        {
            if (roads.PlansOf(side).TryGetValue(cell, out RoadPlan plan))
            {
                cancelled.Add(plan);
                roads.RemovePlan(side, cell);
            }
        }

        Dictionary<(RoadKind Kind, int Paid), int> left = PaidPlansOf(side);
        foreach (((RoadKind Kind, int Paid) price, int before) in planned.OrderBy(entry => entry.Key))
        {
            ValueList<RoadPriceRecord> prices = RoadPrices.Of(roads.Rules, FactionOf(side), price.Kind);
            int after = left.GetValueOrDefault(price);
            if (after < before && prices.Count > 0)
            {
                RoadPriceRecord paid = prices[price.Paid - 1];
                Goods.Deposit(side, GoodsContext.At(roads.CenterOf(cells[0])), paid.Goods.Times(paid.LotsIn(before) - paid.LotsIn(after)));
            }
        }

        Goods.Deposit(side, GoodsContext.At(roads.CenterOf(cells[0])), roads.Rules.Crossing.Back(cancelled.Count(plan => plan.PaidCrossing)));
        return cancelled.Count;
    }

    /// <summary>On how many cells <paramref name="side"/> has something planned for each kind and price it paid.</summary>
    private Dictionary<(RoadKind Kind, int Paid), int> PaidPlansOf(SideId side) =>
        _roads!.PlansOf(side).Values.Where(plan => plan.Paid > 0).CountBy(plan => (plan.Becomes.Kind, plan.Paid)).ToDictionary();

    /// <summary>Sends those of <paramref name="units"/> that can build to what is planned near <paramref name="near"/>; false when there is nothing.</summary>
    private bool SendToRoads(SideId side, List<UnitState> units, int near)
    {
        RoadNetwork roads = _roads!;
        bool sent = false;
        foreach (UnitState unit in units)
        {
            int cell = roads.NextPlanned(side, unit.Position, roads.CenterOf(near), float.PositiveInfinity);
            int close = roads.NextPlanned(side, roads.CenterOf(near), roads.CenterOf(near), roads.Rules.WorkReach);
            cell = close >= 0 ? close : cell;
            if (cell < 0)
            {
                return sent;
            }

            ClearOrders(unit);
            unit.Queue.Clear();
            unit.Mover.Stop(this);
            unit.RepathCooldown = 0f;
            roads.SetJob(unit.Id, cell);
            sent = true;
        }

        return sent;
    }

    private bool HasRoadJob(EntityId unit) => _roads is { HasJobs: true } roads && roads.JobOf(unit) != null;

    /// <summary>The cell of road <paramref name="unit"/> works on or walks to; null when it has no such Order.</summary>
    internal int? RoadWorkOf(EntityId unit) => _roads is { HasJobs: true } roads ? roads.JobOf(unit)?.Cell : null;

    /// <summary>One tick of a Worker that lays or tears up roads: it walks to its cell, works on it, and goes on to the next.</summary>
    private void TickRoadWork(UnitState unit)
    {
        if (_roads is not { HasJobs: true } roads || roads.JobOf(unit.Id) is not RoadJob job)
        {
            return;
        }

        if (!roads.PlansOf(unit.Side).TryGetValue(job.Cell, out RoadPlan plan))
        {
            GoOnWithRoads(unit, job.Cell);
            return;
        }

        // Nobody knows what became of a cell before their Team sees it.
        if (Fog.CellAt(unit.Side, roads.CenterOf(job.Cell)) == VisibilityState.Visible && !IsStillWanted(job.Cell, plan))
        {
            CancelPlans(unit.Side, [job.Cell]);
            GoOnWithRoads(unit, job.Cell);
            return;
        }

        NavFootprint ground = CellGround(job.Cell);
        if (!IsWithinReach(unit, ClosestEdgePoint(ground.Center, ground.Size, unit.Position), InteractionReachOf(unit)))
        {
            if (!unit.Mover.IsMoving && unit.RepathCooldown <= 0f)
            {
                unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
                if (!unit.Mover.TryMoveTo(this, ground.Center, RoadStoppingDistance, 1f))
                {
                    EndRoadJob(unit);
                }
            }

            return;
        }

        unit.Mover.Stop(this);
        float seconds = plan.IsTearUp ? roads.Rules.TearUpSeconds : roads.Rules.Of(plan.Becomes.Kind).DigSeconds;
        plan = plan with { WorkDone = plan.WorkDone + (TickRate.TickSeconds * WorkerSpeedOf(unit)) };
        if (plan.WorkDone < seconds)
        {
            roads.NoteWork(unit.Side, job.Cell, plan);
            return;
        }

        roads.RemovePlan(unit.Side, job.Cell);
        roads.Set(job.Cell, plan.Becomes);
        GoOnWithRoads(unit, job.Cell);
    }

    /// <summary>How close to the middle of a cell a Worker walks to work on it, in metres.</summary>
    private const float RoadStoppingDistance = 0.8f;

    /// <summary>False when somebody else changed what lies on <paramref name="cell"/>, or built there, so that <paramref name="plan"/> makes no sense any more.</summary>
    private bool IsStillWanted(int cell, RoadPlan plan)
    {
        RoadCell now = _roads!.At(cell);
        return plan.IsTearUp ? now.Kind != RoadKind.None
            : IsRoadGroundFree(cell) && now != plan.Becomes && !now.IsCrossing
            && (plan.Paid > 0 || now.Kind == plan.Becomes.Kind) // A crossing alone was paid for: the Rail-bed under it is gone.
            && (now.Kind != RoadKind.RailBed || plan.Becomes.IsCrossing)
            && (now.Kind is RoadKind.None or RoadKind.RailBed || plan.Becomes.IsCrossing || (plan.Becomes.Kind != RoadKind.RailBed && plan.Becomes.Kind > now.Kind));
    }

    private bool IsRoadGroundFree(int cell)
    {
        Vector3 center = _roads!.CenterOf(cell);
        const float half = NexusClash.Simulation.Buildings.BuildGrid.CellSize * 0.5f;
        return (Map == null || Map.Terrain.IsWalkable(cell))
            && !OverlapsBuilding(center, half, half, _ => true)
            && !_deposits.Exists(deposit => !deposit.IsDepleted && PlacementPreview.FootprintsOverlap(center, half, half, deposit.Position, Settings.DepositFootprint));
    }

    private void GoOnWithRoads(UnitState unit, int from)
    {
        RoadNetwork roads = _roads!;
        int next = roads.NextPlanned(unit.Side, unit.Position, roads.CenterOf(from), roads.Rules.WorkReach);
        if (next < 0)
        {
            EndRoadJob(unit);
            return;
        }

        roads.SetJob(unit.Id, next);
        unit.RepathCooldown = 0f;
    }

    private void EndRoadJob(UnitState unit)
    {
        _roads!.EndJob(unit.Id);
        unit.Mover.Stop(this);
    }
}
