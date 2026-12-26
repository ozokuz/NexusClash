using System;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>What a Match mode with a pace of its own and Packs makes of the definitions.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>
    /// These definitions at the pace of <paramref name="mode"/>. The mode in them has none left, so whoever plays them again, as a match does with
    /// narrowed ones, changes nothing.
    /// </summary>
    private MatchDefinitions AtPaceOf(MatchModeRecord mode)
    {
        if (ModeOrDefault(mode.Id).Pace is not PaceRecord pace)
        {
            return this;
        }

        return new MatchDefinitions(
            Rules with { UnitHqHealPerSecond = Rules.UnitHqHealPerSecond * pace.Healing, HeroHomeHealPerSecond = Rules.HeroHomeHealPerSecond * pace.Healing },
            BotTuning,
            Goods,
            [.. Units.Select(unit => unit with
            {
                Speed = unit.Speed * pace.Speed,
                MaxHp = pace.HpOf(unit.MaxHp),
                Weapon = unit.Weapon is WeaponRecord weapon ? weapon with { Damage = pace.DamageOf(weapon.Damage) } : null,
                Hero = pace.Of(unit.Hero),
            })],
            [.. Buildings.Select(building => building with
            {
                WeaponDamage = pace.DamageOf(building.WeaponDamage),
                Crank = building.Crank is CrankRecord crank ? crank with { BlastDamage = pace.DamageOf(crank.BlastDamage) } : null,
            })],
            Recipes,
            Factions,
            [.. Modes.Select(each => each.Id == mode.Id ? each with { Pace = null } : each)],
            Environments);
    }

    /// <summary>These definitions with a Pack for everybody who fights in <paramref name="mode"/>, Heroes too, and a stick for those with a Magazine.</summary>
    private MatchDefinitions WithPacksOf(MatchModeRecord mode)
    {
        if (mode.Supply is not SupplyRecord supply)
        {
            return this;
        }

        PackRecord pack = new(supply.Meals, SimMath.Max(1, (int)(supply.MealSeconds * TickRate.TicksPerSecond)));
        return new MatchDefinitions(
            Rules,
            BotTuning,
            Goods,
            [.. Units.Select(unit => unit.Weapon is WeaponRecord weapon && (weapon.PicksTargets || unit.Hero != null)
                ? unit with
                {
                    Pack = pack,
                    Weapon = weapon.Magazine == null ? weapon : weapon with { Stick = new StickRecord(SimMath.Max(1, (int)(weapon.Damage * supply.StickDamage)), supply.StickRange) },
                }
                : unit)],
            Buildings,
            Recipes,
            Factions,
            Modes,
            Environments);
    }

    private void ValidateSupply(MatchModeRecord mode)
    {
        if (mode.Pace is PaceRecord pace && pace is not { Speed: > 0f, Hp: > 0f, Damage: > 0f, Healing: > 0f })
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" stops its Units, their weapons or their healing.");
        }

        if (mode.Supply is not SupplyRecord supply)
        {
            return;
        }

        string owner = $"The supply of Match mode \"{mode.Id}\"";
        foreach (DefinitionId good in supply.MendGoods)
        {
            RequireGood(good, owner);
        }

        if (mode.Stores == null || supply is not { Meals: > 0, MealSeconds: > 0f, HungryAttackSpeed: > 0f and <= 1f, StickDamage: >= 0f and <= 1f, StickRange: > 0f, FillReach: > 0f, NearReach: >= 0f, LookSeconds: > 0f, WaitSeconds: > 0f })
        {
            throw new ArgumentException($"{owner} has Packs without stores to fill them at, meals that last no time, or nobody who looks after them.");
        }

        if (supply is not { HpPerGood: > 0, MendTray: > 0, FrontShots: >= 0f, FrontFood: >= 0f, FrontReach: > 0f } || supply.FrontShots + supply.FrontFood > 1f)
        {
            throw new ArgumentException($"{owner} mends nothing with its Goods, or fills a Depot at the front with more than it holds.");
        }
    }
}
