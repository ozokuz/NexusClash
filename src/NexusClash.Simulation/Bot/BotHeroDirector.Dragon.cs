using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Where the Bot's Hero flies: away from a fight it is losing, and to which Deposit while the Side has no fight for it.</summary>
internal sealed partial class BotHeroDirector
{
    /// <summary>Under fire on its way home, flies the first part of it, as far as the Side sees ground to land on.</summary>
    private void TryFlyHome(BotWorld w, UnitState unit, HeroState hero, HeroRecord record)
    {
        if (record.SlotOf<FlyToPoint>() is not AbilitySlot slot || hero.CooldownOf(slot) > 0f || !unit.CanAct || unit.Conditions.IsSilenced
            || unit.SecondsSinceLastDamage > w.Tuning.HeroUnderFireSeconds || !IsEngaged(w, unit))
        {
            return;
        }

        Vector3 home = w.GetHqRallyPoint(w.RequiredHq);
        float distance = BotWorld.HorizontalDistance(unit.Position, home);
        if (distance <= w.Tuning.HeroEngageRadius)
        {
            return;
        }

        float reach = SimMath.Min(distance, record.AbilityIn(slot)!.CastRange - 0.5f);
        for (int quarters = 4; quarters >= 2; quarters--)
        {
            var point = Vector3.Lerp(unit.Position, home, reach * quarters / (4f * distance));
            if (w.Match.Fog.IsVisible(w.Side, point) && Cast(w, unit, slot, point))
            {
                return;
            }
        }
    }

    /// <summary>
    /// The seen Deposit to fetch from: one that still fills the Hero, of the Raw resource the Stockpile has least of, the fullest of
    /// those. None while the Hero is needed for a wave, a fight or the HQ.
    /// </summary>
    private EntityId DepositToFetchFrom(BotWorld w, UnitState unit, FetchFromDeposit fetch, BotCombatDirector combat)
    {
        if (combat.IsLastPush || combat.WaveCenter != null || !combat.HqThreat.IsNone || IsEngaged(w, unit))
        {
            return EntityId.None;
        }

        DepositState? best = null;
        foreach (DepositState deposit in w.Match.Deposits)
        {
            if (deposit.RemainingYield < fetch.Amount || !w.Match.IsGatherable(deposit) || !w.Match.Fog.IsDepositVisible(w.Side, deposit.Id))
            {
                continue;
            }

            int more = best == null ? -1 : w.Stockpile[deposit.Good].CompareTo(w.Stockpile[best.Good]);
            if (more < 0 || (more == 0 && deposit.RemainingYield > best!.RemainingYield))
            {
                best = deposit;
            }
        }

        return best?.Id ?? EntityId.None;
    }
}
