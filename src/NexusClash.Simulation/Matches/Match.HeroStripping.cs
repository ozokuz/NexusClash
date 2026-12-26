using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A Hero taking an enemy building apart: a Construction site (<see cref="StripSite"/>) or a finished one (<see cref="GutBuilding"/>). It stands beside it and
/// does nothing else: moving, attacking, a stun, a push or another Order ends it, and so does the site being finished or the building gone.
/// One that takes a site apart attacks by itself, which ends it too. Orders queued meanwhile wait for the end.
/// </summary>
public sealed partial class Match
{
    private void StartStripping(UnitState unit, BuildingState site)
    {
        ClearOrders(unit);
        unit.Queue.Clear();
        unit.Mover.Stop(this);
        FaceUnit(unit.Id, site.Position);
        unit.Hero!.StartStripping(site.Id);
    }

    private void TickStripping(UnitState unit, HeroState hero)
    {
        if (!hero.IsStripping)
        {
            return;
        }

        HeroRecord record = HeroRecordOf(unit);
        if ((record.SlotOf<StripSite>() ?? record.SlotOf<GutBuilding>()) is not AbilitySlot slot || record.AbilityIn(slot) is not AbilityRecord ability
            || !unit.CanWork || unit.Mover.IsMoving || unit.IsWorking || unit.Weapon is { Order: not CombatOrder.Idle }
            || !_buildingsById.TryGetValue(hero.StrippedSite, out BuildingState? site) || !site.IsAlive || site.IsUnderConstruction != ability.Effect is StripSite
            || !IsInCastRange(ability, DistanceToEdge(site, unit.Position)))
        {
            hero.StopStripping();
            return;
        }

        if (site.Conditions.IsBraced)
        {
            return;
        }

        switch (ability.Effect)
        {
            case StripSite strip:
                Strip(unit, hero, strip, site);
                break;
            case GutBuilding gut:
                Gut(unit, hero, gut, site);
                break;
        }
    }

    private void Gut(UnitState unit, HeroState hero, GutBuilding gut, BuildingState building)
    {
        TakeApart(unit, building, gut.HpShareLost * TickRate.TickSeconds / gut.Seconds);
        if (!building.IsAlive || hero.AdvanceGutting(TickRate.TickSeconds))
        {
            hero.StopStripping();
            building.StopCrank();
            building.Conditions.Break();
        }
    }

    /// <summary>Takes <paramref name="share"/> of its full HP from <paramref name="building"/>.</summary>
    private void TakeApart(UnitState unit, BuildingState building, float share)
    {
        int lost = building.WearDown(share);
        if (lost > 0)
        {
            NoteHurt(unit.Side, building.Side, lost);
            DamageBuilding(building.Id, lost, by: unit.Side);
            _tickEvents.Add(new EntityDamaged(_tick, building.Side, building.Position, building.Id, unit.Id, lost, building.Hp));
        }
    }

    private void Strip(UnitState unit, HeroState hero, StripSite strip, BuildingState site)
    {
        float share = strip.ShareLostPerSecond * TickRate.TickSeconds;
        int cost = 0;
        foreach (GoodAmount amount in Definitions.GetBuilding(site.Definition).Cost)
        {
            cost += amount.Amount;
        }

        int goods = hero.Strip(cost * share * strip.RefundShare);
        if (goods > 0)
        {
            Goods.Deposit(unit.Side, GoodsContext.At(unit.Position), strip.Good, goods);
        }

        site.LoseProgress(share);
        TakeApart(unit, site, share);
        if (!site.IsAlive)
        {
            hero.StopStripping();
        }
    }

    /// <summary>True while a Hero takes <paramref name="site"/> apart.</summary>
    internal bool IsStripped(BuildingState site)
    {
        foreach (SideId side in _sides)
        {
            if (HeroInPlay(side)?.Hero?.StrippedSite == site.Id)
            {
                return true;
            }
        }

        return false;
    }
}
