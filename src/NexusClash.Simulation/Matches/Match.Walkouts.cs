using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A Walkout: after a whole cycle at the lowest step some Workers leave what they do, stand at the HQ, later before a Commons, and take no Orders. They ask for one Good (Match.Wishes.cs). If
/// it is brought to the HQ in time they go back to what they did; otherwise they leave the match, and each arrives at a rival at the best step who has a bed free, if there is one.
/// </summary>
public sealed partial class Match
{
    private void BeginWalkout(SideId side, SideMood mood, MoodRecord rules)
    {
        int percent = rules[MoodStep.Worst].WalkoutPercent;
        List<UnitState> workers =
        [
            .. _units.Concat(_unitsInside).Where(unit => unit.Side == side && unit.IsAlive
                && unit is { Gathering: not null, Hero: null, Retraining: null, Muster: null, Refuge: null, Protest: null } && !IsAwayForItself(unit)),
        ];
        // The last one who can work stays: somebody has to bring what the others ask for.
        int most = SimMath.Min(workers.Count, CountWorkers(side) - 1);
        if (percent == 0 || most <= 0)
        {
            return;
        }

        mood.Walkouts++;
        uint Chance(UnitState unit) => unchecked(((uint)Settings.MapSeed ^ ((uint)mood.Walkouts * 2246822519u) ^ (uint)unit.Id.Value) * 2654435769u);
        workers.Sort((a, b) => Chance(a) != Chance(b) ? Chance(a).CompareTo(Chance(b)) : a.Id.CompareTo(b.Id));
        int count = SimMath.Clamp(UnitCountOf(side) * percent / 100, 1, most);
        foreach (UnitState unit in workers.Take(count))
        {
            WalkOut(unit);
        }

        mood.IsWalkout = true;
        mood.Step = MoodStep.Worst;
        mood.WishTicks = rules.WishSeconds * TickRate.TicksPerSecond;
        GoodAmount? wish = ChooseWish(side, mood, rules);
        mood.WishGood = wish is GoodAmount asked ? _stores!.IndexOf(asked.Good) : -1;
        mood.WishAmount = wish?.Amount ?? 0;
        _tickEvents.Add(new PeopleWalkedOut(_tick, side, HqPlaceOf(side), count, wish?.Good, mood.WishAmount));
    }

    /// <summary><paramref name="unit"/> puts down what it does, comes out if it is in a crew, and remembers both.</summary>
    private void WalkOut(UnitState unit)
    {
        List<QueuedOrder> orders = [];
        EntityId served = default;
        if (unit.Meal is { Crew.IsNone: false } trip)
        {
            EndMealTrip(unit, trip); // It is out of its crew only to eat.
        }

        if (unit.Hurt is { } hurt && (IsPatient(unit) || hurt.Work != null))
        {
            // The building it lies in is not where it works.
            orders.AddRange(hurt.Work?.Orders ?? []);
            served = hurt.Work?.Served ?? served;
            hurt.Work = null;
            if (_buildingsById.TryGetValue(unit.Inside, out BuildingState? bed))
            {
                LeaveBuilding(unit, bed);
            }
        }
        else if (_buildingsById.TryGetValue(unit.Inside, out BuildingState? building))
        {
            orders.Add(new QueuedOrder(UnitOrderKind.Crew, building.Position, building.Id, ResolveMoveStoppingDistance(-1f)));
            LeaveBuilding(unit, building);
        }
        else
        {
            Weather.RefugeState work = RememberWork(unit);
            orders.AddRange(work.Orders);
            served = work.Served;
        }

        ClearOrders(unit);
        unit.Queue.Clear();
        unit.Mover.Stop(this);
        unit.Protest = new ProtestState(orders, served);
    }

    /// <summary>One tick of somebody who walked out: to the HQ, and after a while on to a Commons if there is one.</summary>
    private void TickProtest(UnitState unit, ProtestState protest)
    {
        if (!_buildingsById.TryGetValue(protest.At, out BuildingState? at) || !at.IsAlive)
        {
            at = NearestOwn(unit, IsHq);
            protest.At = at?.Id ?? EntityId.None;
            protest.TicksThere = 0;
        }

        // One that made way for others stays there: back at the wall it would only be in their way again.
        bool stands = at != null && (IsAtBuilding(unit, at) || (protest.TicksThere > 0 && DistanceToEdge(at, unit.Position) <= Definitions.Rules.StepAsideLookout));
        if (at == null || (!stands && TryKeepWalkingTo(unit, at)))
        {
            return;
        }

        if (!unit.Mover.IsSteppingAside)
        {
            unit.Mover.Stop(this);
            FaceUnit(unit.Id, at.Position);
        }

        protest.TicksThere++;
        if (protest.TicksThere == TicksIn(FactionOf(unit.Side).Mood!.AtHqSeconds) && IsHq(at) && NearestOwn(unit, building => CommonsOf(building) != null) is BuildingState commons)
        {
            protest.At = commons.Id;
            protest.TicksThere = 0;
        }
    }

    private BuildingState? NearestOwn(UnitState unit, System.Func<BuildingState, bool> counts) =>
        NearestBuilding(unit, building => building.IsAlive && !building.IsUnderConstruction && counts(building), withWay: false, out _, out _);

    /// <summary>True for one that walked out, inside a building or not.</summary>
    internal bool HasWalkedOut(EntityId id) => (_unitsById.TryGetValue(id, out UnitState? unit) ? unit : _unitsInside.Find(inside => inside.Id == id)) is { Protest: not null };

    internal int CountWalkedOut(SideId side) => _units.Concat(_unitsInside).Count(unit => unit.Side == side && unit.IsAlive && unit.Protest != null);

    /// <summary>What is left of <paramref name="order"/> for those who still take Orders; null when it names only such who walked out.</summary>
    private MatchOrder? ForThoseAtWork(MatchOrder order)
    {
        if (order.Units.Count == 0 || MoodOf(order.Side) is not { IsWalkout: true } || !order.Units.Any(HasWalkedOut))
        {
            return order;
        }

        EntityId[] left = [.. order.Units.Where(id => !HasWalkedOut(id))];
        return left.Length == 0 ? null : order with { Units = left };
    }

    private void TickWalkout(SideId side, SideMood mood)
    {
        if (!mood.IsWalkout)
        {
            return;
        }

        List<UnitState> people = [.. _units.Concat(_unitsInside).Where(unit => unit.Side == side && unit.IsAlive && unit.Protest != null)];
        if (people.Count == 0)
        {
            EndWalkout(side, mood);
            return;
        }

        if (TakeWish(side, mood))
        {
            foreach (UnitState unit in people)
            {
                GoBack(unit, unit.Protest!);
            }

            EndWalkout(side, mood);
            _tickEvents.Add(new WishGranted(_tick, side, HqPlaceOf(side), people.Count));
            return;
        }

        if (--mood.WishTicks <= 0)
        {
            ForgetHabitAskedFor(side, mood);
            EndWalkout(side, mood);
            Leave(side, people);
        }
    }

    /// <summary>Those who leave for want of a habit were the ones who couldn't do without it: whoever stays no longer misses it.</summary>
    private void ForgetHabitAskedFor(SideId side, SideMood mood)
    {
        if (mood.WishGood >= 0 && FactionOf(side).Mood!.ComfortOf(Definitions.Goods[mood.WishGood].Id) is >= 0 and int comfort && !mood.Comforts[comfort].IsHad)
        {
            mood.Comforts[comfort].IsHabit = false;
        }
    }

    /// <summary>The Side starts again from the step above, and from a cycle that has just begun.</summary>
    private void EndWalkout(SideId side, SideMood mood)
    {
        mood.EndWalkout();
        mood.Step = MoodStep.Low;
        SizeHqBill(side);
    }

    private void GoBack(UnitState unit, ProtestState protest)
    {
        unit.Protest = null;
        if (unit.Refuge is Weather.RefugeState refuge)
        {
            // The bell has it inside already: it goes back to work after the all-clear.
            unit.Refuge = new Weather.RefugeState(protest.Orders, 0f) { Building = refuge.Building, Served = protest.Served };
            return;
        }

        ClearOrders(unit);
        unit.Mover.Stop(this);
        unit.Queue.Restore(protest.Orders);
        Serve(unit, protest.Served);
    }

    /// <summary><paramref name="people"/> of <paramref name="side"/> leave the match, and arrive one by one at the rival with the most room of those who are at the best step.</summary>
    private void Leave(SideId side, List<UnitState> people)
    {
        System.Numerics.Vector3 from = HqPlaceOf(side);
        foreach (UnitState unit in people)
        {
            if (_buildingsById.TryGetValue(unit.Inside, out BuildingState? inside))
            {
                LeaveBuilding(unit, inside);
            }

            ClearOrders(unit);
            DropCargoOf(unit);
            ReturnStolen(unit);
            unit.Mover.Disable(this);
            _units.Remove(unit);
            _unitsById.Remove(unit.Id);
        }

        int[] joined = new int[_sides.Count];
        foreach (UnitState _ in people)
        {
            if (FindHost(side) is not BuildingState home)
            {
                break;
            }

            SpawnBeside(home, Definitions.GetBuilding(home.Definition).Arrivals!.Unit);
            joined[(int)home.Side]++;
        }

        _tickEvents.Add(new PeopleLeft(_tick, side, from, people.Count, joined.Sum()));
        foreach (SideId host in _sides)
        {
            if (joined[(int)host] > 0)
            {
                _tickEvents.Add(new PeopleJoined(_tick, host, HqPlaceOf(host), side, joined[(int)host]));
            }
        }
    }

    /// <summary>The building of a rival of <paramref name="side"/> where one who left it arrives: newcomers come to it for free, its Side is at the best step and has a bed and room for one; null when there is none.</summary>
    private BuildingState? FindHost(SideId side)
    {
        BuildingState? best = null;
        int mostRoom = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == SideId.Neutral || building.Side == best?.Side || AreAllies(side, building.Side) || IsOutOfPlay(building.Side) || !building.IsOperational
                || Definitions.GetBuilding(building.Definition).Arrivals is not ArrivalRecord arrivals || !Definitions.HasHousing(FactionOf(building.Side))
                || MoodOf(building.Side)?.Step != MoodStep.Best || !HasRoomFor(building.Side, arrivals.Unit))
            {
                continue;
            }

            int room = (UnitCapOf(building.Side) * UnitRecord.WholePlace) - HalfPlacesUsedBy(building.Side);
            (best, mostRoom) = room > mostRoom ? (building, room) : (best, mostRoom);
        }

        return best;
    }
}
