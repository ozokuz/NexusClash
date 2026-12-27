using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Workers that carry something home from an open Map event (<see cref="IHandsOut"/>), one load per trip, until nothing is left there. A load belongs to nobody before it is in a Stockpile: one that is sent elsewhere
/// puts it down where it stands. The last loads are still brought home after the Close.
/// </summary>
public sealed partial class Match
{
    /// <summary>How long a load lies where it was put down, in seconds.</summary>
    private const float PutDownSeconds = 60f;

    /// <summary>In Unit id order.</summary>
    private readonly List<FetchErrand> _fetchErrands = [];

    /// <summary>What <paramref name="unit"/> carries home from an event or goes there for; null when it does something else.</summary>
    internal FetchErrand? FetchOf(EntityId unit)
    {
        int index = _fetchErrands.IndexOf(unit);
        return index < 0 ? null : _fetchErrands[index];
    }

    private OrderOutcome SubmitFetch(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = _event is not { Contest: IHandsOut contest } || _event.Id != order.Target ? OrderRejection.EventNotOpen : contest.MayFetch(this, issuer, order.Value);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            OrderRejection refused = SendToFetch(unit, order.Value);
            if (refused == OrderRejection.None)
            {
                unit.Queue.Clear();
            }

            tally.Add(refused);
        }

        return tally.Outcome();
    }

    private OrderRejection SendToFetch(UnitState unit, int spot)
    {
        if (unit.Gathering == null || unit.Hero != null)
        {
            return OrderRejection.OnlyWorkersThere;
        }

        // One that is loaded brings that home first, and then goes where it was sent.
        if (FetchOf(unit.Id) is FetchErrand running)
        {
            SetFetch(running with { Spot = spot });
            return OrderRejection.None;
        }

        if (GroundOfEventFor(unit.Side, unit.Position) is not ReservedPlace ground
            || !TryFindInteractionPoint(unit, ground.Footprint.Center, ground.Footprint.Size, InteractionReachOf(unit), out Vector3 point, out Vector3[]? path))
        {
            return OrderRejection.DestinationUnreachable;
        }

        ClearOrders(unit);
        _fetchErrands.Add(new FetchErrand(unit.Id, unit.Side, spot, ground.Footprint, null, EntityId.None));
        _fetchErrands.Sort((a, b) => a.Unit.CompareTo(b.Unit));
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    /// <summary>One tick of a Worker that fetches: it walks on, takes a load or puts it into the Stockpile.</summary>
    private void TickFetch(UnitState unit)
    {
        if (_fetchErrands.Count == 0 || FetchOf(unit.Id) is not FetchErrand errand)
        {
            return;
        }

        if (errand.Load is not GoodAmount load)
        {
            if (_event?.Contest is not IHandsOut contest)
            {
                FinishFetch(unit);
            }
            else if (StepTo(unit, errand.At, FinishFetch))
            {
                if (contest.HandOut(this, unit.Side, errand.Spot) is GoodAmount taken)
                {
                    // Where Goods lie somewhere, what an event hands out comes into the world here.
                    _stores?.Note(GoodsFlow.Deposited, [taken]);
                    SetFetch(errand with { Load = taken, Home = NearestHomeOf(unit)?.Id ?? EntityId.None });
                }
                else
                {
                    FinishFetch(unit);
                }
            }

            return;
        }

        if (!_buildingsById.TryGetValue(errand.Home, out BuildingState? home) || !home.IsOperational || home.Side != unit.Side)
        {
            home = NearestHomeOf(unit);
            if (home == null)
            {
                FinishFetch(unit);
                return;
            }

            SetFetch(errand with { Home = home.Id });
        }

        if (StepTo(unit, home.NavFootprint, FinishFetch))
        {
            BringHome(unit, load, home);
            SetFetch(errand with { Load = null, Home = EntityId.None });
        }
    }

    /// <summary>Puts <paramref name="load"/> into the Stockpile, or into <paramref name="home"/> where Goods lie somewhere. What has no room there lies before it.</summary>
    private void BringHome(UnitState unit, GoodAmount load, BuildingState home)
    {
        if (_stores is not LocalStores stores)
        {
            ((IEventHost)this).GiveGoods(unit.Side, load.Good, load.Amount);
            return;
        }

        int fits = SimMath.Min(load.Amount, stores.RoomAt(home.Id, load.Good));
        if (fits > 0)
        {
            NoteUsedFromHand(load with { Amount = fits });
            Goods.Deposit(unit.Side, AtBuilding(home), load.Good, fits);
        }

        GiveBack(unit.Side, load with { Amount = load.Amount - fits }, unit.Position);
    }

    private BuildingState? NearestHomeOf(UnitState unit)
    {
        BuildingState? nearest = null;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == unit.Side && building.IsOperational && (nearest == null || DistanceToEdge(building, unit.Position) < DistanceToEdge(nearest, unit.Position)))
            {
                nearest = building;
            }
        }

        return nearest;
    }

    private void SetFetch(FetchErrand errand) => _fetchErrands[_fetchErrands.IndexOf(errand.Unit)] = errand;

    /// <summary>Ends what <paramref name="unit"/> fetches, as it does something else from now on. What it carries stays on the ground for anybody.</summary>
    private void DropFetch(EntityId unit)
    {
        if (FetchOf(unit) is FetchErrand errand)
        {
            _fetchErrands.Remove(errand);
            if (errand.Load is GoodAmount load && _unitsById.TryGetValue(unit, out UnitState? carrier))
            {
                if (_stores != null)
                {
                    GiveBack(errand.Side, load, carrier.Position);
                    return;
                }

                DropPile(load.Good, carrier.Position, load.Amount, PutDownSeconds);
            }
        }
    }

    private void FinishFetch(UnitState unit)
    {
        DropFetch(unit.Id);
        unit.Mover.Stop(this);
        if (unit.Queue.Count == 0)
        {
            SendHome(unit);
        }
    }

    /// <summary>Drops the errands of those who are gone.</summary>
    private void TickFetches() => _fetchErrands.RemoveAll(errand => !_unitsById.TryGetValue(errand.Unit, out UnitState? unit) || !unit.IsAlive);
}
