using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>What Heroes do with a Side's Goods and prices: spending a share for armour, taxing its buildings, and cheaper Retraining. Their growing hits are here too.</summary>
public sealed partial class Match
{
    /// <summary>How much more this hit of <paramref name="unit"/> on <paramref name="target"/> does for the ones before it (<see cref="GrowingHits"/>); counts it for the next.</summary>
    private int TakeHitBonus(UnitState unit, EntityId target)
    {
        if (unit.Hero is not HeroState hero || HeroRecordOf(unit).EffectOf<GrowingHits>() is not GrowingHits growing)
        {
            return 0;
        }

        int bonus = hero.HitBonusOn(target, growing);
        hero.NoteHit(target, growing);
        return bonus;
    }

    /// <summary>Spends <paramref name="share"/> of every Good of the Hero's Side on armour for its Units near him.</summary>
    private OrderRejection SpendOnArmour(UnitState hero, SpendForArmour spend, float share)
    {
        GoodAmounts cost = SpendForArmour.CostOf(Goods.Available(hero.Side, GoodsContext.SideWide), share);
        if (cost.Count == 0)
        {
            return OrderRejection.NotAffordable;
        }

        List<UnitState> near = _units.FindAll(unit =>
            unit.Side == hero.Side && unit.IsAlive && spend.Units.Contains(unit.Definition) && UnitEdgeDistance(unit, hero.Position) <= spend.Radius);
        int armour = spend.ArmourEach(HoardRecord.WeightOf(cost, Definitions.Goods), near.Count);
        if (armour <= 0)
        {
            return OrderRejection.NothingToAffect;
        }

        if (!Goods.TryCharge(hero.Side, GoodsContext.SideWide, cost))
        {
            return OrderRejection.NotAffordable;
        }

        foreach (UnitState unit in near)
        {
            unit.Conditions.Give(new UnitCondition(UnitConditionKind.Armour, spend.Seconds, armour), hero.Side);
        }

        return OrderRejection.None;
    }

    private OrderRejection CollectTax(UnitState hero, TaxBuildings tax)
    {
        bool any = false;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side != hero.Side || !building.IsOperational)
            {
                continue;
            }

            GoodsContext at = new(building.Id, building.Position);
            DefinitionId scarcest = tax.Goods[0];
            foreach (DefinitionId good in tax.Goods)
            {
                if (Goods.Available(hero.Side, at, good) < Goods.Available(hero.Side, at, scarcest))
                {
                    scarcest = good;
                }
            }

            Goods.Deposit(hero.Side, at, scarcest, tax.Amount);
            any = true;
        }

        return any ? OrderRejection.None : OrderRejection.NothingToAffect;
    }

    /// <summary>How much less Retraining in <paramref name="building"/> costs now, as a share; 0 without its Side's own Hero near it that makes it cheaper.</summary>
    internal float RetrainDiscountOf(BuildingState building) =>
        TryGetOwnHeroNear(building, out _, out CheaperRetraining? cheaper, effect => effect.Radius) ? cheaper.Discount : 0f;

    /// <summary>What <paramref name="change"/> costs a Unit that goes into <paramref name="building"/> now.</summary>
    internal GoodAmounts RetrainCostAt(BuildingState building, RetrainRecord change) => CheaperRetraining.CostOf(change.Cost, RetrainDiscountOf(building));
}
