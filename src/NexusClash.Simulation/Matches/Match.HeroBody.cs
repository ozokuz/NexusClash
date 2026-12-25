using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Heroes that leave their body behind (<see cref="LeaveBody"/>) and go on foot until they have the Goods to
/// rebuild it, and what Heroes blow up: the body they leave and the rockets they fire. A Hero keeps its entity id, Orders and
/// abilities in both bodies, and dying on foot is a Hero's death like any other.
/// </summary>
public sealed partial class Match
{
    private OrderRejection LeaveBodyBehind(UnitState unit, LeaveBody leave, Vector3 point)
    {
        if (unit.Hero is not { LostBody: null } hero)
        {
            return OrderRejection.AbilityNotReady;
        }

        Vector3 from = unit.Position;
        OrderRejection rejection = Leap(unit, leave.Leap, point);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        hero.LoseBody(unit.Definition, unit.Hp, leave.RebuildGoods);
        unit.ChangeBody(Definitions.GetUnit(leave.OnFoot));
        unit.Conditions.DropArmour();
        BlowUp(unit, from, from, leave.BlastRadius, leave.Damage);
        return OrderRejection.None;
    }

    /// <summary>Gives <paramref name="unit"/> its body back once nothing is missing any more; only now does the ability that left it cool down.</summary>
    private void RegainBodyWhenRebuilt(UnitState unit, HeroState hero)
    {
        if (hero.LostBody is not DefinitionId body || hero.GoodsToRebuild > 0)
        {
            return;
        }

        HeroRecord record = HeroRecordOf(unit);
        unit.ChangeBody(Definitions.GetUnit(body), hero.LostBodyHp);
        hero.RegainBody();
        if (record.SlotOf<LeaveBody>() is AbilitySlot slot)
        {
            hero.StartCooldown(slot, record.AbilityIn(slot)!.CooldownSeconds);
        }
    }

    /// <summary>A Hero on foot inside its <paramref name="home"/> takes what its body still needs from its Side's Goods, as far as they go.</summary>
    private void RebuildFromStockpile(UnitState unit, BuildingState home)
    {
        if (unit.Hero is not { LostBody: not null } hero || HeroRecordOf(unit).EffectOf<LeaveBody>() is not LeaveBody leave)
        {
            return;
        }

        GoodsContext at = new(home.Id, home.Position);
        int taken = SimMath.Min(hero.GoodsToRebuild, Goods.Available(unit.Side, at, leave.Good));
        if (taken > 0 && Goods.TryCharge(unit.Side, at, leave.Good, taken))
        {
            hero.Rebuild(taken);
        }

        RegainBodyWhenRebuilt(unit, hero);
    }

    private OrderRejection FireRockets(UnitState unit, RocketVolley volley, Vector3 point)
    {
        if (!IsExplored(unit.Side, point))
        {
            return OrderRejection.TargetNotVisible;
        }

        FaceUnit(unit.Id, point);
        int rockets = volley.Rockets + (unit.Conditions.Armour / volley.ArmourPerRocket);
        for (int i = 0; i < rockets; i++)
        {
            // The square root spreads them evenly over the circle.
            double angle = Random.NextDouble() * SimMath.Pi * 2.0;
            float distance = SimMath.Sqrt((float)Random.NextDouble()) * volley.SpreadRadius;
            Vector3 at = point + new Vector3((float)SimMath.Cos(angle) * distance, 0f, (float)SimMath.Sin(angle) * distance);
            BlowUp(unit, at with { Y = GroundHeightAt(at) }, unit.Position, volley.BlastRadius, volley.Damage);
        }

        return OrderRejection.None;
    }

    /// <summary>Something of <paramref name="hero"/>'s, which came flying <paramref name="from"/> somewhere, blows up at <paramref name="at"/> and hurts every enemy near there.</summary>
    private void BlowUp(UnitState hero, Vector3 at, Vector3 from, float radius, int damage)
    {
        List<EntityId> near = EnemiesNear(hero.Side, at, radius);
        _tickEvents.Add(new AbilityBlast(_tick, hero.Side, at, hero.Id, from, radius));
        foreach (EntityId target in near)
        {
            DealDamage(target, damage, hero.Id, hero.Side);
        }
    }
}
