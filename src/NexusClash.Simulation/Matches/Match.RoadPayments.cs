using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Who pays for a road: the HQs and Depots nearest to it first, and only those a Worker can walk from to the road. What is never laid comes
/// back to whoever paid it, so planning a road carries no Goods anywhere. When that Depot is gone, it is with those Goods as with the others
/// that lay in it: a part lies where it stood.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far from the wall of a building somebody sets out, in metres, and how near to a cell of road is near enough to work on it.</summary>
    private const float SettingOutDistance = 0.65f;
    private const float NearRoadDistance = 0.5f;

    /// <summary>
    /// Charges <paramref name="side"/> for <paramref name="laid"/>, where <paramref name="cells"/> cells of road are new, with the first price it can pay; false with the reason when it can pay none.
    /// What Workers lay later is noted as two payments, one for the road and one for its crossings; each is 0 for a road that is there
    /// <paramref name="atOnce"/>, and where there is nothing to pay for.
    /// </summary>
    private bool TryPayRoad(RoadNetwork roads, SideId side, RoadKind kind, List<DraftCell> laid, int cells, bool atOnce, out int payment, out int crossingPayment, out OrderRejection rejection)
    {
        (payment, crossingPayment, rejection) = (0, 0, OrderRejection.None);
        List<EntityId> depots = _stores is LocalStores own ? DepotsToPayRoad(roads, own, side, laid) : [];
        int price = PriceOf(cost => _stores?.CanAfford(depots, cost) ?? Goods.CanAfford(side, GoodsContext.SideWide, cost));
        if (price == 0)
        {
            rejection = _stores is LocalStores all && PriceOf(cost => all.CanAfford([.. all.Buildings.Where(at => at.Side == side).Select(at => at.Building)], cost)) > 0
                ? OrderRejection.NoDepotForRoad
                : OrderRejection.NotAffordable;
            return false;
        }

        int crossings = laid.Count(cell => cell.Becomes.IsCrossing);
        List<DepotCharge> charges = Pay(RoadPrices.Of(roads.Rules, FactionOf(side), kind) is { Count: > 0 } prices ? prices[price - 1].For(cells) : []);
        List<DepotCharge> crossingCharges = Pay(roads.Rules.Crossing.For(crossings));
        if (!atOnce)
        {
            payment = roads.NotePayment(side, kind, price, cells, charges);
            crossingPayment = roads.NotePayment(side, RoadKind.None, price: 1, crossings, crossingCharges);
        }

        return true;

        int PriceOf(System.Func<GoodAmounts, bool> canPay) =>
            RoadPrices.Choose(roads.Rules, FactionOf(side), kind, laid, cell => RoadOrPlanAt(roads, side, cell), canPay).Paid;

        List<DepotCharge> Pay(GoodAmounts cost)
        {
            if (_stores is LocalStores stores)
            {
                return stores.Charge(depots, cost);
            }

            Goods.TryCharge(side, GoodsContext.SideWide, cost);
            return [];
        }
    }

    /// <summary>The HQs and Depots of <paramref name="side"/> from which a Worker can walk to a road along <paramref name="laid"/>, the nearest first.</summary>
    private List<EntityId> DepotsToPayRoad(RoadNetwork roads, LocalStores stores, SideId side, List<DraftCell> laid)
    {
        List<(float Distance, EntityId Depot)> near = [];
        foreach (BuildingStores at in stores.Buildings)
        {
            if (at.Side != side || at.Depot == null || !IsOpenForGoods(at.Building))
            {
                continue;
            }

            BuildingState depot = _buildingsById[at.Building];
            Vector3 nearest = laid.Select(cell => roads.CenterOf(cell.Cell)).MinBy(center => DistanceToEdge(depot, center));
            if (CanWalkToCell(depot, nearest))
            {
                near.Add((DistanceToEdge(depot, nearest), at.Building));
            }
        }

        return [.. near.OrderBy(depot => depot.Distance).ThenBy(depot => depot.Depot).Select(depot => depot.Depot)];
    }

    /// <summary>True when there is a way on foot from a side of <paramref name="building"/> onto the cell of road round <paramref name="cell"/> or one next to it, as nobody stands on Rail-bed.</summary>
    private bool CanWalkToCell(BuildingState building, Vector3 cell)
    {
        Vector2 beside = (building.Footprint * 0.5f) + new Vector2(SettingOutDistance);
        List<Vector3> starts = Around(building.Position, beside.X, beside.Y, []);
        List<Vector3> ends = Around(cell, BuildGrid.CellSize, BuildGrid.CellSize, [cell]);
        return starts.Exists(start => ends.Exists(end => Pathfinder.FindPath(start, end).IsComplete));

        List<Vector3> Around(Vector3 middle, float x, float z, Vector3[] first)
        {
            List<Vector3> ground = [];
            foreach (Vector3 point in (Vector3[])[.. first, middle + new Vector3(x, 0f, 0f), middle - new Vector3(x, 0f, 0f), middle + new Vector3(0f, 0f, z), middle - new Vector3(0f, 0f, z)])
            {
                if (TrySampleNavMesh(point with { Y = GroundHeightAt(point) }, NearRoadDistance, out Vector3 free))
                {
                    ground.Add(free);
                }
            }

            return ground;
        }
    }

    /// <summary>Takes back what <paramref name="side"/> has planned on <paramref name="cells"/> with what was paid for it, and says on how many that was. A price is for a lot of cells, so it comes back for as many lots as its Order needs fewer now.</summary>
    private int CancelPlans(RoadNetwork roads, SideId side, IReadOnlyList<int> cells)
    {
        int cancelled = 0;
        SortedDictionary<int, int> takenBack = [];
        foreach (int cell in cells)
        {
            if (!roads.PlansOf(side).TryGetValue(cell, out RoadPlan plan))
            {
                continue;
            }

            cancelled++;
            roads.RemovePlan(side, cell);
            foreach (int payment in new[] { plan.Payment, plan.CrossingPayment })
            {
                takenBack[payment] = takenBack.GetValueOrDefault(payment) + 1;
            }
        }

        foreach ((int id, int count) in takenBack)
        {
            if (roads.PaymentOf(side, id) is not RoadPayment payment)
            {
                continue;
            }

            GoodAmounts back = payment.Kind == RoadKind.None ? roads.Rules.Crossing.Back(payment.Cells, payment.Cells - count)
                : RoadPrices.Of(roads.Rules, FactionOf(side), payment.Kind) is { Count: > 0 } prices ? prices[payment.Price - 1].Back(payment.Cells, payment.Cells - count)
                : [];
            payment.TakeBack(count);
            PayBack(side, payment, back, roads.CenterOf(cells[0]));
        }

        roads.ForgetSpentPayments(side);
        return cancelled;
    }

    /// <summary>Gives <paramref name="back"/> to whoever paid it; of several, the last one to pay gets its own first.</summary>
    private void PayBack(SideId side, RoadPayment payment, GoodAmounts back, Vector3 at)
    {
        if (_stores is not LocalStores stores)
        {
            Goods.Deposit(side, GoodsContext.At(at), back);
            return;
        }

        foreach (GoodAmount amount in back)
        {
            int left = amount.Amount;
            for (int i = payment.Charges.Count - 1; i >= 0 && left > 0; i--)
            {
                DepotCharge charge = payment.Charges[i];
                int returned = charge.Good == amount.Good ? SimMath.Min(left, charge.Amount) : 0;
                if (returned <= 0)
                {
                    continue;
                }

                left -= returned;
                payment.Charges[i] = charge with { Amount = charge.Amount - returned };
                if (!stores.TryPayBack(side, charge.Depot, amount.Good, returned))
                {
                    GoodAmounts orphaned = [new GoodAmount(amount.Good, returned)];
                    stores.Note(GoodsFlow.Deposited, orphaned);
                    Spill(orphaned, charge.Place, stores.Rules.CrateShare, GoodsFlow.LostWithBuilding);
                }
            }
        }
    }
}
