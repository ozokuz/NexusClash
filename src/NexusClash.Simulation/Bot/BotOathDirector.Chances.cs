using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>How likely the Bot thinks it is to keep each Oath it is offered, by what it has and sees now.</summary>
internal sealed partial class BotOathDirector
{
    private void SwearTheLikeliest(BotWorld w, BotCombatDirector combat, SideOaths own, OathsRecord rule)
    {
        OathRecord? best = null;
        float likeliest = 0f;
        foreach (DefinitionId offer in own.Offers)
        {
            if (rule.OathOf(offer) is OathRecord oath && ChanceOf(w, combat, oath) is float chance && chance > likeliest)
            {
                best = oath;
                likeliest = chance;
            }
        }

        if (best != null && likeliest >= w.Tuning.OathMinChance)
        {
            w.Submit(MatchOrder.Choose(w.Side, best.Id));
        }
    }

    private float ChanceOf(BotWorld w, BotCombatDirector combat, OathRecord oath)
    {
        // Armed ones that needn't stay home.
        int free = SimMath.Max(0, CountArmed(w) - (combat.IsAllIn ? 0 : w.Tuning.ReserveCount));
        return oath.Task switch
        {
            OathTask.FinishBuildings => ShareToChance(CountSites(w) + CountAffordable(w, oath.Count), oath.Count, w.Tuning.OathChanceDone, w.Tuning.OathChancePart),
            OathTask.RetrainFighters => ShareToChance(CountTrainable(w), oath.Count, w.Tuning.OathChanceLikely + w.Tuning.OathChanceStep, w.Tuning.OathChancePart),
            _ when !combat.HqThreat.IsNone => oath.Task == OathTask.DefeatCombatUnits ? ChanceToDefeat(w, combat, oath) : w.Tuning.OathChanceUnlikely,
            OathTask.DestroyBuildings => HasBuildingNearWave(w, combat) ? w.Tuning.OathChanceLikely : ByStrength(w, free, w.Tuning.AttackLaunchCount),
            OathTask.DefeatCombatUnits => ChanceToDefeat(w, combat, oath),
            OathTask.HoldGround => ByStrength(w, free, oath.Count),
            _ => ChanceToLoseNobody(w, combat),
        };
    }

    /// <summary>With all it takes at hand, <paramref name="full"/>; with less, that share of <paramref name="part"/>.</summary>
    private static float ShareToChance(int have, int need, float full, float part) => have >= need ? full : part * have / need;

    private static float ByStrength(BotWorld w, int fighters, int need) => fighters > need ? w.Tuning.OathChanceEven + w.Tuning.OathChanceStep : fighters == need ? w.Tuning.OathChanceEven : w.Tuning.OathChanceUnlikely;

    /// <summary>A fight that is on and that the Side can win, with enough enemies in it.</summary>
    private float ChanceToDefeat(BotWorld w, BotCombatDirector combat, OathRecord oath)
    {
        int enemies = _enemyUnits.FindAll(unit => unit.IsCombatUnit && IsNearFight(w, combat, unit.Position)).Count;
        int own = CountArmed(w);
        return own <= enemies || enemies == 0 ? w.Tuning.OathChanceUnlikely : enemies >= oath.Count ? w.Tuning.OathChanceLikely : w.Tuning.OathChanceEven * (enemies + 1) / oath.Count;
    }

    /// <summary>Its wave is about to hit something that can hardly hit back.</summary>
    private float ChanceToLoseNobody(BotWorld w, BotCombatDirector combat)
    {
        int enemies = _enemyUnits.FindAll(unit => unit.IsCombatUnit && IsNearFight(w, combat, unit.Position)).Count
            + _enemyBuildings.FindAll(building => w.IsDefensive(building) && IsNearFight(w, combat, building.Position)).Count;
        bool canHurt = enemies > 0 || HasBuildingNearWave(w, combat);
        return canHurt && combat.AttackGroup.Count > 2 * enemies ? w.Tuning.OathChanceEven : w.Tuning.OathChanceUnlikely;
    }

    private bool HasBuildingNearWave(BotWorld w, BotCombatDirector combat) =>
        combat.WaveCenter is Vector3 wave && _enemyBuildings.Exists(building => BotWorld.HorizontalDistance(building.Position, wave) <= w.Tuning.RouteTargetRadius);

    /// <summary>True where the Side's wave or the defenders of its HQ would fight.</summary>
    private static bool IsNearFight(BotWorld w, BotCombatDirector combat, Vector3 position) =>
        (combat.WaveCenter is Vector3 wave && BotWorld.HorizontalDistance(position, wave) <= w.Tuning.LocalThreatRadius)
        || (w.Hq is BuildingState hq && BotWorld.HorizontalDistance(position, hq.Position) <= w.Tuning.HqDefenseRadius);

    private static int CountArmed(BotWorld w)
    {
        int armed = 0;
        foreach (UnitState unit in w.Units)
        {
            armed += unit.IsAlive && unit.Weapon != null && w.IsFighter(unit) ? 1 : 0;
        }

        return armed;
    }

    /// <summary>How many of the cheapest building the Stockpile pays for, up to <paramref name="most"/>; none without anyone to build.</summary>
    private static int CountAffordable(BotWorld w, int most)
    {
        if (CheapestBuilding(w) is not BuildingRecord building || w.CountLiveUnits(static unit => unit.CanBuild) == 0)
        {
            return 0;
        }

        int count = most;
        foreach (GoodAmount amount in building.Cost)
        {
            count = SimMath.Min(count, w.Stockpile[amount.Good] / amount.Amount);
        }

        return count;
    }

    /// <summary>How many Units the Side can send to become fighters now: Workers it can do without, and fighters it can pay to better.</summary>
    private static int CountTrainable(BotWorld w)
    {
        int workers = SimMath.Max(0, w.CountLiveUnits(static unit => unit.Gathering != null) - w.Tuning.OathWorkersMin);
        int trainable = 0;
        foreach (BuildingState building in w.Buildings)
        {
            if (!building.IsOperational || building.IsClosedToUnits)
            {
                continue;
            }

            bool takesWorkers = false;
            int upgrades = 0;
            foreach (RetrainRecord change in w.Match.Definitions.GetBuilding(building.Definition).Retrains)
            {
                UnitRecord from = w.Match.Definitions.GetUnit(change.From);
                if (!BotRoster.IsFighter(w.Match.Definitions.GetUnit(change.To)) || !w.CanAfford(change.Cost))
                {
                    continue;
                }

                if (from.Gathering != null)
                {
                    takesWorkers = true;
                }
                else if (upgrades == 0 && w.CountLiveUnits(unit => unit.Id == from.Id) > 0)
                {
                    upgrades = 1;
                }
            }

            trainable += upgrades;
            if (takesWorkers)
            {
                trainable += workers;
                workers = 0;
            }
        }

        return trainable;
    }
}
