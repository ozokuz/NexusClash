using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The breaks that Units take for what they need (<see cref="NeedTrip"/>), a meal (Match.Meals.cs) or care (Match.Care.cs): who sets off, never too many of a Side at once,
/// the way there, and back to work.
/// </summary>
public sealed partial class Match
{
    /// <summary>What a new Unit still has of a need it wants met every <paramref name="seconds"/>, in ticks: half of that at least, and no two in a row are due together.</summary>
    private static int FirstTicksOf(UnitState unit, int seconds)
    {
        int time = TicksIn(seconds);
        return (time / 2) + (int)(((ulong)unchecked((uint)unit.Id.Value * 2654435769u) * (ulong)time) >> 32);
    }

    /// <summary>
    /// Lets each Unit of <paramref name="side"/> that <paramref name="isDue"/> <paramref name="look"/> for what it needs when its turn comes, which says whether it set off for it. It is told
    /// whether it may: only a share of those that <paramref name="counts"/> says yes to are on their way at once.
    /// </summary>
    private void SendThoseDue(SideId side, Func<UnitState, bool> counts, Func<UnitState, bool> isDue, Func<UnitState, bool, bool> look)
    {
        PeopleRecord rules = Mode.People!;
        int interval = SimMath.Max(1, TicksIn(rules.LookSeconds));

        // Whoever sets off changes the lists.
        List<UnitState> due = [];
        int all = 0;
        int away = 0;
        foreach (UnitState unit in EveryUnit())
        {
            if (unit.Side != side || !unit.IsAlive || unit.IsWounded)
            {
                continue;
            }

            all += counts(unit) ? 1 : 0;
            away += unit.NeedTrip != null ? 1 : 0;
            if (unit.NeedTrip == null && (_tick + unit.Id.Value) % interval == 0 && isDue(unit))
            {
                due.Add(unit);
            }
        }

        int most = SimMath.Max(1, (int)(all * rules.AtTableShare));
        foreach (UnitState unit in due)
        {
            away += look(unit, away < most) ? 1 : 0;
        }
    }

    /// <summary><paramref name="unit"/> puts down what it does and goes the way it found to <paramref name="at"/>. One without a job comes back to where it stands now.</summary>
    private void SetOffFor(UnitState unit, NeedKind need, EntityId at, Vector3 point, Vector3[]? path)
    {
        bool hasWork = unit.IsWorking || IsHauler(unit.Id) || HasRoadJob(unit.Id) || HasClearErrand(unit.Id);
        PutWorkDown(unit);
        unit.NeedTrip = new NeedTrip(at, need) { Back = hasWork ? null : unit.Position };
        WalkPlanned(unit, point, path);
    }

    /// <summary>Somebody else pulls the Cart of <paramref name="unit"/> from now on, if it had one.</summary>
    private void LeaveCart(UnitState unit)
    {
        if (_fleet is CartFleet fleet && fleet.CartOf(unit.Id) is CartState cart)
        {
            ReleasePuller(fleet, cart);
        }
    }

    /// <summary>One of a crew that no meal is brought to, or that is due for care, goes to <paramref name="place"/> for its own, while the others work on.</summary>
    private bool LeaveCrewFor(UnitState unit, BuildingState place, NeedKind need)
    {
        BuildingState building = _buildingsById[unit.Inside];
        LeaveBuilding(unit, building);
        if (!TryPlanWalkTo(unit, place, out Vector3 point, out Vector3[]? path))
        {
            StartCrew(unit, building.Id);
            return false;
        }

        unit.NeedTrip = new NeedTrip(place.Id, need) { Crew = building.Id };
        NoteKeeperOut(building, unit);
        WalkPlanned(unit, point, path);
        return true;
    }

    private bool CanLeaveCrew(UnitState unit)
    {
        if ((unit.Gathering == null && !IsFed(unit)) || unit.Retraining != null || !unit.IsOfCrew || !_buildingsById.TryGetValue(unit.Inside, out BuildingState? building) || CrewMemberOf(building, unit.Definition) == null)
        {
            return false;
        }

        foreach (UnitState other in _units)
        {
            if (other.NeedTrip?.Crew == building.Id || other.Crewing == building.Id)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True for a Worker outside that can take a break: it stands idle or does a job it can go back to. One that was sent somewhere gets there first.</summary>
    private bool CanLeaveWork(UnitState unit) =>
        unit is { Gathering: not null, Hero: null, Muster: null, Retraining: null, Refuge: null, Hurt: null or { Bed.IsNone: true }, Crewing.IsNone: true, CanWork: true, Stealing: null or { IsUnderWay: false }, Weapon: null or { Order: Combat.CombatOrder.Idle } }
        && (!IsPuller(unit.Id) || WaitsWithCart(unit)) && !HasStakeErrand(unit.Id) && !IsAwayForItself(unit) && !IsRacing(unit.Id) && !IsAtMapEvent(unit.Id) && !IsAtGlade(unit.Id) && WheelOf(unit.Id).IsNone
        && (!unit.Mover.IsMoving || unit.IsWorking || IsHauler(unit.Id) || HasRoadJob(unit.Id) || HasClearErrand(unit.Id));

    /// <summary>True for one that pulls a Cart which stands and waits: somebody else takes it on.</summary>
    private bool WaitsWithCart(UnitState unit) =>
        _fleet?.CartOf(unit.Id)?.Activity is CartActivity.WaitsForGoods or CartActivity.WaitsForKeep or CartActivity.WaitsForRoom or CartActivity.NoRoad or CartActivity.WaitsOutStorm or CartActivity.WaitsForConvoy;

    /// <summary>What it does counts as not begun at its place, so that it walks back there before it goes on.</summary>
    private static void PutWorkDown(UnitState unit)
    {
        if (unit.Gathering is { Phase: GatheringPhase.Gathering } gathering)
        {
            gathering.Phase = GatheringPhase.MovingToDeposit;
        }

        if (unit.Builder is { Phase: BuilderPhase.Building } builder)
        {
            builder.Phase = BuilderPhase.MovingToConstructionSite;
        }
    }

    /// <summary>One tick of a Unit on its break: the walk, the meal or what else it came for, and back.</summary>
    private void TickNeedTrip(UnitState unit, NeedTrip trip)
    {
        bool isForage = _deposits.TryGet(trip.At, out DepositState? deposit);
        BuildingStores? table = isForage ? null : _stores!.At(trip.At);
        bool isForCare = trip.Need == NeedKind.Care;
        NeedRecord? care = isForCare ? CareOf(unit.Side) : null;
        if (isForCare ? care == null || !_buildingsById.TryGetValue(trip.At, out BuildingState? keeper) || !keeper.IsOperational || !HasCareFor(keeper, care)
            : isForage ? !IsGatherable(deposit!) || HasFood(unit.Side, isOpen: true) : table == null || !FeedsPeople(table) || !_stores!.HasMeal(table))
        {
            EndNeedTrip(unit, trip);
            return;
        }

        bool isThere = isForage
            ? IsWithinReach(unit, ClosestEdgePoint(deposit!.Position, deposit.Footprint, unit.Position), InteractionReachOf(unit))
            : IsAtBuilding(unit, _buildingsById[trip.At]);
        if (!isThere)
        {
            if (!unit.Mover.IsMoving && unit.RepathCooldown <= 0f)
            {
                unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
                if (!TryPlanWalkForNeed(unit, trip.At, out Vector3 point, out Vector3[]? path))
                {
                    EndNeedTrip(unit, trip);
                    return;
                }

                WalkPlanned(unit, point, path);
            }

            return;
        }

        unit.Mover.Stop(this);
        if (trip.Serve() < TicksIn(Mode.People!.EatSeconds))
        {
            return;
        }

        if (care != null)
        {
            UseCareOn(unit, _buildingsById[trip.At], care);
        }
        else if (isForage)
        {
            EatAt(unit, deposit!);
        }
        else
        {
            EatFrom(unit, table!);
        }

        EndNeedTrip(unit, trip);
    }

    /// <summary>Back to work, inside or out, or to where it stood.</summary>
    private void EndNeedTrip(UnitState unit, NeedTrip trip)
    {
        unit.NeedTrip = null;
        unit.RepathCooldown = 0f;
        unit.Mover.Stop(this);
        if (!trip.Crew.IsNone)
        {
            StartCrew(unit, trip.Crew);
        }
        else if (trip.Back is Vector3 place)
        {
            unit.Mover.TryMoveTo(this, place, ResolveMoveStoppingDistance(-1f), 1f);
        }
    }

    private bool TryPlanWalkForNeed(UnitState unit, EntityId at, out Vector3 point, out Vector3[]? path) => _deposits.TryGet(at, out DepositState? deposit)
        ? TryFindInteractionPoint(unit, deposit.Position, deposit.Footprint, InteractionReachOf(unit), out point, out path)
        : TryPlanWalkTo(unit, _buildingsById[at], out point, out path);
}
