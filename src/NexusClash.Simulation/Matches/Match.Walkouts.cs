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
/// A Walkout: after a whole cycle at a step with a <see cref="MoodStepRecord.WalkoutPercent"/> some Workers leave what they do, stand at the HQ, later before a Commons, and take no Orders. They ask for one Good (Match.Wishes.cs). If
/// it is brought to the HQ in time they go back to what they did; otherwise they leave the match, and each arrives at a rival whose mood takes them (<see cref="MoodStepRecord.TakesLeavers"/>) and who has a bed free, if there is one.
/// </summary>
public sealed partial class Match
{
    private void BeginWalkout(SideId side, SideMood mood, MoodRecord rules, MoodStep at)
    {
        int percent = rules[at].WalkoutPercent;
        List<UnitState> workers =
        [
            .. EveryUnit().Where(unit => unit.Side == side && unit.IsAlive
                && unit is { Gathering: not null, Hero: null, Retraining: null, Muster: null, Refuge: null, Protest: null } && !IsAwayForItself(unit)),
        ];
        if (percent == 0 || workers.Count < 2)
        {
            return;
        }

        // The last one who can work now stays: somebody has to bring what the others ask for.
        EventRandom.Shuffle(workers);
        workers.RemoveAt(SimMath.Max(0, workers.FindLastIndex(unit => unit is { Hurt: null, CanWork: true })));
        int count = SimMath.Clamp(UnitCountOf(side) * percent / 100, 1, workers.Count);
        foreach (UnitState unit in workers.Take(count))
        {
            WalkOut(unit);
        }

        mood.IsWalkout = true;
        (mood.StopsAt, mood.Step) = (at, at);
        mood.WishTicks = rules.WishSeconds * TickRate.TicksPerSecond;
        GoodAmount? wish = ChooseWish(side, mood, rules);
        mood.WishGood = wish is GoodAmount asked ? _stores!.IndexOf(asked.Good) : -1;
        mood.WishAmount = wish?.Amount ?? 0;
        _tickEvents.Add(new PeopleWalkedOut(_tick, side, HqPlaceOf(side), count, wish?.Good, mood.WishAmount));
    }

    /// <summary><paramref name="unit"/> puts down what it does, comes out if it is in a crew, and remembers both.</summary>
    private void WalkOut(UnitState unit)
    {
        if (unit.NeedTrip is { Crew.IsNone: false } trip)
        {
            EndNeedTrip(unit, trip); // It is out of its crew only to eat.
        }

        InterruptedWork work;
        if (unit.Hurt is { } hurt && (unit.IsPatient || hurt.Work != null))
        {
            // The building it lies in is not where it works.
            work = hurt.Work ?? new InterruptedWork([]);
            hurt.Work = null;
            if (_buildingsById.TryGetValue(unit.Inside, out BuildingState? bed))
            {
                LeaveBuilding(unit, bed);
            }
        }
        else if (_buildingsById.TryGetValue(unit.Inside, out BuildingState? building))
        {
            work = new InterruptedWork([new QueuedOrder(UnitOrderKind.Crew, building.Position, building.Id, ResolveMoveStoppingDistance(-1f))]);
            LeaveBuilding(unit, building);
        }
        else
        {
            work = RememberWork(unit);
        }

        ClearOrders(unit);
        unit.Queue.Clear();
        unit.Mover.Stop(this);
        unit.Protest = new ProtestState(work);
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

    internal int CountWalkedOut(SideId side) => EveryUnit().Count(unit => unit.Side == side && unit.IsAlive && unit.Protest != null);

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

        List<UnitState> people = [.. EveryUnit().Where(unit => unit.Side == side && unit.IsAlive && unit.Protest != null)];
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
            ForgetMissingHabit(side, mood);
            EndWalkout(side, mood);
            Leave(side, people);
        }
    }

    /// <summary>Those who leave were the ones who couldn't do without a habit: the one they asked for, or else the first of those that are missing, which nobody asks for when it can't be had. Whoever stays no longer misses it.</summary>
    private void ForgetMissingHabit(SideId side, SideMood mood)
    {
        int asked = mood.WishGood < 0 ? -1 : FactionOf(side).Mood!.ComfortOf(Definitions.Goods[mood.WishGood].Id);
        ComfortState? missing = asked >= 0 && mood.Comforts[asked] is { IsHabit: true, IsHad: false } wished ? wished : mood.Comforts.FirstOrDefault(comfort => comfort is { IsHabit: true, IsHad: false });
        if (missing != null)
        {
            missing.IsHabit = false;
        }
    }

    /// <summary>The Side starts again from the first step that comes at once, and from a cycle that has just begun.</summary>
    private void EndWalkout(SideId side, SideMood mood)
    {
        mood.EndWalkout();
        mood.Step = AtOnce(FactionOf(side).Mood!, (int)mood.StopsAt);
        SizeHqBill(side);
    }

    private void GoBack(UnitState unit, ProtestState protest)
    {
        unit.Protest = null;
        if (unit.Refuge != null)
        {
            // The bell has it inside already: it goes back to work after the all-clear.
            unit.Refuge = unit.Refuge with { Work = protest.Work };
            return;
        }

        TakeUp(unit, protest.Work);
    }

    /// <summary><paramref name="people"/> of <paramref name="side"/> leave the match, and arrive one by one at the rival with the most room of those whose mood takes them.</summary>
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
            _places.Change();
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

    /// <summary>The building of a rival of <paramref name="side"/> where one who left it arrives: newcomers come to it for free, its Side is at a step that takes them and has a bed and room for one; null when there is none.</summary>
    private BuildingState? FindHost(SideId side)
    {
        BuildingState? best = null;
        int mostRoom = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == SideId.Neutral || building.Side == best?.Side || AreAllies(side, building.Side) || IsOutOfPlay(building.Side) || !building.IsOperational
                || Definitions.GetBuilding(building.Definition).Arrivals is not ArrivalRecord arrivals || !Definitions.HasHousing(FactionOf(building.Side))
                || MoodStepOf(building.Side) is not { TakesLeavers: true } || !HasRoomFor(building.Side, arrivals.Unit))
            {
                continue;
            }

            int room = (UnitCapOf(building.Side) * UnitRecord.WholePlace) - HalfPlacesUsedBy(building.Side);
            (best, mostRoom) = room > mostRoom ? (building, room) : (best, mostRoom);
        }

        return best;
    }
}
