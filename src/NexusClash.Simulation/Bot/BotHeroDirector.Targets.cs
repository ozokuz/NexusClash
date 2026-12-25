using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Which Unit or building the Bot's Hero casts on, and which choice it makes. This is the use for an
/// ability whose effect has no trigger of its own in <see cref="UseAbilities"/>.
/// </summary>
internal sealed partial class BotHeroDirector
{
    private readonly List<BuildingState> _seenBuildings = new();

    /// <summary>
    /// In a fight, the sturdiest own fighter or enemy the ability reaches, which gets the most out of
    /// what helps or hurts one Unit; at any time, the nearest enemy building it takes; without a fight, a Deposit to fetch from. None when there is none.
    /// </summary>
    private EntityId TargetFor(BotWorld w, UnitState unit, AbilityRecord ability, BotCombatDirector combat) => ability.Targeting switch
    {
        AbilityTargeting.FriendlyUnit when IsEngaged(w, unit) && SparesUser(ability) => UnitToSpare(w, unit, ability),
        AbilityTargeting.FriendlyUnit when IsEngaged(w, unit) => SturdiestInReach(w, unit, ability, w.Units),
        AbilityTargeting.EnemyUnit when IsEngaged(w, unit) && ability.Effect is StickyBomb bomb => UnitToBomb(w, unit, ability, bomb),
        AbilityTargeting.EnemyUnit when ability.Effect is ChallengeUnit => UnitToChallenge(w, unit, ability),
        AbilityTargeting.EnemyUnit when ability.Effect is FlyAtUnit => UnitToFlyAt(w, unit, ability),
        AbilityTargeting.EnemyUnit when IsEngaged(w, unit) => SturdiestInReach(w, unit, ability, _enemies),
        AbilityTargeting.EnemyBuilding when ability.Effect is StripSite && IsEngaged(w, unit) => EntityId.None,
        AbilityTargeting.EnemyBuilding when ability.Effect is GutBuilding =>
            combat.HqThreat.IsNone ? BuildingToBreak(w, unit, ability, ability.CastRange)?.Id ?? EntityId.None : EntityId.None,
        AbilityTargeting.Deposit when ability.Effect is FetchFromDeposit fetch => DepositToFetchFrom(w, unit, fetch, combat),
        AbilityTargeting.EnemyBuilding => NearestEnemyBuilding(w, unit, ability, ability.CastRange > 0f ? ability.CastRange : float.PositiveInfinity)?.Id ?? EntityId.None,
        _ => EntityId.None,
    };

    private static EntityId SturdiestInReach(BotWorld w, UnitState unit, AbilityRecord ability, IReadOnlyList<UnitState> among)
    {
        // An ability without a range is still for the fight the Hero is in.
        float reach = ability.CastRange > 0f ? ability.CastRange : w.Tuning.HeroEngageRadius;
        UnitState? best = null;
        foreach (UnitState other in among)
        {
            if (IsNear(unit, other, reach) && other.PicksTargets && (best == null || other.Hp > best.Hp)
                && !(other.Hero != null && ability.TargetLimits.HasFlag(AbilityTargetLimits.NoHeroes)))
            {
                best = other;
            }
        }

        return best?.Id ?? EntityId.None;
    }

    private BuildingState? NearestEnemyBuilding(BotWorld w, UnitState unit, AbilityRecord ability, float reach)
    {
        w.GetVisibleEnemyBuildings(_seenBuildings);
        BuildingState? nearest = null;
        float best = reach;
        foreach (BuildingState building in _seenBuildings)
        {
            float distance = Match.DistanceToEdge(building, unit.Position);
            if (distance <= best && (nearest == null || distance < best)
                && w.Match.Definitions.Allows(ability.TargetLimits, building.Definition, building.IsUnderConstruction)
                && !(ability.Effect is SpoilBatch && w.Match.KnowsSpoiled(w.Side, building)))
            {
                (nearest, best) = (building, distance);
            }
        }

        return nearest;
    }

    /// <summary>
    /// The number of the choice to cast <paramref name="ability"/> with; 0 for one that offers none. Of what spends
    /// a Good the largest share the Stockpile holds several times over, null when it holds none so often; of another Oath the
    /// likeliest, null while the sworn one goes well enough; of armour for Goods see <see cref="ArmourChoice"/>; else the last offered.
    /// </summary>
    private int? ChoiceFor(BotWorld w, UnitState unit, AbilityRecord ability, BotCombatDirector combat)
    {
        if (ability.Effect is ChangeOath)
        {
            return oaths.BetterOath(w, combat);
        }

        if (ability.Effect is SpendForArmour spend)
        {
            return ArmourChoice(w, unit, ability, spend, combat);
        }

        if (ability.Choices.Count == 0 || ability.Effect is not PiercingLine line)
        {
            return ability.Choices.Count;
        }

        int? choice = null;
        for (int i = 0; i < ability.Choices.Count; i++)
        {
            bool isLarger = choice is not int best || ability.Choices[i] > ability.Choices[best - 1];
            if (isLarger && CanSpare(w, line, ability.Choices[i]))
            {
                choice = i + 1;
            }
        }

        return choice;
    }

    /// <summary>True when the Stockpile holds <paramref name="share"/> of the most <paramref name="line"/> takes several times over.</summary>
    private static bool CanSpare(BotWorld w, PiercingLine line, float share) =>
        w.Stockpile[line.Good] >= line.MaxGoods * share * w.Tuning.HeroLineStockFactor;
}
