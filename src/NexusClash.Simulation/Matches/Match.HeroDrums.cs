using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A Hero that drums: while it plays (<see cref="DrumBeat"/>) Units near it attack faster and it can't attack itself, Workers near it
/// work faster (<see cref="WorkerSpeedAura"/>), and it calls its Side's Combat units to it (<see cref="CallCombatUnits"/>).
/// </summary>
public sealed partial class Match
{
    private void SwitchDrum(UnitState unit, HeroState hero, DrumBeat beat)
    {
        if (hero.IsDrumming)
        {
            hero.StopDrum();
            return;
        }

        hero.StartDrum(beat.AttackFactor);
        LayDownWeapon(unit);
    }

    /// <summary>Ends what <paramref name="unit"/> attacks. An Attack-move goes on as a Move.</summary>
    private void LayDownWeapon(UnitState unit)
    {
        if (unit.Weapon is not WeaponState weapon)
        {
            return;
        }

        weapon.DropCharge();
        if (weapon.Order is CombatOrder.Attacking or CombatOrder.Charging)
        {
            weapon.ClearOrder();
            unit.Mover.Stop(this);
        }
        else if (weapon.Order == CombatOrder.AttackMoving)
        {
            Vector3 point = weapon.AttackMovePoint;
            float stoppingDistance = weapon.AttackMoveStoppingDistance;
            bool isHalted = weapon.AttackMoveHalted;
            HoldFireForMove(weapon);
            if (isHalted && unit.Mover.TryValidateDestination(this, point, out Vector3 sampled, out Vector3[]? path))
            {
                unit.Mover.TryMoveToValidated(this, sampled, path, stoppingDistance);
            }
        }
    }

    /// <summary>The drum of a Hero that goes inside a building falls silent, as when it is turned off.</summary>
    private void SilenceDrum(UnitState unit)
    {
        if (unit.Hero is { IsDrumming: true } hero && HeroRecordOf(unit).SlotOf<DrumBeat>() is AbilitySlot slot)
        {
            hero.StopDrum();
            hero.StartCooldown(slot, HeroRecordOf(unit).AbilityIn(slot)!.CooldownSeconds);
        }
    }

    /// <summary>What the drums give for this tick, Side by Side in Seat order.</summary>
    private void TickDrums()
    {
        foreach (SideId side in _sides)
        {
            if (HeroInPlay(side) is not { CanAct: true, Hero: { IsDrumming: true } hero } unit || HeroRecordOf(unit).EffectOf<DrumBeat>() is not DrumBeat beat)
            {
                continue;
            }

            foreach (UnitState other in _units)
            {
                if (AreAllies(other.Side, side) && IsUnitNear(unit, other, beat.Radius, beat.Units))
                {
                    other.Conditions.Give(new UnitCondition(UnitConditionKind.AttackSpeed, OneTickOfCondition, hero.DrumFactor), side);
                }
            }
        }
    }

    /// <summary>How fast <paramref name="worker"/> gathers and builds: 1, unless a Hero nearby makes it faster, of two the stronger, or hunger or a low mood slower; 0 while the rain has it standing still.</summary>
    internal float WorkerSpeedOf(UnitState worker)
    {
        float factor = 1f;
        foreach (SideId side in _sides)
        {
            if (TryGetHeroEffect(side, worker.Side, out UnitState? hero, out WorkerSpeedAura? aura) && UnitEdgeDistance(worker, hero.Position) <= aura.Radius)
            {
                factor = SimMath.Max(factor, aura.Factor);
            }
        }

        return IsShorted(worker) ? 0f : factor * HungerFactorOf(worker) * MoodSpeedOf(worker);
    }

    /// <summary>How fast those who build <paramref name="site"/> now do it on average: 1 when no Hero helps them and nobody is hungry.</summary>
    private float PaceOfBuilders(BuildingState site)
    {
        int active = 0;
        float sum = 0f;
        foreach (EntityId unit in site.Builders)
        {
            if (IsActivelyBuilding(unit, site.Id))
            {
                active++;
                sum += WorkerSpeedOf(_unitsById[unit]);
            }
        }

        return active > 0 ? sum / active : 1f;
    }

    /// <summary>Sends the Side's Combat units that can get there to places round <paramref name="hero"/>, and marks where it stands.</summary>
    private OrderRejection CallFighters(UnitState hero, DefinitionId ability, CallCombatUnits call)
    {
        // The Hero is planned for too, so nobody is sent to where it stands.
        List<EntityId> called = [hero.Id];
        foreach (UnitState unit in _units)
        {
            if (unit.Side == hero.Side && unit.IsAlive && unit.IsCombatUnit)
            {
                called.Add(unit.Id);
            }
        }

        IReadOnlyList<MoveSlot?> slots = PlanMove(called, hero.Position);
        bool any = false;
        for (int i = 1; i < called.Count; i++)
        {
            if (slots[i] is MoveSlot slot)
            {
                StartMove(called[i], slot.Destination, slot.Path, ResolveMoveStoppingDistance(-1f));
                _unitsById[called[i]].Conditions.Give(new UnitCondition(UnitConditionKind.MoveSpeed, call.Seconds, call.MoveFactor), hero.Side);
                any = true;
            }
        }

        if (!any)
        {
            return OrderRejection.NothingToAffect;
        }

        AddArea(hero, ability, hero.Position, hero.Position, call.Seconds);
        return OrderRejection.None;
    }
}
