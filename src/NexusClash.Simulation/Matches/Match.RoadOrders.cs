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
/// The Orders about roads. A road is drawn along cells, and its Goods are paid at once by the nearest HQs and Depots (Match.RoadPayments.cs).
/// Cells that can't take it are left out. Workers then lay it cell by cell, or it lies there at once for a Faction that does it so. Tearing up is
/// Workers' work for every Faction, as anyone's road may go, and gives nothing back; a cell that was paid and never laid does.
/// </summary>
public sealed partial class Match
{
    private OrderOutcome SubmitRoadOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        if (_roads is not RoadNetwork roads)
        {
            return OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidOrder, order.Units.Count);
        }

        OrderRejection rejection = !roads.Contains(order.Placement.GridX, order.Placement.GridZ) ? OrderRejection.InvalidOrder : OrderRejection.None;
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

        int at = roads.IndexOf(order.Placement.GridX, order.Placement.GridZ);
        rejection = order.Kind switch
        {
            MatchOrderKind.WorkOnRoads => units.Count == 0 ? OrderRejection.CannotBuild : OrderRejection.None,
            _ when !roads.Contains(order.RoadEnd.X, order.RoadEnd.Z) => OrderRejection.InvalidOrder,
            MatchOrderKind.PlaceRoad => PlaceRoad(roads, issuer, order),
            _ => TearUpRoad(roads, issuer, order),
        };
        if (rejection == OrderRejection.None && !SendToRoads(roads, issuer, units, at) && order.Kind == MatchOrderKind.WorkOnRoads)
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
        VisibilityState least = LaysAtOnce(side, kind) ? VisibilityState.Visible : VisibilityState.Explored;
        return RoadGroundOf(roads, side, RoadsAndPlansOf(roads, side), least).Draft(kind, cells);
    }

    /// <summary>The roads <paramref name="side"/> knows, with those it has planned over them.</summary>
    private byte[] RoadsAndPlansOf(RoadNetwork roads, SideId side)
    {
        byte[] codes = KnownRoads(roads, side).ToArray();
        foreach ((int cell, RoadPlan plan) in roads.PlansOf(side))
        {
            if (!plan.IsTearUp)
            {
                codes[cell] = plan.Becomes.Code;
            }
        }

        return codes;
    }

    private RoadGround RoadGroundOf(RoadNetwork roads, SideId side, byte[] codes, VisibilityState least, IEnumerable<NavFootprint>? keptFree = null) => new(
        BuildGrid, roads.Cells, Map?.Terrain, KnownSolids(side, withPieces: false).Concat(RoadGround.ObstaclesOf(Map)).Concat(keptFree ?? []), codes,
        cell => !Fog.Enabled || Fog.TeamOf(side).Cells[cell] >= least);

    /// <summary>The roads as <paramref name="side"/> knows them: what an Order costs and does must not tell it more.</summary>
    private ReadOnlySpan<byte> KnownRoads(RoadNetwork roads, SideId side) => Fog.Enabled ? roads.SeenBy(Fog.TeamOf(side).Team.Index) : roads.Codes;

    private RoadCell RoadOrPlanAt(RoadNetwork roads, SideId side, int cell) =>
        roads.PlansOf(side).TryGetValue(cell, out RoadPlan plan) && !plan.IsTearUp ? plan.Becomes : new RoadCell(KnownRoads(roads, side)[cell]);

    private bool LaysAtOnce(SideId side) => FactionOf(side).Roads is { LaysAtOnce: true };

    private OrderRejection PlaceRoad(RoadNetwork roads, SideId side, MatchOrder order)
    {
        RoadKind kind = order.Road;
        if (kind == RoadKind.None || kind > RoadKind.Track || (kind == RoadKind.Track && roads.Rules.Track == null))
        {
            return OrderRejection.InvalidOrder;
        }

        List<int> line = LineOf(order);
        if (MayMake(side, BuildRights.IdOf(kind), place: line.Count > 0 ? roads.CenterOf(line[0]) : null) is { IsAllowed: false } locked)
        {
            return OrderRejections.Of(locked);
        }

        if (Fog.Enabled)
        {
            // What it sees now, and not a few ticks ago.
            roads.Look(Fog.TeamOf(side));
        }

        List<DraftCell> draft = DraftRoad(side, kind, line);
        List<DraftCell> laid = draft.FindAll(cell => cell.Answer == RoadAnswer.Free);
        if (RoadGround.RefusalOf(draft) is var refusal and not OrderRejection.None)
        {
            return refusal;
        }

        if (laid.Exists(cell => cell.Becomes.IsBarrier) && ShutsSomethingIn(roads, side, laid.Where(cell => cell.Becomes.IsBarrier).Select(cell => cell.Cell)))
        {
            return OrderRejection.RailShutsIn;
        }

        // A road over Rail-bed that lies there or is planned only adds the crossing to it.
        List<int> bought = [.. laid.Where(cell => RoadOrPlanAt(roads, side, cell.Cell).Kind != cell.Becomes.Kind).Select(cell => cell.Cell)];
        bool laysAtOnce = LaysAtOnce(side, kind);
        // What stands on pieces of a fill is planned by everybody, and laid once somebody has cleared it.
        HashSet<int> uncleared = [.. laid.Select(cell => cell.Cell).Where(cell => PiecesOn(CellGround(roads, cell)).Count > 0)];
        bool atOnce = laysAtOnce && uncleared.Count == 0;
        if (!TryPayRoad(roads, side, kind, laid, bought.Count, atOnce, out int payment, out int crossingPayment, out OrderRejection unpaid))
        {
            return unpaid;
        }

        CancelPlans(roads, side, bought);
        foreach (DraftCell cell in laid)
        {
            // What the fog hides may stand there: then that cell isn't laid, and its price is lost with the news.
            if (atOnce && IsRoadGroundFree(roads, cell.Cell))
            {
                roads.Set(cell.Cell, cell.Becomes);
                NoteRoadLaid(side, cell.Cell);
            }
            else if (!atOnce)
            {
                int paidBy = bought.Contains(cell.Cell) ? payment : roads.PlansOf(side).GetValueOrDefault(cell.Cell).Payment;
                RoadPlan plan = new(cell.Becomes, paidBy, cell.Becomes.IsCrossing ? crossingPayment : 0, 0f);
                if (laysAtOnce && !uncleared.Contains(cell.Cell) && IsRoadGroundFree(roads, cell.Cell))
                {
                    FinishRoad(roads, side, cell.Cell, plan);
                }
                else
                {
                    roads.SetPlan(side, cell.Cell, plan);
                }
            }
        }

        return OrderRejection.None;
    }

    private OrderRejection TearUpRoad(RoadNetwork roads, SideId side, MatchOrder order)
    {
        List<int> cells = LineOf(order);
        bool found = CancelPlans(roads, side, cells) > 0;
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

    /// <summary>Sends those of <paramref name="units"/> that can build to what is planned near <paramref name="near"/>; false when there is nothing.</summary>
    private bool SendToRoads(RoadNetwork roads, SideId side, List<UnitState> units, int near)
    {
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
            GoOnWithRoads(roads, unit, job.Cell);
            return;
        }

        // Nobody knows what became of a cell before their Team sees it.
        if (Fog.CellAt(unit.Side, roads.CenterOf(job.Cell)) == VisibilityState.Visible && !IsStillWanted(roads, job.Cell, plan))
        {
            CancelPlans(roads, unit.Side, [job.Cell]);
            GoOnWithRoads(roads, unit, job.Cell);
            return;
        }

        if (TickRoadClearing(roads, unit, job))
        {
            return;
        }

        NavFootprint ground = CellGround(roads, job.Cell);
        if (!IsWithinReach(unit, ClosestEdgePoint(ground.Center, ground.Size, unit.Position), InteractionReachOf(unit)))
        {
            if (!unit.Mover.IsMoving && unit.RepathCooldown <= 0f)
            {
                unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
                if (!unit.Mover.TryMoveTo(this, ground.Center, roads.Rules.StandReach, 1f))
                {
                    GoOnAlongTheRim(roads, unit, job.Cell);
                }
            }

            return;
        }

        unit.Mover.Stop(this);
        float seconds = plan.IsTearUp ? roads.Rules.TearUpSeconds : LaysAtOnce(unit.Side, plan.Becomes.Kind) ? 0f : roads.Rules.Of(plan.Becomes.Kind).DigSeconds;
        plan = plan with { WorkDone = plan.WorkDone + (TickRate.TickSeconds * WorkerSpeedOf(unit)) };
        if (plan.WorkDone < seconds)
        {
            roads.NoteWork(unit.Side, job.Cell, plan);
            return;
        }

        if (plan.IsTearUp)
        {
            NoteRoadCut(roads, job.Cell, unit.Side);
        }

        FinishRoad(roads, unit.Side, job.Cell, plan);
        GoOnWithRoads(roads, unit, job.Cell);
    }

    private void FinishRoad(RoadNetwork roads, SideId side, int cell, RoadPlan plan)
    {
        roads.FinishPlan(side, cell, plan);
        roads.Set(cell, plan.Becomes);
        if (!plan.IsTearUp)
        {
            NoteRoadLaid(side, cell);
        }
    }

    /// <summary>False when somebody else changed what lies on <paramref name="cell"/>, or built there, so that <paramref name="plan"/> makes no sense any more.</summary>
    private bool IsStillWanted(RoadNetwork roads, int cell, RoadPlan plan)
    {
        RoadCell now = roads.At(cell);
        if (!plan.IsTearUp && now.Kind == RoadKind.Track)
        {
            return IsRoadGroundFree(roads, cell) && !plan.Becomes.IsCrossing;
        }

        return plan.IsTearUp ? now.Kind != RoadKind.None
            : IsRoadGroundFree(roads, cell) && now != plan.Becomes && !now.IsCrossing
            && (plan.Payment > 0 || now.Kind == plan.Becomes.Kind) // A crossing alone was paid for: the Rail-bed under it is gone.
            && (now.Kind != RoadKind.RailBed || plan.Becomes.IsCrossing)
            && (now.Kind is RoadKind.None or RoadKind.RailBed || plan.Becomes.IsCrossing || (plan.Becomes.Kind != RoadKind.RailBed && plan.Becomes.Kind > now.Kind));
    }

    /// <summary>True when a road can be laid on <paramref name="cell"/>, at once or once the pieces of a fill there are cleared.</summary>
    private bool IsRoadGroundFree(RoadNetwork roads, int cell)
    {
        Vector3 center = roads.CenterOf(cell);
        const float half = NexusClash.Simulation.Buildings.BuildGrid.CellSize * 0.5f;
        return (Map == null || Map.Terrain.IsWalkable(cell))
            && !CoverStandsOn(center)
            && !OverlapsBuilding(center, half, half, _ => true)
            && !DepositsTouching(center, half, half).Any(deposit => deposit.Fill == null && !deposit.IsDepleted && PlacementPreview.FootprintsOverlap(center, half, half, deposit.Position, deposit.Footprint));
    }

    private void GoOnWithRoads(RoadNetwork roads, UnitState unit, int from)
    {
        int next = roads.NextPlanned(unit.Side, unit.Position, roads.CenterOf(from), roads.Rules.WorkReach);
        if (next < 0)
        {
            EndRoadJob(roads, unit);
            return;
        }

        roads.SetJob(unit.Id, next);
        unit.RepathCooldown = 0f;
    }

    private void EndRoadJob(RoadNetwork roads, UnitState unit)
    {
        _clearing.Remove(unit.Id);
        roads.EndJob(unit.Id);
        unit.Mover.Stop(this);
    }
}
