using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Carts in a Match mode that has them (<see cref="CartsRecord"/>, ADR 0027): each tick every Cart does the next thing it has to
/// (Match.CartTrips.cs), the traffic moves them all on, and those that stood too long get off the road. They run after the Units have moved,
/// for all Sides at once, as they share the roads. Who pulls them is in Match.CartPullers.cs, the Orders about them in Match.CartOrders.cs.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often a Cart that waits for something looks again, a Side hands out Carts and Workers, and a Cart Yard looks for its Goods.</summary>
    private const int CartLookTicks = 15;

    /// <summary>How many ways are looked for in one tick at most: the others wait for the next.</summary>
    private const int WaysPerTick = 3;

    /// <summary>How far beside its file a Cart stands that pulled over, and how much further each next one there.</summary>
    private const float VergeDistance = 0.55f;
    private const float VergeStep = 0.55f;

    /// <summary>How many Carts stand beside each other there, how long each row is, and for how many it looks for a free place at all.</summary>
    private const int VergeRow = 3;
    private const float VergeLength = 1.3f;
    private readonly CartFleet? _fleet;
    private readonly List<CartState> _displaced = [];
    private readonly List<int> _way = [];

    /// <summary>The ways from building to building over the roads as they are; null when there is none. Worked out from the roads, so not walked.</summary>
    private readonly Dictionary<(EntityId From, EntityId To, ushort Closed), int[]?> _cartWays = [];
    private int _cartWaysVersion;
    private int _waysLeft;

    /// <summary>The Carts of the match with their lines; null in a mode without any.</summary>
    internal CartFleet? Fleet => _fleet;

    private CartFleet? CreateFleet() => Mode.Carts is CartsRecord rules && _roads is RoadNetwork roads && _stores is LocalStores stores ? new CartFleet(roads, stores, rules) : null;

    /// <summary>Adds a Cart of <paramref name="side"/> that stands in the yard of <paramref name="building"/>: a new one, or how a test or a screenshot stages it.</summary>
    public EntityId AddCart(SideId side, EntityId building)
    {
        CartFleet fleet = _fleet ?? throw new InvalidOperationException("No Carts in this Match mode.");
        (Vector3 spot, float yaw) = YardSpotOf(fleet, StopAt(building, side), doorCell: -1);
        CartState cart = new(AllocateId(), side, fleet.Rules.MaxHp, building, spot, yaw, NextBreak(fleet.Rules));
        fleet.Add(cart);
        return cart.Id;
    }

    internal SideId OwnerOfBuilding(EntityId building) => _buildingsById[building].Side;

    private void SpawnStartingCarts()
    {
        if (_fleet is not CartFleet fleet)
        {
            return;
        }

        foreach (SideId side in _sides)
        {
            for (int i = 0; i < fleet.Rules.StartingCarts && _buildingsById.ContainsKey(StartingHqOf(side)); i++)
            {
                AddCart(side, StartingHqOf(side));
            }
        }
    }

    private void TickCarts()
    {
        if (_fleet is not CartFleet fleet || _outcome.IsOver)
        {
            return;
        }

        ISimulationProfiler? profiler = _profiler;
        profiler?.BeginSection(SimulationProfileSection.Carts);
        TickCarts(fleet);
        profiler?.EndSection(SimulationProfileSection.Carts);
    }

    private void TickCarts(CartFleet fleet)
    {
        _waysLeft = WaysPerTick;
        if (fleet.Traffic.IsOutOfDate)
        {
            LookAtNewRoads(fleet);
        }

        fleet.Traffic.Mud = MudNow;
        fleet.Traffic.StaysDry = _ruins.Count > 0 ? IsStormTurned : null;
        fleet.Traffic.Gates = GateSpeeds();
        TickConvoys(fleet);
        TickTakenCarts(fleet);
        HoldUpCarts(fleet);
        TickDealCarts(fleet);
        TickLines(fleet);
        TickYards(fleet);
        foreach (CartState cart in fleet.Carts)
        {
            TickCart(fleet, cart);
        }

        LookForFlatUnits(fleet);
        fleet.Traffic.Tick(fleet.Carts, fleet.Signs.Count > 0, (cart, crossing) => fleet.NotePassed(crossing, cart.Side, cart.Stood * TickRate.TickSeconds, _tick),
            IsStormOn || MudNow != null || _closedGround != 0 || GroundBurn != null ? StandsStill : null, CartLimits());
        PushFlatUnits(fleet);
        foreach (CartState cart in fleet.Carts)
        {
            cart.IsHelped = false;
        }

        foreach (CartState cart in fleet.Carts)
        {
            if (!cart.Behind.IsNone && fleet.Find(cart.Behind) is { IsStuck: true } stuck)
            {
                stuck.IsHelped = true;
            }
        }

        foreach (CartState cart in fleet.Carts)
        {
            AfterTraffic(fleet, cart);
            Settle(fleet, cart);
        }
    }

    /// <summary>The roads changed: whoever lost its place gets off the road, and signs without a crossing come down.</summary>
    private void LookAtNewRoads(CartFleet fleet)
    {
        _displaced.Clear();
        fleet.Traffic.Rebuild(fleet.Carts, _displaced);
        foreach (CartState cart in _displaced)
        {
            PullOver(fleet, cart);
        }

        fleet.DropLooseSigns();
    }

    /// <summary>What the traffic did to a Cart: it arrived, broke, was pushed aside, or has stood still for too long.</summary>
    private void AfterTraffic(CartFleet fleet, CartState cart)
    {
        if (!cart.IsOnRoad)
        {
            return;
        }

        if (cart.IsStuck)
        {
            // Whoever pulls it, or the Cart behind it, pushes it off the road.
            cart.Pushed += cart.IsHarnessed || cart.IsHelped ? TickRate.TickSeconds : 0f;
            if (cart.Pushed >= fleet.Rules.PushSeconds)
            {
                cart.Pushed = 0f;
                PullOver(fleet, cart);
            }

            return;
        }

        cart.Pushed = 0f;
        if (cart.BreakIn <= 0f)
        {
            cart.IsBroken = true;
            fleet.Stores.Cancel(cart.Id);
        }
        else if (cart.Front == cart.LastStep && !cart.NeedsRoute)
        {
            Arrive(fleet, cart);
        }
        else if (cart.Waited >= fleet.Traffic.PatienceTicks)
        {
            LosePatience(fleet, cart);
        }
    }

    /// <summary>
    /// A Cart that stood still for too long takes another way when there is one, and turns round for it if it must, but only once until it
    /// arrives. Else the first one before a crossing pulls over and lets the others by; it goes on from there as soon as there is room.
    /// </summary>
    private void LosePatience(CartFleet fleet, CartState cart)
    {
        if (!cart.HasTurned)
        {
            if (_waysLeft <= 0)
            {
                return;
            }

            _waysLeft--;
            cart.HasTurned = true;
            if (TryFindWayOnRoad(fleet, cart, avoid: fleet.Traffic.BlockedCell(cart)))
            {
                TakeWay(fleet, cart);
                return;
            }
        }

        // Whoever only stands behind others gives them time to go first. But a road that is full all round has no first one.
        int next = cart.WaitsAt >= 0 ? fleet.Traffic.CrossingAhead(cart)
            : cart.Waited >= 2 * fleet.Traffic.PatienceTicks ? (cart.Reserved + 1) / 2
            : -1;
        if (next >= 0)
        {
            _way.Clear();
            _way.AddRange(cart.Route.GetRange(next, cart.Route.Count - next));
            PullOver(fleet, cart, _way);
        }
    }

    /// <summary>Looks for the way from the last cell a Cart on the road holds to its goal, into <see cref="_way"/>.</summary>
    private bool TryFindWayOnRoad(CartFleet fleet, CartState cart, int avoid = -1) =>
        IsStop(cart.Goal)
        && fleet.Roads.TryFindRoute(StartOf(fleet, cart), fleet.Roads.DoorsOf(StopAt(cart.Goal, cart.Side).Ground), _way, avoid, ShutCellsFor(ClosedTo(cart)));

    /// <summary>A Cart on the road goes on along <see cref="_way"/>, which begins at the last cell it holds. One that has to turn round for it pulls over first, once it stands still; false until then.</summary>
    private bool TakeWay(CartFleet fleet, CartState cart)
    {
        int last = cart.Reserved / 2;
        int before = last > 0 ? cart.Route[last - 1] : -1;
        if (_way.Count == 1 || fleet.Traffic.CanGoOn(before, cart.Route[last], _way[1]))
        {
            cart.Route.RemoveRange(last, cart.Route.Count - last);
            cart.Route.AddRange(_way);
            cart.NeedsRoute = false;
            cart.Waited = 0;
            return true;
        }

        if (cart.Front < cart.Reserved)
        {
            return false;
        }

        PullOver(fleet, cart, _way);
        return true;
    }

    /// <summary>
    /// Takes <paramref name="cart"/> off the road onto the verge, where it is in nobody's way. It goes on from there along
    /// <paramref name="route"/>, or has to look for one.
    /// </summary>
    private void PullOver(CartFleet fleet, CartState cart, List<int>? route = null)
    {
        // One that has only just set off is still half in the yard.
        Vector3 from = cart.IsOnRoad && cart.Front < CartState.Length ? fleet.Roads.CenterOf(cart.Route[0]) : cart.Position;
        fleet.Traffic.Leave(cart);
        cart.Place = CartPlace.Verge;
        cart.At = EntityId.None;
        cart.NeedsRoute = route == null;
        cart.Route.AddRange(route ?? []);
        Vector3 right = new((float)SimMath.Cos(cart.Yaw), 0f, -(float)SimMath.Sin(cart.Yaw));
        Vector3 back = new(-(float)SimMath.Sin(cart.Yaw), 0f, -(float)SimMath.Cos(cart.Yaw));
        Vector3 spot = from;
        for (int i = 0; i < fleet.Rules.MostOnVerge; i++)
        {
            // Rows beside the road, each behind the one before.
            Vector3 place = from - (right * (VergeDistance + (i % VergeRow * VergeStep))) + (back * (i / VergeRow * VergeLength));
            if (TrySampleNavMesh(place, 0.4f, out Vector3 free) && !HasCartAt(fleet, free, except: cart))
            {
                spot = free;
                break;
            }
        }

        cart.Spot = spot with { Y = GroundHeightAt(spot) };
        cart.SpotYaw = cart.Yaw;
    }

    private void Arrive(CartFleet fleet, CartState cart)
    {
        int door = cart.Route[^1];
        fleet.Traffic.Leave(cart);
        cart.At = cart.Goal;
        cart.Goal = EntityId.None;
        cart.Place = CartPlace.Yard;
        cart.HasTurned = false;
        cart.Waited = cart.Stood = 0;
        cart.Filling = 0f;
        cart.LookAgainAt = _tick;
        (cart.Spot, cart.SpotYaw) = YardSpotOf(fleet, StopAt(cart.At, cart.Side), door, except: cart);
    }

    /// <summary>Where a Cart stands at <paramref name="stop"/>: at its wall, as near to the road it came by as there is room, facing out. When it is full they stand in each other.</summary>
    private (Vector3 Spot, float Yaw) YardSpotOf(CartFleet fleet, CartStop stop, int doorCell, CartState? except = null)
    {
        const float width = 0.7f;
        if (doorCell < 0)
        {
            List<int> doors = fleet.Roads.DoorsOf(stop.Ground);
            doorCell = doors.Count > 0 ? doors[0] : -1;
        }

        Vector2 half = stop.Footprint * 0.5f;
        Vector3 door = doorCell >= 0 ? fleet.Roads.CenterOf(doorCell) : stop.Position + new Vector3(0f, 0f, half.Y);
        (Vector3 Spot, float Yaw) nearest = default;
        float closest = float.PositiveInfinity;
        foreach (bool evenIfTaken in new[] { false, true })
        {
            for (int side = 0; side < 4 && (!evenIfTaken || float.IsPositiveInfinity(closest)); side++)
            {
                bool isAlongX = side < 2;
                float away = side % 2 == 0 ? 1f : -1f;
                float reach = (isAlongX ? half.X : half.Y) - (width * 0.5f);
                for (float along = -reach; along <= reach; along += width)
                {
                    Vector3 offset = isAlongX ? new Vector3(along, 0f, half.Y * away) : new Vector3(half.X * away, 0f, along);
                    Vector3 spot = stop.Position + offset;
                    float distance = Movement.UnitMover.FlatDistance(spot, door);
                    if (distance < closest && (evenIfTaken || !HasCartAt(fleet, spot, except)))
                    {
                        float yaw = (float)(isAlongX ? SimMath.Atan2(0f, away) : SimMath.Atan2(away, 0f));
                        (nearest, closest) = ((spot, yaw), distance);
                    }
                }
            }
        }

        return (nearest.Spot with { Y = GroundHeightAt(nearest.Spot) }, nearest.Yaw);
    }

    private bool HasCartAt(CartFleet fleet, Vector3 spot, CartState? except)
    {
        foreach (CartState cart in fleet.Carts)
        {
            if (cart != except && !cart.IsOnRoad && Movement.UnitMover.FlatDistance(cart.Spot, spot) < 0.5f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Puts a Cart where its place on the road is, or lets it roll to its spot beside it, with its puller in front.</summary>
    private void Settle(CartFleet fleet, CartState cart)
    {
        Vector3 puller;
        float pullerYaw;
        if (cart.IsOnRoad)
        {
            (Vector3 bed, cart.Yaw, puller, pullerYaw) = CartPath.Place(fleet.Roads, cart);
            cart.Position = bed with { Y = GroundHeightAt(bed) };
        }
        else
        {
            if (cart.Position != cart.Spot)
            {
                Vector3 way = cart.Spot - cart.Position;
                float step = fleet.Rules.VergeSpeed * TickRate.TickSeconds;
                bool isThere = SimMath.LengthSquared(way) <= step * step;
                cart.Position = isThere ? cart.Spot : cart.Position + (SimMath.Normalize(way) * step);
                cart.Yaw = isThere ? cart.SpotYaw : cart.Yaw;
            }

            (puller, pullerYaw) = (CartPath.PullerBeside(cart.Position, cart.Yaw), cart.Yaw);
        }

        if (cart.IsHarnessed && !cart.Puller.IsNone)
        {
            Units.UnitState unit = _unitsById[cart.Puller];
            unit.Position = puller with { Y = GroundHeightAt(puller) };
            unit.Yaw = pullerYaw;
        }
    }

    /// <summary>The way for a Cart from one building to another over the roads, past no gate of <paramref name="closed"/>; null when there is none.</summary>
    private int[]? CartWay(CartFleet fleet, ushort closed, EntityId from, EntityId to)
    {
        if (_cartWaysVersion != fleet.Roads.Version)
        {
            _cartWaysVersion = fleet.Roads.Version;
            _cartWays.Clear();
        }

        if (!_cartWays.TryGetValue((from, to, closed), out int[]? way))
        {
            List<int> found = [];
            way = _buildingsById.TryGetValue(from, out BuildingState? start) && _buildingsById.TryGetValue(to, out BuildingState? end)
                && fleet.Roads.TryFindRoute(fleet.Roads.DoorsOf(start.NavFootprint), fleet.Roads.DoorsOf(end.NavFootprint), found, shut: ShutCellsFor(closed)) ? [.. found] : null;
            _cartWays.Add((from, to, closed), way);
        }

        return way;
    }

    /// <summary>Deals <paramref name="amount"/> damage to a Cart; true when there is such a Cart. Nobody mends its HP.</summary>
    private bool DamageCart(EntityId id, int amount, EntityId source)
    {
        if (_fleet is not CartFleet fleet || fleet.Find(id) is not CartState cart)
        {
            return false;
        }

        cart.Hp = SimMath.Max(0, cart.Hp - amount);
        ForfeitPassage(source, cart.Side);
        NoteHarmOnRoad(SideOf(source), cart.Side);
        _tickEvents.Add(new EntityDamaged(_tick, cart.Side, cart.Position, id, source, amount, cart.Hp));
        if (!cart.IsAlive)
        {
            LoseCart(fleet, cart, SideOf(source));
        }

        return true;
    }

    /// <summary>A Cart is destroyed, and a part of what is on it falls to the ground. Its puller stands there with empty hands.</summary>
    private void LoseCart(CartFleet fleet, CartState cart, SideId? by = null)
    {
        NoteLostOnTheWay(cart, cart.Amount, by);
        NoteCartLost(cart, by);
        fleet.Stores.Cancel(cart.Id);
        if (cart.Load is GoodAmount load)
        {
            bool isBesideRoad = TrySampleNavMesh(cart.Position, CartRobReach - 0.3f, out Vector3 ground);
            Spill([load], isBesideRoad ? ground : cart.Position, fleet.Stores.Rules.CrateShare, GoodsFlow.LostWithCart);
        }

        fleet.Remove(cart);
        _cartBeasts.RemoveAll(beast => beast.Cart == cart.Id);
        _tickEvents.Add(new EntityDestroyed(_tick, cart.Side, cart.Position, cart.Id));
    }

    private void LoseCartsOf(SideId side)
    {
        if (_fleet is not CartFleet fleet)
        {
            return;
        }

        foreach (CartState cart in new List<CartState>(fleet.Carts))
        {
            if (cart.Side == side)
            {
                LoseCart(fleet, cart);
            }
        }
    }

    /// <summary><paramref name="building"/> leaves the match: its lines end, and the Carts in its yard stand in the open with what they hold.</summary>
    private void TakeCartsFrom(EntityId building)
    {
        _fleet?.Forget(building);
        EndDealsAt(building);
        SendCartsOff(building);
    }

    /// <summary><paramref name="building"/> isn't where Carts know it: those in its yard stand in the open, and those on their way to it look again where to go.</summary>
    private void SendCartsOff(EntityId building)
    {
        if (_fleet is not CartFleet fleet)
        {
            return;
        }

        _cartWays.Clear();
        foreach (CartState cart in fleet.Carts)
        {
            bool stoodThere = cart.At == building;
            if (stoodThere)
            {
                PullOver(fleet, cart);
                cart.Handling = 0f;
            }

            if (stoodThere || cart.Goal == building)
            {
                cart.Goal = EntityId.None;
                cart.NeedsRoute = true;
            }
        }
    }

    /// <summary>How far it will drive until something breaks: the mean, give or take its spread.</summary>
    private float NextBreak(CartsRecord rules) => rules.BreakMetres * (1f - rules.BreakSpread + (2f * rules.BreakSpread * (float)Random.NextDouble()));

    private void WalkCarts(IStateWalker walker)
    {
        _fleet?.Walk(walker);
        if (walker.IsReading)
        {
            _fleet?.Traffic.Forget();
            _cartWays.Clear();
        }
    }
}
