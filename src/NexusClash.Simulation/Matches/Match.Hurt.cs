using System.Collections.Generic;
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
    /// <summary>How many beds one that looks for one tries to find a way to.</summary>
    private const int BedsTried = 3;

    private readonly List<UnitState> _hurt = [];
    private readonly List<(float Seconds, BuildingState Building)> _beds = [];

    /// <summary>Hurts <paramref name="unit"/> by <paramref name="cause"/>, if that hurts anybody in this mode. A Hero and what is neutral never are, and one that is hurt already doesn't get worse.</summary>
    internal void Hurt(UnitState unit, HurtCause cause)
    {
        if (Mode.Hurt is HurtRecord rules && unit is { IsAlive: true, Hurt: null, Hero: null, Neutral: null } && unit.Side != SideId.Neutral && rules.Causes.Contains(cause))
        {
            unit.Hurt = new HurtState(cause, rules.RestSeconds);
        }
    }

    /// <summary>Leaves <paramref name="id"/> hurt with <paramref name="hp"/> HP, as a fight does: how a test or a screenshot stages it.</summary>
    public void StageHurt(EntityId id, int hp)
    {
        UnitState unit = GetUnit(id);
        unit.TakeDamage(unit.Hp - hp);
        Hurt(unit, HurtCause.Fight);
    }

    /// <summary>A hit of a fight hurts <paramref name="unit"/> once it has lost enough HP.</summary>
    private void HurtInFight(UnitState unit)
    {
        if (Mode.Hurt is HurtRecord rules && unit.Hp * 100L <= unit.MaxHp * (long)rules.FightPercent)
        {
            Hurt(unit, HurtCause.Fight);
        }
    }

    /// <summary>True for one that lies in its bed, and so isn't in the crew of the building it is in.</summary>
    internal static bool IsPatient(UnitState unit) => unit.Hurt is { Bed.IsNone: false } hurt && hurt.Bed == unit.Inside;

    /// <summary>True for one of those that <paramref name="building"/> is there for who are inside it: neither a patient nor somebody the bell called in.</summary>
    private static bool IsOfCrew(UnitState unit) => unit.Refuge == null && !IsPatient(unit);

    /// <summary>True for somebody on the way to a bed.</summary>
    private static bool IsOnWayToBed(UnitState unit) => unit is { Inside.IsNone: true, Hurt.Bed.IsNone: false };

    /// <summary>How fast a hurt <paramref name="unit"/> walks, as a share of its pace.</summary>
    private float HurtPaceOf(UnitState unit) => unit.Hurt == null ? 1f : Mode.Hurt!.WalkSpeed;

    /// <summary>How fast <paramref name="unit"/> gets on without a load, as a share of its pace and never more than all of it: what a way back has to be reckoned with.</summary>
    private float WalkShareOf(UnitState unit) => SimMath.Clamp(HurtPaceOf(unit) * MoodSpeedOf(unit), 0.1f, 1f);

    /// <summary>The Orders a hurt Unit takes: where to go, whom to fight and how to stay alive, but no work.</summary>
    private static bool IsForTheHurt(MatchOrderKind kind) => kind is MatchOrderKind.Move or MatchOrderKind.Attack or MatchOrderKind.AttackMove or MatchOrderKind.Rearm
        or MatchOrderKind.SetAutoRearm or MatchOrderKind.CastAbility or MatchOrderKind.TakeShelter or MatchOrderKind.SetAutoCharge or MatchOrderKind.GoCharge or MatchOrderKind.GoOn;

    /// <summary>The care <paramref name="unit"/> gets in <paramref name="building"/> now: none where nobody works, or where they know nothing of its kind.</summary>
    private CareRecord? CareFor(UnitState unit, BuildingState building) =>
        Definitions.GetBuilding(building.Definition).Care is CareRecord care && care.ForRobots == (unit.Battery != null) && IsManned(building) ? care : null;

    /// <summary>How long the patient <paramref name="unit"/> still lies there as things are, in seconds.</summary>
    internal float SecondsInBedOf(UnitState unit) => unit.Hurt!.SecondsLeft / (CareFor(unit, _buildingsById[unit.Inside])?.Speed ?? 1f);

    /// <summary>How many hurt Units <paramref name="building"/> has beds for, whether any is free or not; an HQ has room for all.</summary>
    internal int BedsIn(BuildingState building) => Mode.Hurt == null || building.Side == SideId.Neutral ? 0
        : IsHq(building) ? int.MaxValue
        : Definitions.GetBuilding(building.Definition) is { HeroHome: null } record ? record.Care?.Beds ?? HousingOf(building)
        : 0;

    /// <summary>How many beds of <paramref name="building"/> somebody has, or is on the way to.</summary>
    internal int BedsTakenIn(EntityId building)
    {
        int taken = 0;
        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                taken += unit is { IsAlive: true, Hurt: HurtState hurt } && hurt.Bed == building ? 1 : 0;
            }
        }

        return taken;
    }

    /// <summary>True when <paramref name="building"/> takes <paramref name="unit"/> in to rest. While a Storm is on, a home and an HQ take in no more than are safe there, or being hurt would be a way to a place.</summary>
    private bool HasBedFor(UnitState unit, BuildingState building) => building.IsOperational && !building.IsClosedToUnits
        && (Definitions.GetBuilding(building.Definition).Care is not CareRecord care || care.ForRobots == (unit.Battery != null))
        && BedsIn(building) > 0
        && (IsStormOn && Definitions.GetBuilding(building.Definition).Care == null ? FreeShelterIn(building, unit.Side) : BedsIn(building)) > BedsTakenIn(building.Id);

    private void TickHurt()
    {
        if (Mode.Hurt is not HurtRecord rules)
        {
            return;
        }

        // Whoever goes in or comes out changes the lists.
        _hurt.Clear();
        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                if (unit is { IsAlive: true, Hurt: not null })
                {
                    _hurt.Add(unit);
                }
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
            if (unit.Inside.IsNone)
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
        bool isPatient = IsPatient(unit);
        if (isPatient && !building.IsOperational)
        {
            hurt.Bed = EntityId.None;
            LeaveBuilding(unit, building);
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

        QueuedOrder? job = JobOf(unit);
        if ((hurt.IsNew || job != null) && !IsAwayForItself(unit) && !IsBusyWithLoad(unit) && job is not { Kind: UnitOrderKind.Move or UnitOrderKind.Attack or UnitOrderKind.AttackMove })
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

    /// <summary>A hurt Worker lets go of what it does, a place in a crew too, and remembers it.</summary>
    private void LeaveWork(UnitState unit, HurtState hurt)
    {
        if (unit.Meal is { Crew.IsNone: false } trip)
        {
            EndMealTrip(unit, trip);
        }

        if (hurt.Work is null or { Orders.Count: 0, Served.IsNone: true })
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
        if (Mode.Hurt == null || !outcome.Applied || order.Kind is not (MatchOrderKind.Move or MatchOrderKind.Attack or MatchOrderKind.AttackMove))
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
                bool isAtOnce = care?.Remedy is GoodAmount remedy && _stores?.At(building.Id)?.InTray is GoodsStore tray && _stores.HeldIn(tray)[remedy.Good] >= remedy.Amount;
                _beds.Add(((DistanceToEdge(building, unit.Position) / pace) + (isAtOnce ? 0f : hurt.SecondsLeft / (care?.Speed ?? 1f)), building));
            }
        }

        _beds.Sort(static (a, b) => a.Seconds != b.Seconds ? a.Seconds.CompareTo(b.Seconds) : a.Building.Id.CompareTo(b.Building.Id));
        for (int i = 0; i < _beds.Count && i < BedsTried; i++)
        {
            if (TryPlanWalkTo(unit, _beds[i].Building, out Vector3 point, out Vector3[]? path))
            {
                hurt.Work ??= unit.Gathering == null ? new RefugeState([new QueuedOrder(UnitOrderKind.Move, unit.Position, EntityId.None, Definitions.Rules.MoveStoppingDistance)], 0f) : null;
                ClearOrders(unit);
                hurt.Bed = _beds[i].Building.Id;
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
            hurt.Bed = EntityId.None;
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
        if (IsPatient(unit))
        {
            LeaveBuilding(unit, _buildingsById[unit.Inside]);
        }

        unit.Hurt = null;
        if (unit.Refuge == null && unit.Inside.IsNone && hurt.Work is RefugeState work && unit.Queue.Count == 0 && !HasCurrentOrder(unit))
        {
            unit.Refuge = work;
            GoBackToWork(unit);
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
                if (IsPatient(unit) && unit.Hurt is { IsOver: false } && CareFor(unit, _buildingsById[unit.Inside]) is { Remedy: GoodAmount } && HasRemedy(unit)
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
            GoodAmount remedy = CareFor(first, building)!.Remedy!.Value;
            _ = Goods.TryCharge(first.Side, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.InTray }, remedy.Good, remedy.Amount);
            first.Hurt!.EndRest();
            first.Heal(first.MaxHp);
        }
    }

    private bool HasRemedy(UnitState patient) => Definitions.GetBuilding(_buildingsById[patient.Inside].Definition).Care!.Remedy is GoodAmount remedy
        && _stores?.At(patient.Inside)?.InTray is GoodsStore tray && _stores.HeldIn(tray)[remedy.Good] >= remedy.Amount;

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
    private GoodAmounts RemediesKeptAt(BuildingRecord record) =>
        Mode.Hurt != null && record.Care is { Remedy: GoodAmount remedy, RemedyKept: > 0 and int kept } ? [remedy with { Amount = remedy.Amount * kept }] : [];

    /// <summary>Who is hurt, in entity-id order, and whom each building with beds treats first. Nothing at all in a mode where nobody is.</summary>
    private void WalkHurt(IStateWalker walker)
    {
        if (Mode.Hurt == null)
        {
            return;
        }

        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                bool isHurt = unit.Hurt != null;
                walker.Walk(ref isHurt);
                unit.Hurt = isHurt ? unit.Hurt ?? new HurtState() : null;
                unit.Hurt?.Walk(walker);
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
    }
}
