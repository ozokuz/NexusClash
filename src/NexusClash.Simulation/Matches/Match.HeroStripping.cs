using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A Hero taking an enemy Construction site apart (<see cref="StripSite"/>). It stands beside the site and does nothing else: moving,
/// attacking, even by itself, a stun or a push ends it, and so does the site being finished or gone. Orders queued meanwhile wait for the end.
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
        if (record.SlotOf<StripSite>() is not AbilitySlot slot || record.AbilityIn(slot) is not { Effect: StripSite strip } ability
            || !unit.CanWork || unit.Mover.IsMoving || unit.IsWorking || unit.Weapon is { Order: not CombatOrder.Idle }
            || !_buildingsById.TryGetValue(hero.StrippedSite, out BuildingState? site) || !site.IsAlive || !site.IsUnderConstruction
            || !IsInCastRange(ability, DistanceToEdge(site, unit.Position)))
        {
            hero.StopStripping();
            return;
        }

        if (!site.Conditions.IsBraced)
        {
            Strip(unit, hero, strip, site);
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
        int lost = site.WearDown(share);
        if (lost > 0)
        {
            NoteHurt(unit.Side, site.Side, lost);
            DamageBuilding(site.Id, lost, by: unit.Side);
            _tickEvents.Add(new EntityDamaged(_tick, site.Side, site.Position, site.Id, unit.Id, lost, site.Hp));
        }

        if (!site.IsAlive)
        {
            hero.StopStripping();
        }
    }

    /// <summary>True while a Hero takes <paramref name="site"/> apart.</summary>
    internal bool IsStripped(BuildingState site)
    {
        if (site.IsUnderConstruction)
        {
            foreach (SideId side in _sides)
            {
                if (HeroInPlay(side)?.Hero?.StrippedSite == site.Id)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
