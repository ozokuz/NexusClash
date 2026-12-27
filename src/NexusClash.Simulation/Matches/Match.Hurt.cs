using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Hurt Units in a Match mode with a <see cref="HurtRecord"/>. Whatever hurts one calls <see cref="Hurt"/>; from then on it walks slowly and does no work. A Worker drops what it
/// did at once, so its place in a crew is free, and a fighter leaves when its Orders are done and nobody hits it any more. It goes to the bed where it is well soonest: at the HQ, which has
/// room for all, in a home, or in a building with a <see cref="CareRecord"/>. With no bed to get to it rests where it stands. When it is well it takes up again what it did.
/// </summary>
public sealed partial class Match
{
    private readonly List<UnitState> _hurt = [];
    private readonly List<(float Seconds, BuildingState Building)> _beds = [];

    /// <summary>Hurts <paramref name="unit"/> by <paramref name="cause"/>, if that hurts anybody in this mode. A Hero and what is neutral never are, and one that is hurt already doesn't get worse.</summary>
    internal void Hurt(UnitState unit, HurtCause cause)
    {
        if (Mode.Hurt is HurtRecord rules && unit is { IsAlive: true, Hurt: null, Hero: null, Neutral: null } && unit.Side != SideId.Neutral && rules.Causes.Contains(cause))
        {
            unit.Hurt = new HurtState(cause, rules.RestSeconds);
            NoteHarmInGlade(unit);
        }
    }

    /// <summary>Leaves <paramref name="id"/> hurt with <paramref name="hp"/> HP, as a fight does: how a test or a screenshot stages it.</summary>
    public void StageHurt(EntityId id, int hp)
    {
        UnitState unit = GetUnit(id);
        unit.TakeDamage(unit.Hp - hp);
        if (unit.IsAlive)
        {
            Hurt(unit, HurtCause.Fight);
        }
        else
        {
            FallWounded(unit);
        }
    }

    /// <summary>A hit of a fight hurts <paramref name="unit"/> once it has lost enough HP.</summary>
    private void HurtInFight(UnitState unit)
    {
        if (Mode.Hurt is HurtRecord rules && unit.Hp * 100L <= unit.MaxHp * (long)rules.FightPercent)
        {
            Hurt(unit, HurtCause.Fight);
        }
    }

    /// <summary>True for somebody on the way to a bed.</summary>
    private static bool IsOnWayToBed(UnitState unit) => unit is { Inside.IsNone: true, Hurt.Bed.IsNone: false };

    /// <summary>How fast a hurt <paramref name="unit"/> walks, as a share of its pace.</summary>
    private float HurtPaceOf(UnitState unit) => unit.Hurt == null ? 1f : Mode.Hurt!.WalkSpeed;

    /// <summary>How fast <paramref name="unit"/> gets on without a load, as a share of its pace and never more than all of it: what a way back has to be reckoned with.</summary>
    private float WalkShareOf(UnitState unit) => SimMath.Clamp(HurtPaceOf(unit) * MoodSpeedOf(unit), 0.1f, 1f);

    /// <summary>The Orders a hurt Unit takes: where to go, whom to fight and how to stay alive, but no work.</summary>
    private static bool IsForTheHurt(MatchOrderKind kind) => kind is MatchOrderKind.Move or MatchOrderKind.Attack or MatchOrderKind.AttackMove or MatchOrderKind.Rearm
        or MatchOrderKind.SetAutoRearm or MatchOrderKind.CastAbility or MatchOrderKind.TakeShelter or MatchOrderKind.SetAutoCharge or MatchOrderKind.GoCharge or MatchOrderKind.GoOn;

    /// <summary>True when <paramref name="care"/> is for such as <paramref name="unit"/>.</summary>
    private static bool IsCareFor(CareRecord care, UnitState unit) => care.OnlyWounded ? unit.Hurt is { IsWounded: true } or { NeedsRemedy: true } : care.ForRobots == (unit.Battery != null);

    /// <summary>The care <paramref name="unit"/> gets in <paramref name="building"/> now: none where nobody works, or where they know nothing of its kind.</summary>
    private CareRecord? CareFor(UnitState unit, BuildingState building) =>
        Definitions.GetBuilding(building.Definition).Care is CareRecord care && IsCareFor(care, unit) && IsManned(building) ? care : null;

    /// <summary>How long the patient <paramref name="unit"/> still lies there as things are, in seconds.</summary>
    internal float SecondsInBedOf(UnitState unit) => unit.Hurt!.SecondsLeft / (CareFor(unit, _buildingsById[unit.Inside])?.Speed ?? 1f);

    /// <summary>How many hurt Units <paramref name="building"/> has beds for, whether any is free or not; an HQ has room for all.</summary>
    internal int BedsIn(BuildingState building) => Mode.Hurt == null || building.Side == SideId.Neutral ? 0
        : IsHq(building) ? int.MaxValue
        : Definitions.GetBuilding(building.Definition) is { HeroHome: null } record ? record.Care is not CareRecord care ? HousingOf(building) : care.OnlyWounded && RescueOf(building.Side) == null ? 0 : care.Beds
        : 0;

    /// <summary>How many beds of <paramref name="building"/> somebody has, or is on the way to.</summary>
    internal int BedsTakenIn(EntityId building) => _places.BedsOf(building);

    /// <summary>True when <paramref name="building"/> takes <paramref name="unit"/> in to rest: one of its own Side or of an ally. While a Storm is on, a home and an HQ take in no more than are safe there, or being hurt would be a way to a place.</summary>
    private bool HasBedFor(UnitState unit, BuildingState building) => building.IsOperational && !building.IsClosedToUnits && AreAllies(building.Side, unit.Side)
        && (Definitions.GetBuilding(building.Definition).Care is not CareRecord care || IsCareFor(care, unit))
        && BedsIn(building) > 0
        && (IsStormOn && Definitions.GetBuilding(building.Definition).Care == null ? FreeShelterIn(building, unit.Side) > 0 : BedsIn(building) > BedsTakenIn(building.Id));

    private void TickHurt()
    {
        if (Mode.Hurt is not HurtRecord rules)
        {
            return;
        }

        // Whoever goes in or comes out changes the lists.
        _hurt.Clear();
        foreach (UnitState unit in EveryUnit())
        {
            if (unit is { IsAlive: true, Hurt: not null })
            {
                _hurt.Add(unit);
            }
        }

        if (_hurt.Count == 0)
        {
            return;
        }

        GiveRemedies();
        int look = SimMath.Max(1, TicksIn(rules.LookSeconds));
        foreach (UnitState unit in _hurt)
        {
            if (unit.IsWounded)
            {
                TickWounded(unit, unit.Hurt!);
            }
            else if (unit.Inside.IsNone)
            {
                TickHurtOutside(unit, unit.Hurt!, rules, look);
            }
            else
            {
                TickHurtInside(unit, unit.Hurt!);
            }
        }
    }

    private void TickHurtInside(UnitState unit, HurtState hurt)
    {
        BuildingState building = _buildingsById[unit.Inside];
        bool isPatient = unit.IsPatient;
        if (isPatient && !building.IsOperational)
        {
            unit.TakeBed(EntityId.None);
            LeaveBuilding(unit, building);
            return;
        }

        if (hurt.NeedsRemedy)
        {
            return;
        }

        float share = hurt.Rest(isPatient ? CareFor(unit, building)?.Speed ?? 1f : 1f);
        unit.ApplyFractionalHealing((unit.MaxHp - unit.Hp) * share);

        // Nobody is sent out into a Storm for being well.
        if (hurt.IsOver && !(isPatient && (IsStormOn || IsBellOn(unit.Side))))
        {
            GetWell(unit, hurt);
        }
    }

    private void TickHurtOutside(UnitState unit, HurtState hurt, HurtRecord rules, int look)
    {
        if (!unit.CanWork || unit.Refuge != null || IsOnWayToBed(unit))
        {
            return;
        }

        if (unit.Protest != null)
        {
            // It doesn't leave the others for a bed.
            RestInTheOpen(unit, hurt, rules);
            return;
        }

        if (!ConvoyOf(unit).IsNone && unit.Weapon is not { Target.IsLive: true })
        {
            // Its way ends nowhere, so it doesn't get there first. It goes back to the convoy once it is well.
            LeaveWork(unit, hurt);
        }

        QueuedOrder? job = JobOf(unit);
        if ((hurt.IsNew || job != null) && !IsAwayForItself(unit) && !IsBusyWithLoad(unit) && !IsSent(job))
        {
            // Work may come back to it later too: after a Walkout, or a while as a fighter.
            // It still gets to where it was sent, and drops the work it was to do there. A Cart it pulls it doesn't leave on the road, nor before the load is where it belongs.
            hurt.IsNew = false;
            if (unit is { Gathering: not null, Muster: null })
            {
                LeaveWork(unit, hurt);
            }
        }

        if (!CanGoToBed(unit, rules))
        {
            return;
        }

        if ((_tick + unit.Id.Value) % look == 0 && TryGoToBed(unit, hurt, rules))
        {
            return;
        }

        RestInTheOpen(unit, hurt, rules);
    }

    /// <summary>True for an Order that says where to go or whom to fight, not what to work at.</summary>
    private static bool IsSent(QueuedOrder? job) => job is { Kind: UnitOrderKind.Move or UnitOrderKind.Attack or UnitOrderKind.AttackMove };

    /// <summary>A tick of rest without a bed. In a Storm it takes cover from it.</summary>
    private void RestInTheOpen(UnitState unit, HurtState hurt, HurtRecord rules)
    {
        if (unit.Mover.IsMoving || (IsStormOn && !IsSafeFromStorm(unit.Position, unit.Side)))
        {
            return;
        }

        unit.ApplyFractionalHealing((unit.MaxHp - unit.Hp) * hurt.Rest(rules.OpenSpeed));
        if (hurt.IsOver)
        {
            GetWell(unit, hurt);
        }
    }

    private bool IsBusyWithLoad(UnitState unit) => _fleet?.CartOf(unit.Id) is { IsHarnessed: true } cart
        && (cart.IsOnRoad || (cart.Load != null && cart.Activity is (CartActivity.Driving or CartActivity.InQueue or CartActivity.Loading)));

    /// <summary>A hurt Worker, or a fighter with a convoy, lets go of what it does, a place in a crew too, and remembers it.</summary>
    private void LeaveWork(UnitState unit, HurtState hurt)
    {
        if (unit.NeedTrip is { Crew.IsNone: false } trip)
        {
            EndNeedTrip(unit, trip);
        }

        if (hurt.Work is null or { IsNothing: true })
        {
            hurt.Work = RememberWork(unit);
        }

        ClearOrders(unit);
        unit.Queue.Clear();
        unit.Mover.Stop(this);
    }

    /// <summary>Whoever has a new Order from its player doesn't go back to what it did before.</summary>
    private void ForgetWorkOfTheHurt(MatchOrder order, OrderOutcome outcome)
    {
        if (Mode.Hurt == null || !outcome.Applied || order.Kind is not (MatchOrderKind.Move or MatchOrderKind.Attack or MatchOrderKind.AttackMove or MatchOrderKind.EscortConvoy))
        {
            return;
        }

        foreach (EntityId id in order.Units)
        {
            if (_unitsById.TryGetValue(id, out UnitState? unit) && unit is { Hurt: HurtState hurt } && HasCurrentOrder(unit))
            {
                hurt.Work = null;
            }
        }
    }

    /// <summary>True for a hurt Unit outside with nothing left to do that nobody hit for a while.</summary>
    private bool CanGoToBed(UnitState unit, HurtRecord rules) => unit.Queue.Count == 0 && !HasCurrentOrder(unit) && !IsHauler(unit.Id) && !IsPuller(unit.Id)
        && (unit.Gathering != null || unit.SecondsSinceLastDamage >= rules.QuietSeconds)
        && !(unit.Weapon is { } weapon && (weapon.Order != Combat.CombatOrder.Idle || IsAutoFiring(unit, weapon)));

    /// <summary>Sends <paramref name="unit"/> to the bed where it is well soonest, the walk there and the rest together. A fighter comes back to where it stands now.</summary>
    private bool TryGoToBed(UnitState unit, HurtState hurt, HurtRecord rules)
    {
        float pace = unit.Speed * OffRoadPaceOf(unit) * rules.WalkSpeed;
        _beds.Clear();
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == unit.Side && HasBedFor(unit, building))
            {
                CareRecord? care = CareFor(unit, building);
                bool isAtOnce = care?.Remedy is GoodAmount remedy && HasRemedy(building, remedy);
                _beds.Add(((DistanceToEdge(building, unit.Position) / pace) + (isAtOnce ? 0f : hurt.SecondsLeft / (care?.Speed ?? 1f)), building));
            }
        }

        _beds.Sort(static (a, b) => a.Seconds != b.Seconds ? a.Seconds.CompareTo(b.Seconds) : a.Building.Id.CompareTo(b.Building.Id));
        for (int i = 0; i < _beds.Count && i < rules.BedsTried; i++)
        {
            if (TryPlanWalkTo(unit, _beds[i].Building, out Vector3 point, out Vector3[]? path))
            {
                hurt.Work ??= unit.Gathering == null ? new InterruptedWork([new QueuedOrder(UnitOrderKind.Move, unit.Position, EntityId.None, Definitions.Rules.MoveStoppingDistance)]) : null;
                ClearOrders(unit);
                unit.TakeBed(_beds[i].Building.Id);
                unit.RepathCooldown = 0f;
                WalkPlanned(unit, point, path);
                return true;
            }
        }

        return false;
    }

    private float OffRoadPaceOf(UnitState unit) => _roads == null ? 1f : OffRoadSpeedOf(unit.Side);

    /// <summary>One tick of the walk to a bed. When that is gone, the next look finds another.</summary>
    private void TickWayToBed(UnitState unit, HurtState hurt)
    {
        if (!_buildingsById.TryGetValue(hurt.Bed, out BuildingState? building) || building.Side != unit.Side || !building.IsOperational || building.IsClosedToUnits
            || (!IsAtBuilding(unit, building) && !TryKeepWalkingTo(unit, building)))
        {
            unit.TakeBed(EntityId.None);
            unit.Mover.Stop(this);
        }
        else if (IsAtBuilding(unit, building))
        {
            EnterBuilding(unit, building);
        }
    }

    /// <summary><paramref name="unit"/> is on its feet again and takes up what it did. A place in a crew it gets back only when that is free.</summary>
    private void GetWell(UnitState unit, HurtState hurt)
    {
        unit.Heal(unit.MaxHp);
        if (unit.IsPatient)
        {
            LeaveBuilding(unit, _buildingsById[unit.Inside]);
        }

        unit.Hurt = null;
        if (unit.Battery is { IsFlat: true } battery && Mode.Batteries is BatteriesRecord rules)
        {
            // Only a wounded one gets here without charge. Repaired it can at least walk to a station.
            battery.StandUp();
            battery.Charge = ShareOf(battery, rules.GiftPerMille);
        }

        if (unit.Refuge == null && unit.Inside.IsNone && hurt.Work is InterruptedWork work && unit.Queue.Count == 0 && !HasCurrentOrder(unit))
        {
            TakeUp(unit, work);
        }
    }

    /// <summary>Those who lie where there is a remedy for them get it, as far as it goes: those its Side wants up first, then the first to come into the match.</summary>
    private void GiveRemedies()
    {
        for (int i = 0; i < _hurt.Count; i++)
        {
            UnitState? first = null;
            foreach (UnitState unit in _hurt)
            {
                if (unit.IsPatient && unit.Hurt is { IsOver: false } && RemedyFor(unit) is GoodAmount needed && HasRemedy(_buildingsById[unit.Inside], needed)
                    && (first == null || (GoesFirst(unit) && !GoesFirst(first))))
                {
                    first = unit;
                }
            }

            if (first == null)
            {
                return;
            }

            BuildingState building = _buildingsById[first.Inside];
            GoodAmount remedy = RemedyFor(first)!.Value;
            _ = Goods.TryCharge(first.Side, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.InTray }, remedy.Good, remedy.Amount);
            first.Hurt!.EndRest();
            first.Heal(first.MaxHp);
        }
    }

    /// <summary>What puts <paramref name="patient"/> on its feet where it lies; null when nothing does, or nobody is there to give it.</summary>
    private GoodAmount? RemedyFor(UnitState patient) => CareFor(patient, _buildingsById[patient.Inside]) is not CareRecord care ? null
        : patient.Hurt!.NeedsRemedy ? RemedyOfWounded(patient.Side, patient.Battery != null) : care.Remedy;

    private bool HasRemedy(BuildingState building, GoodAmount remedy) =>
        _stores?.At(building.Id)?.InTray is GoodsStore tray && _stores.HeldIn(tray)[remedy.Good] >= remedy.Amount;

    private bool GoesFirst(UnitState unit) => (unit.Gathering == null) != _buildingsById[unit.Inside].Works.TreatsWorkersFirst;

    private OrderOutcome SubmitTreatFirst(SideId side, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(side, order.Target, out BuildingState? building);
        if (rejection == OrderRejection.None && (Mode.Hurt == null || Definitions.GetBuilding(building!.Definition).Care == null))
        {
            rejection = OrderRejection.TreatsNobody;
        }

        if (rejection == OrderRejection.None)
        {
            building!.Works.TreatsWorkersFirst = order.Value != 0;
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    /// <summary>What a building with beds keeps in its In-tray for those in them.</summary>
    private GoodAmounts RemediesKeptAt(BuildingState building)
    {
        if (Mode.Hurt == null || Definitions.GetBuilding(building.Definition).Care is not { RemedyKept: > 0 and int kept } care)
        {
            return [];
        }

        GoodAmounts own = care.Remedy is GoodAmount remedy ? [remedy with { Amount = remedy.Amount * kept }] : [];
        return RescueOf(building.Side) == null ? own : [.. own, .. RemediesOfWounded(building.Side, care).Where(other => own[other.Good] == 0).Select(other => other with { Amount = other.Amount * kept })];
    }

    /// <summary>Who is hurt, in entity-id order, and whom each building with beds treats first. Nothing at all in a mode where nobody is.</summary>
    private void WalkHurt(IStateWalker walker)
    {
        if (Mode.Hurt == null)
        {
            return;
        }

        foreach (UnitState unit in EveryUnit())
        {
            bool isHurt = unit.Hurt != null;
            walker.Walk(ref isHurt);
            unit.Hurt = isHurt ? unit.Hurt ?? new HurtState() : null;
            unit.Hurt?.Walk(walker);
            if (HasKnowHow)
            {
                unit.Hurt?.WalkWound(walker);
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (Definitions.GetBuilding(building.Definition).Care != null)
            {
                bool workersFirst = building.Works.TreatsWorkersFirst;
                walker.Walk(ref workersFirst);
                building.Works.TreatsWorkersFirst = workersFirst;
            }
        }

        if (HasKnowHow && Mode.Batteries == null)
        {
            // They stand with the batteries elsewhere.
            WalkList(walker, _robotErrands, errand => RobotErrand.Walk(walker, errand));
        }
    }
}
