using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>Carts and lines as a viewer knows them: its Team's with all about them, another's only where it sees them, and never their lines.</summary>
public static partial class Observer
{
    private static CartsView? CartsFor(Match match, SideId? viewer)
    {
        if (match.Fleet is not CartFleet fleet)
        {
            return null;
        }

        List<CartView> carts = [];
        SortedDictionary<int, CrossingView> crossings = [];
        foreach (((int cell, SideId side), CrossingWait wait) in fleet.Waits)
        {
            if (IsTeam(match, viewer, side) && wait.Seconds >= 0.5f)
            {
                CrossingView known = crossings.GetValueOrDefault(cell) ?? new CrossingView(cell, 0, 0f, null);
                crossings[cell] = known with { Seconds = SimMath.Max(known.Seconds, wait.Seconds) };
            }
        }

        foreach (CartState cart in fleet.Carts)
        {
            bool team = IsTeam(match, viewer, cart.Side);
            // Whoever waits for its Goods sees where a Cart on a deal is, wherever that is.
            EntityId deal = DealOf(match, cart, viewer);
            bool seen = team || viewer is not SideId eyes || match.Fog.IsVisibleTo(eyes, cart.Id);
            if (!seen && deal.IsNone)
            {
                continue;
            }

            bool waits = cart.CanDrive && cart.Waited > TickRate.TicksPerSecond;
            float seconds = cart.Waited * TickRate.TickSeconds;
            carts.Add(new CartView(cart.Id, cart.Side, cart.Position, cart.Yaw, cart.Hp, fleet.Rules.MaxHp, cart.Load, cart.IsBroken, waits)
            {
                Puller = team || (seen && cart.IsHarnessed) ? cart.Puller : EntityId.None,
                HasBeast = match.HasBeast(cart.Id),
                Deal = deal,
                IsTaken = match.IsTaken(cart.Id),
                IsInConvoy = fleet.LineOf(cart.Line) is { IsConvoy: true },
                Detail = team ? new CartDetail(cart.Line, cart.Activity, cart.Goal, cart.WaitsAt, seconds) : null,
            });
            if (team && waits && cart.WaitsAt >= 0)
            {
                CrossingView known = crossings.GetValueOrDefault(cart.WaitsAt) ?? new CrossingView(cart.WaitsAt, 0, 0f, null);
                crossings[cart.WaitsAt] = known with { Waiting = known.Waiting + 1, Seconds = SimMath.Max(known.Seconds, seconds) };
            }
        }

        foreach ((int cell, RoadSides axis) in fleet.Signs)
        {
            if (viewer == null || match.Fog.IsVisible(viewer.Value, fleet.Roads.CenterOf(cell)))
            {
                CrossingView known = crossings.GetValueOrDefault(cell) ?? new CrossingView(cell, 0, 0f, null);
                crossings[cell] = known with { FirstAlongX = (axis & RoadSides.East) != 0 };
            }
        }

        List<LineView> lines = [];
        foreach (CartLine line in fleet.Lines)
        {
            if (IsTeam(match, viewer, line.Side))
            {
                lines.Add(new LineView(line.Id, line.Side, line.From, line.To, line.Good, line.ReturnGood, line.Wanted, fleet.CountOn(line))
                {
                    Delivered = line.Delivered.There,
                    LastDelivered = line.LastDelivered.There,
                    Returned = line.Delivered.Back,
                    LastReturned = line.LastDelivered.Back,
                    DepartEvery = line.DepartEvery,
                    LeavesIn = match.SecondsToDeparture(line),
                    Escorts = fleet.Escorts.Values.Count(escorted => escorted == line.Id),
                });
            }
        }

        return new CartsView([.. carts], [.. lines], [.. crossings.Values]);
    }

    /// <summary>What a Worker with a Cart is doing; null when it has none.</summary>
    private static UnitActivity? CartActivityOf(Match match, UnitState unit) => match.Fleet?.CartOf(unit.Id) is not CartState cart ? null
        : new UnitActivity(cart.IsHarnessed ? (match.IsTaken(cart.Id) ? UnitActivityKind.DrivingTakenCart : UnitActivityKind.PullingCart) : UnitActivityKind.MovingToCart);

    private static CartYardView? CartYardOf(Match match, BuildingState building)
    {
        if (match.Fleet is not CartFleet fleet || fleet.YardOf(building.Id) is not CartYardState yard)
        {
            return null;
        }

        float seconds = fleet.Rules.BuildSeconds;
        return new CartYardView(
            yard.Wanted,
            yard.IsBuilding ? SimMath.Clamp(yard.Elapsed / seconds, 0f, 1f) : null,
            yard.IsBuilding ? SimMath.Max(0f, seconds - yard.Elapsed) : 0f,
            fleet.CountOf(building.Side, match.OwnerOfBuilding),
            fleet.Rules.MaxPerSide);
    }

    private static GoodAmounts KeepsOf(LocalStores stores, BuildingStores at)
    {
        List<GoodAmount> keeps = [];
        for (int good = 0; good < stores.Goods.Count; good++)
        {
            if (at.KeepOf(good) is > 0 and int amount)
            {
                keeps.Add(new GoodAmount(stores.Goods[good], amount));
            }
        }

        return [.. keeps];
    }
}
