using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The wounded of a Side that carries them off (<see cref="RescueWounded"/>). One that falls leaves <see cref="Units"/> for <see cref="UnitsInside"/>, though it is in no building: it is alive and
/// keeps its place in the Unit cap, but nobody can see, hit or order it, and it is lost to its Side only once its time is up. A Worker carries it to a building with beds. In there no rest helps
/// it, only the remedy of its kind (<see cref="GiveRemedies"/>). Whoever loses the bed, or whoever carried it, lies there again.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far behind its carrier a wounded one hangs, in metres.</summary>
    private const float WoundedBehind = 1.1f;

    /// <summary>What <paramref name="side"/> does for its wounded; null for one whose people die where they fall.</summary>
    internal RescueWounded? RescueOf(SideId side) => Mode.Hurt == null || !HasKnowHow || side == SideId.Neutral ? null : LearnedEffect<RescueWounded>(side);

    /// <summary>Those of every Side who lie wounded or are carried, in entity-id order.</summary>
    internal IEnumerable<UnitState> Wounded
    {
        get
        {
            foreach (UnitState unit in _unitsInside)
            {
                if (unit is { IsAlive: true, IsWounded: true })
                {
                    yield return unit;
                }
            }
        }
    }

    /// <summary>Whoever fetches <paramref name="wounded"/> or carries it; none when nobody does.</summary>
    internal EntityId FetcherOf(EntityId wounded)
    {
        foreach (RobotErrand errand in _robotErrands)
        {
            if (errand.Kind == RobotErrandKind.Fetch && errand.Robot == wounded)
            {
                return errand.Unit;
            }
        }

        return EntityId.None;
    }

    /// <summary><paramref name="unit"/> lost its last HP. If its Side cares for such, it isn't dead yet, and remembers its work before that is taken from it.</summary>
    private void FallWounded(UnitState unit)
    {
        if (unit is not { Hero: null, Neutral: null } || IsOutOfPlay(unit.Side) || RescueOf(unit.Side) is not RescueWounded rule)
        {
            return;
        }

        HurtState hurt = unit.Hurt ??= new HurtState(HurtCause.Fight, Mode.Hurt!.RestSeconds);
        if (unit is { Gathering: not null, Muster: null } && hurt.Work is null or { IsNothing: true })
        {
            if (unit.NeedTrip is { Crew.IsNone: false } trip)
            {
                EndNeedTrip(unit, trip);
            }

            hurt.Work = unit.Refuge?.Work ?? unit.Protest?.Work ?? RememberWork(unit);
        }

        unit.Protest = null;
        unit.Forced.End();
        hurt.Fall(TicksIn(rule.Seconds));
    }

    /// <summary>At the end of the tick in which it fell <paramref name="unit"/> is out of the fight. It is in none of the lists.</summary>
    private void LayDown(UnitState unit)
    {
        unit.LieWounded();
        unit.Mover.Enable();
        if (unit.Battery is { Carrier.IsNone: false } battery)
        {
            battery.Carrier = EntityId.None; // Enemies were carrying it off.
        }

        PutOnGround(unit);
        InsertById(_unitsInside, unit);
    }

    /// <summary><paramref name="unit"/>, which just lost its bed, lies outside with all its time before it.</summary>
    private void LieDownAgain(UnitState unit)
    {
        if (RescueOf(unit.Side) is not RescueWounded rule)
        {
            return;
        }

        unit.Hurt!.Fall(TicksIn(rule.Seconds));
        unit.TakeBed(EntityId.None);
        _units.Remove(unit);
        _unitsById.Remove(unit.Id);
        InsertById(_unitsInside, unit);
    }

    /// <summary>A tick of one that lies wounded. When nobody comes in time it dies, and counts for whoever shot it down.</summary>
    private void TickWounded(UnitState unit, HurtState hurt)
    {
        if (hurt.Bed.IsNone && hurt.Fade())
        {
            unit.TakeDamage(unit.Hp);
            NoteDefeated(hurt.DownedBy, unit);
            RewardDefeat(hurt.DownedWith, unit);
        }
    }

    /// <summary>The Good that alone gets <paramref name="patient"/> out of bed; null for one that gets well by resting.</summary>
    internal DefinitionId? RemedyAwaitedBy(UnitState patient) => patient.Hurt is { NeedsRemedy: true } && RescueOf(patient.Side) != null ? RemedyOfWounded(patient.Side, patient.Battery != null).Good : null;

    /// <summary>What makes a wounded one of <paramref name="side"/> whole.</summary>
    private GoodAmount RemedyOfWounded(SideId side, bool isRobot)
    {
        RescueWounded rule = RescueOf(side)!;
        return isRobot ? rule.Robots
            : !Eats(side) && FactionOf(side).NeedFor(NeedKind.Care) is { Choices: [GoodAmount own, ..] } ? own
            : rule.Living;
    }

    /// <summary>What buildings of <paramref name="side"/> with <paramref name="care"/> give the wounded: for those they are for, and in a camp for each kind the Side has.</summary>
    private IEnumerable<GoodAmount> RemediesOfWounded(SideId side, CareRecord care)
    {
        bool Has(bool robots) => FactionOf(side).OpeningUnits.Any(opening => Definitions.GetUnit(opening.Unit).Battery != null == robots);
        foreach (bool isRobot in new[] { false, true })
        {
            if (care.OnlyWounded ? Has(isRobot) : care.ForRobots == isRobot)
            {
                yield return RemedyOfWounded(side, isRobot);
            }
        }
    }

    /// <summary>The buildings with beds of <paramref name="side"/> begin to keep what its wounded need.</summary>
    private void OpenRemedies(SideId side)
    {
        foreach (BuildingState building in _stores == null ? [] : _buildings)
        {
            if (building.Side == side && !building.IsUnderConstruction && !RemediesKeptAt(building).IsEmpty)
            {
                BuildingStores at = _stores!.Open(building.Id, building.Side, building.Position);
                at.InTray ??= _stores.NewStore(StoreRole.InTray);
                SizeTrays(building);
            }
        }
    }

    /// <summary>The bed of its Side for <paramref name="wounded"/> with the shortest way from there; one without its remedy counts as further off. Null when none is free.</summary>
    private BuildingState? FindBedFor(UnitState wounded, RescueWounded rule)
    {
        GoodAmount remedy = RemedyOfWounded(wounded.Side, wounded.Battery != null);
        BuildingState? nearest = null;
        float closest = float.MaxValue;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == wounded.Side && Definitions.GetBuilding(building.Definition).Care != null && HasBedFor(wounded, building))
            {
                float distance = DistanceToEdge(building, wounded.Position) + (HasRemedy(building, remedy) ? 0f : rule.Reach);
                if (distance < closest)
                {
                    (nearest, closest) = (building, distance);
                }
            }
        }

        return nearest;
    }

    /// <summary>One tick of a Worker that fetches a wounded Unit: there, back with it, and then on to the next one near by.</summary>
    private void TickFetching(UnitState unit, RobotErrand errand)
    {
        if (RescueOf(unit.Side) is not RescueWounded rule)
        {
            EndRobotErrand(unit);
        }
        else if (Wounded.FirstOrDefault(other => other.Id == errand.Robot) is not UnitState wounded)
        {
            FetchNext(unit, rule);
        }
        else if (!errand.Home.IsNone)
        {
            TickBringingIn(unit, wounded, errand, rule);
        }
        else if (UnitMover.FlatDistance(unit.Position, wounded.Position) > RadiusOf(unit) + RadiusOf(wounded) + InteractionReachOf(unit))
        {
            KeepWalkingToRobot(unit, wounded);
        }
        else
        {
            // With every bed taken it waits beside it for one.
            unit.Mover.Stop(this);
            if ((_tick + unit.Id.Value) % (TickRate.TicksPerSecond / 2) == 0 && FindBedFor(wounded, rule) is BuildingState home)
            {
                wounded.TakeBed(home.Id);
                ReplaceErrand(errand with { Home = home.Id });
                unit.RepathCooldown = 0f;
            }
        }
    }

    private void ReplaceErrand(RobotErrand errand) => _robotErrands[_robotErrands.FindIndex(other => other.Unit == errand.Unit)] = errand;

    private void TickBringingIn(UnitState unit, UnitState wounded, RobotErrand errand, RescueWounded rule)
    {
        if (!_buildingsById.TryGetValue(errand.Home, out BuildingState? home) || home.Side != unit.Side || !home.IsOperational || home.IsClosedToUnits)
        {
            // The next look finds another bed.
            PutDownWounded(wounded.Id);
            ReplaceErrand(errand with { Home = EntityId.None });
        }
        else if (IsAtBuilding(unit, home))
        {
            wounded.Inside = home.Id;
            wounded.Position = home.Position;
            wounded.Hurt!.ReachBed();
            FillTank(wounded);
            FetchNext(unit, rule);
        }
        else if (!TryKeepWalkingTo(unit, home))
        {
            EndRobotErrand(unit);
        }
    }

    /// <summary><paramref name="unit"/> is done with one, and goes for the nearest that nobody is after.</summary>
    private void FetchNext(UnitState unit, RescueWounded rule)
    {
        _robotErrands.RemoveAll(errand => errand.Unit == unit.Id);
        unit.Mover.Stop(this);
        if (NearestWounded(unit.Side, unit.Position, rule.Reach) is UnitState next)
        {
            SendOnErrand(unit, RobotErrandKind.Fetch, next);
        }
    }

    private UnitState? NearestWounded(SideId side, Vector3 from, float reach)
    {
        UnitState? nearest = null;
        foreach (UnitState wounded in Wounded)
        {
            float distance = UnitMover.FlatDistance(wounded.Position, from);
            if (wounded.Side == side && distance <= reach && FetcherOf(wounded.Id).IsNone)
            {
                (nearest, reach) = (wounded, distance);
            }
        }

        return nearest;
    }

    /// <summary>Nobody carries <paramref name="id"/> any more: it lies where they were.</summary>
    private void PutDownWounded(EntityId id)
    {
        if (Wounded.FirstOrDefault(unit => unit.Id == id) is UnitState wounded)
        {
            wounded.TakeBed(EntityId.None);
            PutOnGround(wounded);
        }
    }

    private void MoveWounded(RobotErrand errand)
    {
        if (_unitsById.TryGetValue(errand.Unit, out UnitState? carrier) && Wounded.FirstOrDefault(unit => unit.Id == errand.Robot) is UnitState wounded)
        {
            Vector3 at = carrier.Position - (new Vector3((float)SimMath.Sin(carrier.Yaw), 0f, (float)SimMath.Cos(carrier.Yaw)) * WoundedBehind);
            wounded.Position = at with { Y = GroundHeightAt(at) };
            wounded.Yaw = carrier.Yaw;
        }
    }

    private OrderOutcome SubmitFetchWounded(SideId issuer, MatchOrder order, OrderTag tag)
    {
        List<UnitState> units = [];
        UnitState? target = null;
        OrderRejection rejection = RescueOf(issuer) is not RescueWounded rule ? OrderRejection.NeedsTechnology
            : order.Units.Count > 0 && ResolveOwnUnits(issuer, order, out units) is not OrderRejection.None and OrderRejection unfit ? unfit
            : FindFirstToFetch(issuer, order, out target) is not OrderRejection.None and OrderRejection wrong ? wrong
            : FindBedFor(target!, rule) == null ? OrderRejection.NotADepot
            : OrderRejection.None;
        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        if (order.Units.Count == 0)
        {
            return SendNearestForWounded(issuer, order, tag, target!);
        }

        // One is enough for each. The nearest takes the one that was named, and the others those round it.
        Vector3 at = target!.Position;
        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units.OrderBy(unit => UnitMover.FlatDistance(unit.Position, at)).ThenBy(unit => unit.Id))
        {
            if (unit is not { Gathering: not null, Hero: null, Muster: null })
            {
                tally.Refuse(OrderRejection.CannotCarry);
            }
            else if (target != null || (target = NearestWounded(issuer, at, RescueOf(issuer)!.Reach)) != null)
            {
                if (_unitsById.TryGetValue(FetcherOf(target.Id), out UnitState? before) && before != unit)
                {
                    EndRobotErrand(before);
                }

                SendOnErrand(unit, RobotErrandKind.Fetch, target);
                tally.Accept();
                target = null;
            }
        }

        return tally.Outcome();
    }

    /// <summary>The one an Order names, which nobody carries yet; without one the first that nobody is after.</summary>
    private OrderRejection FindFirstToFetch(SideId issuer, MatchOrder order, out UnitState? target)
    {
        target = Wounded.FirstOrDefault(unit => unit.Side == issuer && (order.Target.IsNone ? FetcherOf(unit.Id).IsNone : unit.Id == order.Target));
        return target == null || !target.Hurt!.Bed.IsNone ? OrderRejection.InvalidTarget : OrderRejection.None;
    }

    /// <summary>The nearest Worker with nothing to do goes for <paramref name="target"/>, or for an Order without a target one for each of the wounded, as far as there are any.</summary>
    private OrderOutcome SendNearestForWounded(SideId issuer, MatchOrder order, OrderTag tag, UnitState target)
    {
        List<UnitState> free = _units.FindAll(unit => unit.Side == issuer && unit is { IsAlive: true, Gathering: not null, Hero: null, Muster: null, Hurt: null, Protest: null, Refuge: null, CanWork: true }
            && IsUnitIdle(unit.Id) && !IsAwayForItself(unit));
        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState wounded in order.Target.IsNone ? [.. Wounded.Where(unit => unit.Side == issuer && FetcherOf(unit.Id).IsNone).OrderBy(unit => unit.Hurt!.SecondsToLive)] : new[] { target })
        {
            if (free.MinBy(unit => UnitMover.FlatDistance(unit.Position, wounded.Position)) is not UnitState nearest)
            {
                break;
            }

            free.Remove(nearest);
            SendOnErrand(nearest, RobotErrandKind.Fetch, wounded);
            tally.Accept();
        }

        OrderOutcome outcome = tally.Outcome();
        return outcome.Applied ? outcome : OrderOutcome.Refuse(tag, order.Kind, OrderRejection.NoUnits, 0);
    }
}
