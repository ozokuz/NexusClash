using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Road Gates (<see cref="GateRecord"/>). A shut one closes the way through its middle to the enemies of its Team alone, on the navmesh and on the
/// road. So it never cuts off its own Side, an ally or what is neutral. It shuts and opens at the end of a tick, before that changes the navmesh.
/// </summary>
public sealed partial class Match
{
    private readonly record struct ShutGate(EntityId Building, int Keeper, int Cell);

    /// <summary>The gates that are shut, in entity-id order. Worked out from the buildings, so not walked.</summary>
    private readonly List<ShutGate> _shutGates = [];
    private readonly List<ShutGate> _shutGatesNow = [];

    /// <summary>The cells that are shut for who can't pass the ways of the Teams in the key (<see cref="ClosedTo(SideId)"/>); made when first asked for.</summary>
    private readonly Dictionary<int, HashSet<int>> _shutCells = [];

    /// <summary>Where the beam of a broken gate lies on the road, with whether that road goes along X. No road is there until somebody clears it away and lays it again.</summary>
    private readonly SortedDictionary<int, bool> _brokenBeams = [];

    internal IReadOnlyDictionary<int, bool> BrokenBeams => _brokenBeams;

    private bool PlaysWithGates => _roads != null;

    /// <summary>What the pathfinder has to keep <paramref name="side"/> out of: every way that another Team keeps shut.</summary>
    internal ushort ClosedTo(SideId side) =>
        _shutGates.Count == 0 || side == SideId.Neutral ? (ushort)0 : (ushort)(DotRecastPathfinder.KeeperFlags & ~(1 << KeeperOf(side)));

    /// <summary>As <see cref="ClosedTo(SideId)"/>, but the gates of a partner open for its people who are on a deal or a lodging there, and a channel that fills stays open for whoever is in it ahead of the lava.</summary>
    internal ushort ClosedTo(UnitState unit)
    {
        ushort closed = (ushort)(ClosedTo(unit.Side) | WayOutOfFlow(unit.Position));
        if (closed == 0 || !HasDealings)
        {
            return closed;
        }

        foreach (ShutGate gate in _shutGates)
        {
            if ((closed & (1 << gate.Keeper)) != 0 && _buildingsById.TryGetValue(gate.Building, out BuildingState? building) && HasSafePassage(unit, building.Side))
            {
                closed = OpenedBy(closed, building.Side);
            }
        }

        return closed;
    }

    /// <summary>As <see cref="ClosedTo(SideId)"/>, but the gates of the Team a Cart is on a deal with open for it.</summary>
    private ushort ClosedTo(CartState cart)
    {
        ushort closed = ClosedTo(cart.Side);
        return closed != 0 && SafeWith(cart) is SideId host ? OpenedBy(closed, host) : closed;
    }

    private ushort OpenedBy(ushort closed, SideId keeper) => (ushort)(closed & ~(1 << KeeperOf(keeper)));

    /// <summary>The cells of roads that are buried or that gates close to whoever is kept out of <paramref name="closed"/>; null when there are none.</summary>
    private HashSet<int>? ShutCellsFor(ushort closed)
    {
        if (closed == 0 && _buriedCells.Count == 0)
        {
            return null;
        }

        if (!_shutCells.TryGetValue(closed, out HashSet<int>? cells))
        {
            cells = [.. _buriedCells];
            foreach (ShutGate gate in _shutGates)
            {
                if ((closed & (1 << gate.Keeper)) != 0 && gate.Cell >= 0)
                {
                    cells.Add(gate.Cell);
                }
            }

            _shutCells.Add(closed, cells);
        }

        return cells.Count > 0 ? cells : null;
    }

    private int KeeperOf(SideId side) => TeamOf(side).Index + 1;

    private void TickGates()
    {
        if (!PlaysWithGates)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            if (Definitions.GetBuilding(building.Definition).Gate == null || !building.IsAlive)
            {
                continue;
            }

            int wanted = building.Side != SideId.Neutral && !building.Post.IsHeldOpen && IsManned(building) ? KeeperOf(building.Side) : 0;
            int keeper = wanted == building.Post.Keeper || wanted == 0 || !HasEnemyInWay(building) ? wanted : 0;
            if (keeper != building.Post.Keeper)
            {
                building.Post.Keeper = keeper;
                Pathfinder.SetFootprint(building.Id, building.NavFootprint);
            }
        }

        if (FindShutGates())
        {
            _cartWays.Clear();
            StopCartsAtShutCells();
        }

        ForgetClearedBeams();
    }

    /// <summary>Lists the gates that are shut; true when they aren't those that were.</summary>
    private bool FindShutGates()
    {
        _shutGatesNow.Clear();
        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && building.Post.Keeper > 0)
            {
                _shutGatesNow.Add(new ShutGate(building.Id, building.Post.Keeper, RoadCellAt(building.Position)));
            }
        }

        if (System.Linq.Enumerable.SequenceEqual(_shutGates, _shutGatesNow))
        {
            return false;
        }

        _shutGates.Clear();
        _shutGates.AddRange(_shutGatesNow);
        _shutCells.Clear();
        return true;
    }

    private int RoadCellAt(Vector3 position) => _roads!.Grid.TryCellAt(position, out int x, out int z) ? _roads.IndexOf(x, z) : -1;

    /// <summary>True while an enemy stands in the way through <paramref name="gate"/>, or a Cart of one is about to be there.</summary>
    private bool HasEnemyInWay(BuildingState gate)
    {
        NavFootprint way = gate.NavFootprint.Pass();
        float room = Definitions.GetBuilding(gate.Definition).Gate!.ClearRoom;
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && unit.Side != SideId.Neutral && !AreAllies(unit.Side, gate.Side) && Overlaps(way, unit.Position, room, room))
            {
                return true;
            }
        }

        int cell = RoadCellAt(gate.Position);
        foreach (CartState cart in _fleet?.Carts ?? [])
        {
            if (!AreAllies(cart.Side, gate.Side) && (Overlaps(way, cart.Position, room, room) || (cart.IsOnRoad && NextIndexOf(cart, cell, LastCellOf(cart)) <= cart.Reserved / 2)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Where the end of <paramref name="cart"/> is on its route. What lies before that it has passed; its route keeps those cells until it arrives.</summary>
    private static int LastCellOf(CartState cart) => SimMath.Max(0, cart.Front - CartState.Length + 1) / 2;

    /// <summary>Where <paramref name="cell"/> is on the route of <paramref name="cart"/> from <paramref name="first"/> on; <see cref="int.MaxValue"/> when it isn't.</summary>
    private static int NextIndexOf(CartState cart, int cell, int first)
    {
        int index = first < cart.Route.Count ? cart.Route.IndexOf(cell, first) : -1;
        return index < 0 ? int.MaxValue : index;
    }

    /// <summary>Carts whose way leads through a gate that is shut for them, or over a part of the road that is buried, look for another.</summary>
    private void StopCartsAtShutCells()
    {
        foreach (CartState cart in _fleet?.Carts ?? [])
        {
            if (ShutCellsFor(ClosedTo(cart)) is not { } shut || cart.Route.FindIndex(SimMath.Min(LastCellOf(cart), cart.Route.Count), shut.Contains) < 0)
            {
                continue;
            }

            cart.NeedsRoute = true;
            if (!cart.IsOnRoad)
            {
                cart.DropRoute();
            }
        }
    }

    /// <summary>How fast Carts go through each shut gate: they wait for the beam meanwhile. Null when no gate is shut.</summary>
    private Dictionary<int, float>? GateSpeeds()
    {
        if (_shutGates.Count == 0)
        {
            return null;
        }

        Dictionary<int, float> speeds = [];
        foreach (ShutGate gate in _shutGates)
        {
            if (gate.Cell >= 0 && _buildingsById.TryGetValue(gate.Building, out BuildingState? building)
                && Definitions.GetBuilding(building.Definition).Gate is { CartSeconds: > 0f and float seconds })
            {
                speeds[gate.Cell] = BuildGrid.CellSize / seconds;
            }
        }

        return speeds;
    }

    /// <summary>The beam of a gate that was broken falls on the road. Nothing drives there until its Side, or somebody else, has laid that piece again; its own Workers have it planned already.</summary>
    private void DropBeam(BuildingState gate)
    {
        if (!PlaysWithGates || gate.IsUnderConstruction || Definitions.GetBuilding(gate.Definition).Gate == null
            || RoadCellAt(gate.Position) is not (>= 0 and int cell) || _roads!.At(cell) is not { Kind: not RoadKind.None } road)
        {
            return;
        }

        _roads.Set(cell, default);
        _brokenBeams[cell] = gate.Footprint.X < gate.Footprint.Y;
        if (gate.Side != SideId.Neutral && !LaysAtOnce(gate.Side))
        {
            _roads.SetPlan(gate.Side, cell, new RoadPlan(road, _roads.NotePayment(gate.Side, road.Kind, price: 1, cells: 1, charges: []), CrossingPayment: 0, WorkDone: 0f));
        }
    }

    private void ForgetClearedBeams()
    {
        if (_brokenBeams.Count == 0)
        {
            return;
        }

        foreach (int cell in new List<int>(_brokenBeams.Keys))
        {
            if (_roads!.At(cell).Kind != RoadKind.None)
            {
                _brokenBeams.Remove(cell);
            }
        }
    }

    private OrderOutcome SubmitHoldGate(SideId side, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(side, order.Target, out BuildingState? building);
        if (rejection == OrderRejection.None && (!PlaysWithGates || Definitions.GetBuilding(building!.Definition).Gate == null))
        {
            rejection = OrderRejection.IsNoGate;
        }

        if (rejection == OrderRejection.None)
        {
            building!.Post.IsHeldOpen = order.Value != 0;
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private void WalkBrokenBeams(IStateWalker walker)
    {
        if (!PlaysWithGates)
        {
            return;
        }

        int count = _brokenBeams.Count;
        walker.Walk(ref count);
        List<KeyValuePair<int, bool>> beams = [.. _brokenBeams];
        _brokenBeams.Clear();
        for (int i = 0; i < count; i++)
        {
            (int cell, bool alongX) = i < beams.Count ? beams[i] : default;
            walker.Walk(ref cell);
            walker.Walk(ref alongX);
            _brokenBeams[cell] = alongX;
        }
    }
}
