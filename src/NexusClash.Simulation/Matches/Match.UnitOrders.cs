using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Unit Orders: moves (one Unit straight to the point, a group spread over distinct reachable
/// slots), Stop, and the Order queue a Unit works through once its current Order is done.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// Where each of <paramref name="units"/> would go for a move to <paramref name="point"/>: one
    /// Unit straight there, a group spread over distinct reachable slots with each Unit on its own
    /// side, so their paths don't cross; null for a Unit that can't get there. Changes nothing.
    /// </summary>
    private IReadOnlyList<MoveSlot?> PlanMove(IReadOnlyList<EntityId> units, Vector3 point, float spacing = -1f)
    {
        var slots = new MoveSlot?[units.Count];
        if (units.Count == 0)
        {
            return slots;
        }

        if (units.Count == 1)
        {
            if (TryValidateDestination(units[0], point, out Vector3 sampled, out Vector3[]? path, waitsAtGates: true))
            {
                slots[0] = new MoveSlot(sampled, path!);
            }

            return slots;
        }

        if (!_unitsById.TryGetValue(units[0], out UnitState? first)
            || !TrySampleNavMesh(point, first.Mover.SampleRadius, out Vector3 anchor))
        {
            return slots;
        }

        List<Vector3> starts = new(units.Count);
        foreach (EntityId unit in units)
        {
            starts.Add(_unitsById.TryGetValue(unit, out UnitState? state) ? state.Position : anchor);
        }

        GroupWalk walk = new(this);
        Vector3?[] places = SpreadOverSlots(walk, units, starts, anchor, spacing);
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = places[i] is Vector3 place ? new MoveSlot(place, walk.PathTo(_unitsById[units[i]], place)) : null;
        }

        return slots;
    }

    /// <summary>The same place for all of <paramref name="units"/>: a portal's mouth, which takes each one as it comes; null for a Unit that can't get there.</summary>
    private MoveSlot?[] PlanMoveInto(IReadOnlyList<EntityId> units, Vector3 mouth)
    {
        var slots = new MoveSlot?[units.Count];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = TryValidateDestination(units[i], mouth, out Vector3 sampled, out Vector3[]? path) && path != null ? new MoveSlot(sampled, path) : null;
        }

        return slots;
    }

    /// <summary>
    /// The spot each of <paramref name="units"/> takes for a queued move to <paramref name="point"/>,
    /// as a group move would spread them; the navmesh point (or <paramref name="point"/>) for a Unit with no slot.
    /// </summary>
    private Vector3[] QueuedMoveSlots(IReadOnlyList<EntityId> units, Vector3 point, float spacing = -1f)
    {
        var slots = new Vector3[units.Count];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = point;
        }

        if (units.Count <= 1 || !_unitsById.TryGetValue(units[0], out UnitState? first)
            || !TrySampleNavMesh(point, first.Mover.SampleRadius, out Vector3 anchor))
        {
            return slots;
        }

        List<Vector3> starts = new(units.Count);
        foreach (EntityId unit in units)
        {
            starts.Add(_unitsById.TryGetValue(unit, out UnitState? state) ? QueuedLegStart(state) : anchor);
        }

        Vector3?[] spread = SpreadOverSlots(new GroupWalk(this), units, starts, anchor, spacing);
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = spread[i] ?? anchor;
        }

        return slots;
    }

    /// <summary>Where a move queued now would start Unit <paramref name="unit"/> from: where its queued moves, or else its current one, end.</summary>
    private static Vector3 QueuedLegStart(UnitState unit)
    {
        Vector3 start = unit.Mover.IsMoving ? unit.Mover.Destination : unit.Position;
        foreach (QueuedOrder order in unit.Queue.Entries)
        {
            if (order.Kind is UnitOrderKind.Move or UnitOrderKind.AttackMove)
            {
                start = order.Point;
            }
        }

        return start;
    }

    /// <summary>
    /// Spreads <paramref name="units"/> over distinct reachable slots around <paramref name="anchor"/>,
    /// then gives each Unit the slot on its own side of the group: starting from
    /// <paramref name="starts"/>, two Units swap slots while that shortens their combined straight-line
    /// walk, so no two Units' walks cross. Null for a Unit with no reachable slot.
    /// </summary>
    private Vector3?[] SpreadOverSlots(GroupWalk walk, IReadOnlyList<EntityId> units, IReadOnlyList<Vector3> starts, Vector3 anchor, float spacing)
    {
        var slots = new Vector3?[units.Count];
        List<Vector3> offsets = GroupCandidateOffsets(units.Count, ResolveGroupSpacing(spacing));
        List<Vector3> claimed = new(units.Count);
        for (int i = 0; i < units.Count; i++)
        {
            if (_unitsById.TryGetValue(units[i], out UnitState? unit)
                && TryFindDistinctReachableSlot(walk, unit, anchor, offsets, claimed, out Vector3 destination))
            {
                slots[i] = destination;
                claimed.Add(destination);
            }
        }

        PairSlotsWithUnits(walk, units, starts, slots);
        return slots;
    }

    /// <summary>
    /// Swaps slots between pairs of Units while a swap shortens the two straight-line walks together
    /// and each Unit can reach the other's slot. Two crossing walks are always longer than the
    /// swapped pair, so none are left crossing. Pairs are tried in index order, and each swap makes
    /// the total strictly shorter, so the result is the same on every run and the loop ends.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)] // Else the runtime compiles it again in the middle of the first large army's Order, which takes 10 ms or more.
    private void PairSlotsWithUnits(GroupWalk walk, IReadOnlyList<EntityId> units, IReadOnlyList<Vector3> starts, Vector3?[] slots)
    {
        const float minimumGain = 1e-3f;
        bool swapped = true;
        for (int pass = 0; swapped && pass < units.Count * units.Count; pass++)
        {
            swapped = false;
            for (int a = 0; a < slots.Length; a++)
            {
                for (int b = a + 1; b < slots.Length; b++)
                {
                    if (slots[a] is not Vector3 slotA || slots[b] is not Vector3 slotB)
                    {
                        continue;
                    }

                    float now = UnitMover.FlatDistance(starts[a], slotA) + UnitMover.FlatDistance(starts[b], slotB);
                    float crossed = UnitMover.FlatDistance(starts[a], slotB) + UnitMover.FlatDistance(starts[b], slotA);
                    if (crossed < now - minimumGain
                        && walk.CanReach(_unitsById[units[a]], slotB, out Vector3 toA)
                        && walk.CanReach(_unitsById[units[b]], slotA, out Vector3 toB))
                    {
                        slots[a] = toA;
                        slots[b] = toB;
                        swapped = true;
                    }
                }
            }
        }
    }

    /// <summary>Sends Unit <paramref name="unit"/> along a validated path, replacing its Order and queue (a Move).</summary>
    private void StartMove(EntityId unit, Vector3 destination, Vector3[]? path, float stoppingDistance)
    {
        if (!_unitsById.TryGetValue(unit, out UnitState? state))
        {
            return;
        }

        state.Queue.Clear();
        ClearWork(state);
        if (state.Weapon != null)
        {
            HoldFireForMove(state.Weapon);
        }

        state.Mover.TryMoveToValidated(this, destination, path, stoppingDistance);
    }

    /// <summary>True when the last Order Unit <paramref name="unit"/> will carry out never ends by itself (Assign to Station, Crew, and Steal for one that goes back for more).</summary>
    internal bool EndsWithLoopingOrder(EntityId unit)
    {
        if (!_unitsById.TryGetValue(unit, out UnitState? state))
        {
            return false;
        }

        QueuedOrder? last = state.Queue.Last;
        bool goesBack = Definitions.GetUnit(DefinitionAfterQueue(state)).Stealing is { GoesBack: true };
        return last != null ? last.Value.IsLooping && (goesBack || last.Value.Kind != UnitOrderKind.Steal)
            : !state.Crewing.IsNone || state.Gathering is { IsOnLoopingOrder: true } || (goesBack && state.Stealing is { Building.IsNone: false });
    }

    /// <summary>Whether Unit <paramref name="unit"/> can queue <paramref name="order"/> with the job it has by then, and why not.</summary>
    private QueueRejection CanQueue(EntityId unit, QueuedOrder order)
    {
        if (!_unitsById.TryGetValue(unit, out UnitState? state))
        {
            return QueueRejection.NotQueueable;
        }

        UnitRecord job = Definitions.GetUnit(DefinitionAfterQueue(state));
        return order.Kind switch
        {
            UnitOrderKind.Move or UnitOrderKind.AttackMove => QueueRejection.None,
            UnitOrderKind.Attack when state.Hero is { IsDrumming: true } => QueueRejection.Drumming,
            UnitOrderKind.Attack => job.Weapon != null ? QueueRejection.None : QueueRejection.CannotAttack,
            UnitOrderKind.Steal => job.Stealing != null ? QueueRejection.None : QueueRejection.CannotSteal,
            UnitOrderKind.DeliverCargo when job.Stealing != null => (_stores == null ? TakesStolenGoods(order.Target) : _stores.At(order.Target) != null) ? QueueRejection.None : QueueRejection.NotAStation,
            UnitOrderKind.Carry => job.Gathering != null && _stores != null ? QueueRejection.None : QueueRejection.CannotCarry,
            UnitOrderKind.AssignWorker or UnitOrderKind.DeliverCargo when job.Gathering == null => QueueRejection.CannotGather,
            UnitOrderKind.GatherPile when _stores != null && job.Stealing != null => QueueRejection.None,
            UnitOrderKind.GatherPile when job.Gathering == null => QueueRejection.CannotGather,
            UnitOrderKind.GatherPile when job.Gathering is GatheringRecord gathering && TryGetPile(order.Target, out GroundPile? pile) && !CanTakePile(gathering, pile.Good) => QueueRejection.CannotGatherGood,
            UnitOrderKind.GatherPile => QueueRejection.None,
            UnitOrderKind.DeliverCargo when _stores?.At(order.Target) != null => QueueRejection.None,
            UnitOrderKind.DeliverCargo when TakesPiles(order.Target) => QueueRejection.None,
            UnitOrderKind.AssignWorker or UnitOrderKind.DeliverCargo when !TryGetStationGood(order.Target, out _) => QueueRejection.NotAStation,
            UnitOrderKind.AssignWorker when job.Gathering != null && TryGetStationGood(order.Target, out DefinitionId good)
                && !job.Gathering.Gathers(good) => QueueRejection.CannotGatherGood,
            UnitOrderKind.AssignWorker or UnitOrderKind.DeliverCargo => QueueRejection.None,
            UnitOrderKind.Clear or UnitOrderKind.TakeApart => job.CanBuild || job.Gathering != null ? QueueRejection.None : QueueRejection.CannotBuild,
            UnitOrderKind.Build => job.CanBuild ? QueueRejection.None : QueueRejection.CannotBuild,
            UnitOrderKind.Rearm when job.Weapon != null && (job.Weapon.Magazine != null || job.Pack != null) && _buildingsById.TryGetValue(order.Target, out BuildingState? station)
                && !CanRearmAt(job, state.Side, station) => QueueRejection.NotAMunitionsFactory,
            UnitOrderKind.Rearm => job.Weapon != null && (job.Weapon.Magazine != null || (job.Pack != null && FactionOf(state.Side).Food != null)) ? QueueRejection.None : QueueRejection.CannotRearm,
            UnitOrderKind.Crew => _buildingsById.TryGetValue(order.Target, out BuildingState? crewed) && CanCrew(job.Id, crewed) == OrderRejection.None
                ? QueueRejection.None : QueueRejection.CannotCrew,
            UnitOrderKind.Retrain => CanQueueRetrain(state, order) ? QueueRejection.None : QueueRejection.CannotRetrain,
            _ => QueueRejection.NotQueueable,
        };
    }

    /// <summary>
    /// Appends <paramref name="order"/> to Unit <paramref name="unit"/>'s queue. The caller starts
    /// it at once instead when the Unit has no current Order and an empty queue (<see cref="StartQueuedOrder"/>).
    /// </summary>
    private QueueRejection Enqueue(EntityId unit, QueuedOrder order)
    {
        if (!_unitsById.TryGetValue(unit, out UnitState? state) || !state.IsAlive)
        {
            return QueueRejection.NotQueueable;
        }

        if (EndsWithLoopingOrder(unit))
        {
            return QueueRejection.AfterLoopingOrder;
        }

        QueueRejection rejection = CanQueue(unit, order);
        if (rejection == QueueRejection.None)
        {
            state.Queue.Append(order);
        }

        return rejection;
    }

    /// <summary>
    /// Starts <paramref name="order"/> for Unit <paramref name="unit"/> as its current Order, keeping
    /// its queue; false when the Order no longer applies (its target is gone or out of reach).
    /// </summary>
    private bool StartQueuedOrder(EntityId unit, QueuedOrder order)
    {
        if (!_unitsById.TryGetValue(unit, out UnitState? state) || !state.IsAlive)
        {
            return false;
        }

        QueuedOrder[] rest = state.Queue.TakeAll();
        bool started = RunQueuedOrder(state, order);
        state.Queue.Restore(rest);
        return started;
    }

    /// <summary>Takes queued Orders off the queue and starts them until one is under way or the queue is empty.</summary>
    private void TickOrderQueue(UnitState unit)
    {
        while (unit.IsAlive && !HasCurrentOrder(unit) && unit.Queue.TryTakeNext(out QueuedOrder next))
        {
            // The Order paths clear a Unit's queue when they take a new Order; keep the rest of it.
            QueuedOrder[] rest = unit.Queue.TakeAll();
            RunQueuedOrder(unit, next);
            unit.Queue.Restore(rest);
        }
    }

    private bool RunQueuedOrder(UnitState unit, QueuedOrder order)
    {
        EntityId id = unit.Id;
        switch (order.Kind)
        {
            case UnitOrderKind.Move:
                if (TryValidateDestination(id, order.Point, out Vector3 sampled, out Vector3[]? path, waitsAtGates: true))
                {
                    StartMove(id, sampled, path, order.StoppingDistance);
                    return true;
                }

                return false;
            case UnitOrderKind.AssignWorker:
                return AssignWorker(id, order.Target) == WorkerOrderRejection.None;
            case UnitOrderKind.Build:
                return Build(id, order.Target) == WorkerOrderRejection.None;
            case UnitOrderKind.DeliverCargo:
                return DeliverCargo(id, order.Target) == WorkerOrderRejection.None;
            case UnitOrderKind.GatherPile:
                return GatherPile(id, order.Target) == WorkerOrderRejection.None;
            case UnitOrderKind.Steal:
                return StartStealing(unit, order.Target) == OrderRejection.None;
            case UnitOrderKind.Attack:
                return Attack(id, order.Target) == CombatOrderRejection.None;
            case UnitOrderKind.Rearm:
                return Rearm(id, order.Target) == CombatOrderRejection.None;
            case UnitOrderKind.Retrain:
                return order.Definition is DefinitionId to && StartRetrain(unit, order.Target, to) == OrderRejection.None;
            case UnitOrderKind.Carry:
                return StartCarrying(unit, new CarryAsk(order.From, order.Target, order.Definition)) == OrderRejection.None;
            case UnitOrderKind.Crew:
                return StartCrew(unit, order.Target) == OrderRejection.None;
            case UnitOrderKind.WorkOnRoads:
                return _roads is Roads.RoadNetwork roads && BuildGrid.TryCellAt(order.Point, out int x, out int z) && SendToRoads(roads, unit.Side, [unit], roads.IndexOf(x, z));
            case UnitOrderKind.Clear or UnitOrderKind.TakeApart:
                ClearErrand clear = new(order.Target, order.Area, LooksAgain: false, WithCare: order.Kind == UnitOrderKind.TakeApart);
                return ValidateClear(unit.Side, clear) == OrderRejection.None && StartClearing(unit, clear, []) == OrderRejection.None;
            case UnitOrderKind.DeliverToEvent:
                return TakerOf(order.Target) is { } taker && order.Definition is DefinitionId brought && SendWithGoods(unit, taker, brought) == OrderRejection.None;
            case UnitOrderKind.SendEnvoy:
                return PeopleOf(order.Target) is { } hosts && order.Definition is DefinitionId gift && MaySendEnvoy(unit.Side, hosts, new GoodAmount(gift, order.Spot)) == OrderRejection.None
                    && SendEnvoy(unit, hosts, new GoodAmount(gift, order.Spot)) == OrderRejection.None;
            case UnitOrderKind.AttendEvent:
                return SpotsOf(order.Target) is { Contest: IHasSpots spots } attended && Hosted(attended, () => spots.MayGoTo(this, unit.Side, order.Spot)) == OrderRejection.None && SendToSpot(unit, attended, order.Spot) == OrderRejection.None;
            case UnitOrderKind.FetchFromEvent:
                return _event?.Id == order.Target && _event.Contest is IHandsOut hands && hands.MayFetch(this, unit.Side, order.Spot) == OrderRejection.None && SendToFetch(unit, order.Spot) == OrderRejection.None;
            case UnitOrderKind.CarryBurden:
                return _burdens.Find(burden => burden.Id == order.Target) is { Id.IsNone: false, Carrier.IsNone: true, IsThere: false } left && _buildingsById.TryGetValue(order.From, out BuildingState? goal)
                    && TakeBurden(unit, left, goal) == OrderRejection.None;
            case UnitOrderKind.OpenGlade or UnitOrderKind.ListenAtGlade or UnitOrderKind.ForceGlade or UnitOrderKind.ShutGladeGate:
                return GoOnAtGlade(unit, order);
            case UnitOrderKind.AttackMove:
                if (TryValidateDestination(id, order.Point, out Vector3 attackPoint, out Vector3[]? attackPath, waitsAtGates: true))
                {
                    StartAttackMove(id, attackPoint, attackPath, order.StoppingDistance);
                    return true;
                }

                return false;
            default:
                return false;
        }
    }
}

/// <summary>Where a move sends one Unit: the navmesh point and the path to it.</summary>
public readonly record struct MoveSlot(Vector3 Destination, Vector3[] Path);

/// <summary>Why a Unit refused to queue an Order.</summary>
public enum QueueRejection
{
    None = 0,
    NotQueueable,

    /// <summary>Its last Order (Assign to Station, Crew, Steal) never ends, so nothing can follow it.</summary>
    AfterLoopingOrder,

    // The ability the Order needs and the Unit lacks.
    CannotGather,
    CannotBuild,
    CannotAttack,
    CannotRearm,
    CannotSteal,

    /// <summary>The target of an Assign to Station or Deliver Cargo is no Resource Station.</summary>
    NotAStation,

    // The target deals in another Good than the Unit's.
    CannotGatherGood,
    NotAMunitionsFactory,

    /// <summary>The building doesn't offer the change from the job the Unit will have by then.</summary>
    CannotRetrain,

    /// <summary>The Unit, with the job it will have by then, can't join the building's crew.</summary>
    CannotCrew,

    /// <summary>The Hero drums, and can't attack until it stops.</summary>
    Drumming,

    /// <summary>The Unit is no Worker, or nothing is carried in this Match mode.</summary>
    CannotCarry,
}
