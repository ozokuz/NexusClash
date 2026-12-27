using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Plays the Bot's Hero: it defends the HQ, goes with the attack group and otherwise waits at the rally
/// point. Badly hurt it goes into its Hero building, or to the HQ without one; dead it is revived
/// for Goods once the Side has plenty. When it uses which ability is in BotHeroDirector.Abilities.cs,
/// how it leaves its body and gets it back
/// in BotHeroDirector.Body.cs, what it bombs and strips in BotHeroDirector.Bombs.cs, whom it
/// challenges or keeps alive in BotHeroDirector.Duels.cs, when it drums, drives enemies off
/// and calls the fighters in BotHeroDirector.Drums.cs, where it flies in BotHeroDirector.Dragon.cs, whom it flies at and draws to itself in BotHeroDirector.Knight.cs, where it
/// swings and what it breaks in BotHeroDirector.Swashbuckler.cs, where it lays traps and what it spends in BotHeroDirector.Ledger.cs,
/// whom it spares and which building it favours in BotHeroDirector.Court.cs, and where it throws blades and sends its flock in BotHeroDirector.Spies.cs.
/// </summary>
internal sealed partial class BotHeroDirector(BotOathDirector oaths)
{
    private readonly List<UnitState> _enemies = new();
    private readonly List<BuildingState> _enemyBuildings = new();
    private bool _isRetreating;
    private bool _isRebuilding;

    /// <summary>
    /// True while a wave should wait for the Hero: it goes back to heal or for the body it lost, or is inside its building. One that is
    /// only scratched goes along, as it may never heal where it waits.
    /// </summary>
    public bool IsHealing(BotWorld w) =>
        w.Match.HeroOf(w.Side) is { IsAlive: true } side && (_isRetreating || _isRebuilding || w.Unit(side.Unit) == null);

    public void Tick(BotWorld w, BotCombatDirector combat, float deltaTime)
    {
        ForgetTravellers(w, deltaTime);
        SideHero side = w.Match.HeroOf(w.Side);
        if (!side.IsAlive)
        {
            _isRetreating = false;
            _isRebuilding = false;
            TryRevive(w);
            return;
        }

        // Inside its building it heals, and comes out whole by itself; one that is away comes back by itself too.
        if (w.Unit(side.Unit) is not { IsAlive: true, Hero: HeroState hero, Weapon: WeaponState weapon } unit
            || w.Match.Definitions.GetUnit(unit.HeroDefinition).Hero is not HeroRecord record)
        {
            return;
        }

        w.GetVisibleEnemyUnits(_enemies);
        _enemies.RemoveAll(static enemy => !enemy.PicksTargets);
        w.GetVisibleEnemyBuildings(_enemyBuildings);
        _enemyBuildings.RemoveAll(building => !w.IsDefensive(building) || building.Conditions.IsBroken);

        if (w.Abroad.Contains(unit.Id))
        {
            // It holds its place there and fights with all it has.
            UseAbilities(w, unit, hero, record, combat);
            return;
        }

        float hpShare = unit.Hp / (float)unit.MaxHp;
        _isRetreating = !combat.IsLastPush && !combat.IsAllIn && hpShare < (_isRetreating ? w.Tuning.HeroHealedHpShare : w.Tuning.HeroRetreatHpShare);
        if (hero.IsWall)
        {
            if (_isRetreating || !ShouldStandAsWall(w, unit))
            {
                PackUp(w, unit, record);
            }

            return;
        }

        TryStopDrum(w, unit, hero, record);
        _isRebuilding = !_isRetreating && !combat.IsLastPush && CanRebuildAtHome(w, hero, record);
        if (_isRetreating)
        {
            TryOpenWay(w, unit, hero, record, combat);
            TryLeaveBody(w, unit, hero, record);
            TryFlyHome(w, unit, hero, record);
            TrySwingHome(w, unit, hero, record);
            TryDriveOff(w, unit, hero, record);
            TryTrapPursuers(w, unit, hero, record);
            Retreat(w, unit);
            return;
        }

        UseAbilities(w, unit, hero, record, combat);
        if (!hero.IsWall && !_travellers.Contains(unit.Id))
        {
            if (hero.LostBody != null && !combat.IsLastPush && SeekBody(w, unit, hero, record))
            {
                return;
            }

            if (hero.IsDrumming)
            {
                WalkWithDrum(w, unit, combat);
            }
            else if (!SeekSite(w, unit, hero, record, combat) && !SeekBuildingToBreak(w, unit, hero, record, combat))
            {
                Lead(w, unit, weapon, record, combat);
            }
        }
    }

    /// <summary>Pays for the Hero once the Stockpile holds several times what that costs; until then the free respawn runs on.</summary>
    private static void TryRevive(BotWorld w)
    {
        foreach (BuildingState building in w.Buildings)
        {
            if (!building.IsOperational || w.Match.Definitions.GetBuilding(building.Definition).HeroHome == null)
            {
                continue;
            }

            GoodAmounts cost = w.Match.ReviveCostOf(w.Side, building.Definition);
            GoodAmounts stockpile = w.Stockpile;
            foreach (GoodAmount amount in cost)
            {
                if (stockpile[amount.Good] < amount.Amount * w.Tuning.HeroReviveStockFactor)
                {
                    return;
                }
            }

            w.Submit(MatchOrder.ForBuilding(MatchOrderKind.ReviveHero, w.Side, building.Id));
            return;
        }
    }

    private static void Retreat(BotWorld w, UnitState unit)
    {
        if (!unit.Crewing.IsNone)
        {
            return;
        }

        foreach (BuildingState building in w.Buildings)
        {
            if (building is { IsOperational: true, IsClosedToUnits: false }
                && w.Match.Definitions.IsHomeOf(w.Match.Definitions.GetBuilding(building.Definition).HeroHome, unit.Definition)
                && w.ForUnit(MatchOrderKind.Crew, unit.Id, building.Id).Applied)
            {
                return;
            }
        }

        // The rally point is in heal range of the HQ, but where the Hero would count as having arrived there may not be.
        if (Match.DistanceToEdge(w.RequiredHq, unit.Position) > w.Match.Definitions.Rules.UnitHqHealRange)
        {
            WalkTo(w, unit, w.GetHqRallyPoint(w.RequiredHq), tolerance: 0f);
        }
    }

    /// <summary>Sends the Hero where the Side needs it: at what threatens the HQ, with the attack group, to a building that needs its help, or to the rally point.</summary>
    private void Lead(BotWorld w, UnitState unit, WeaponState weapon, HeroRecord record, BotCombatDirector combat)
    {
        // Away with a wave it leaves the HQ to the Reserve; damage to the HQ calls the whole wave back.
        bool isAtHome = BotWorld.HorizontalDistance(unit.Position, w.RequiredHq.Position) <= w.Tuning.HqDefenseRadius;
        if (!combat.HqThreat.IsNone && (isAtHome || combat.WaveCenter == null))
        {
            if (!BotWorld.IsAttacking(weapon, combat.HqThreat))
            {
                w.ForUnit(MatchOrderKind.Attack, unit.Id, combat.HqThreat);
            }

            return;
        }

        if (combat is { WaveCenter: Vector3 center, WaveDestination: Vector3 destination })
        {
            // Not ahead of its wave: it closes up before it goes on.
            bool isWithWave = BotWorld.HorizontalDistance(unit.Position, center) <= w.Tuning.HeroLeashRadius;
            Vector3 goal = isWithWave ? destination : center;
            bool isUnderWay = weapon.Order == CombatOrder.AttackMoving
                && BotWorld.HorizontalDistance(weapon.AttackMovePoint, goal) <= w.Tuning.WaveRetargetDistance;
            bool hasArrived = weapon.Order == CombatOrder.Idle && BotWorld.HorizontalDistance(unit.Position, goal) <= w.Tuning.WaveRetargetDistance;
            if (!isUnderWay && hasArrived && isWithWave && !combat.WaveTarget.IsNone)
            {
                w.ForUnit(MatchOrderKind.Attack, unit.Id, combat.WaveTarget);
            }
            else if (!isUnderWay && !hasArrived && !BotWorld.IsAttacking(weapon, combat.WaveTarget))
            {
                w.AttackMove([unit.Id], goal, w.Tuning.HeroFollowStoppingDistance);
            }

            return;
        }

        if (combat.IsLastPush && w.FindNearestEnemyHq() is BuildingState enemyHq)
        {
            if (w.Match.Fog.CanTarget(w.Side, enemyHq.Id)
                && BotWorld.HorizontalDistance(unit.Position, enemyHq.Position) <= w.Tuning.RouteTargetRadius && weapon.Order == CombatOrder.Idle)
            {
                w.ForUnit(MatchOrderKind.Attack, unit.Id, enemyHq.Id);
            }
            else if (weapon.Order is not (CombatOrder.AttackMoving or CombatOrder.Attacking))
            {
                w.AttackMove([unit.Id], enemyHq.Position, w.Tuning.HeroFollowStoppingDistance);
            }

            return;
        }

        if (BuildingToVisit(w, unit, record) is BuildingState visit)
        {
            WalkTo(w, unit, visit.Position, w.Tuning.HeroFollowStoppingDistance);
            return;
        }

        WalkTo(w, unit, w.GetHqRallyPoint(w.RequiredHq), w.Tuning.RallyArrivalTolerance);
    }

    /// <summary>Moves the Hero to <paramref name="point"/> unless it is there, or on its way there.</summary>
    private static void WalkTo(BotWorld w, UnitState unit, Vector3 point, float tolerance)
    {
        bool isUnderWay = unit.Mover.IsMoving && BotWorld.HorizontalDistance(unit.Mover.Destination, point) <= w.Tuning.WaveRetargetDistance;
        if (!isUnderWay && BotWorld.HorizontalDistance(unit.Position, point) > tolerance)
        {
            w.Move(unit.Id, point, w.Tuning.HeroFollowStoppingDistance);
        }
    }
}
