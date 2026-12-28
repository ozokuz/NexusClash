using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// The mid-game combat stage (<see cref="StageScenarios.MidGameCombat"/>): Bots with armies send
/// their waves by Attack-move, the waves fight the enemy, across Elevation levels where the Map has
/// them, and Rearm by themselves (Auto-rearm), Turrets shoot the enemies that come near, and no shot
/// or blow ever hits an ally.
/// </summary>
public sealed class MidGameCombatStageTests
{
    private const float FightSeconds = 90f;
    private const float MaxSeconds = 120f;

    private sealed record Fight(HashSet<TeamId> TeamsHittingEnemies, bool TurretHit, int CrossLevelShots);

    [Fact]
    public void InTwoVsTwoEveryTeamAndATurretHitTheEnemyAndNoShotOrBlowEverHitsAnAlly()
    {
        // On this seed's Map a wave comes past a Turret early; on many others none does within the fight.
        Fight fight = PlayFight(MatchFormat.TwoVsTwo, map: null, seed: 4, inOpenCountry: true);

        AssertEveryTeamHitTheEnemy(fight, MatchFormat.TwoVsTwo);
        Assert.True(fight.TurretHit, $"No Turret hit an enemy within {FightSeconds} s.");
    }

    [Fact]
    public void OnAnElevatedMapTheArmiesTradeShotsBetweenLevels()
    {
        // On this seed's Map the armies meet across a Cliff; on many others they meet on one level.
        Fight fight = PlayFight(MatchFormat.OneVsOne, ElevatedMap(), seed: 113);

        AssertEveryTeamHitTheEnemy(fight, MatchFormat.OneVsOne);
        Assert.True(fight.CrossLevelShots > 0, $"No shot crossed between Elevation levels within {FightSeconds} s.");
    }

    [Fact]
    public void WavesAttackMoveAndTheirUnitsRearmByThemselves()
    {
        StagedMatch staged = StageScenarios.MidGameCombat().Build();
        Match match = staged.Match;
        Dictionary<EntityId, MatchOrderKind> lastOrderOfUnit = new();
        HashSet<SideId> attackMoved = new();
        HashSet<SideId> rearmedByThemselves = new();

        staged.RunUntil(() => rearmedByThemselves.Count > 0, MaxSeconds, result =>
        {
            foreach (AppliedOrder applied in result.Applied)
            {
                if (applied.Order.Kind == MatchOrderKind.AttackMove && applied.Phase == MatchOrderPhase.Bots)
                {
                    attackMoved.Add(applied.Order.Side);
                }

                if (applied.Order.Kind != MatchOrderKind.SetAutoRearm)
                {
                    foreach (EntityId unit in applied.Order.Units)
                    {
                        lastOrderOfUnit[unit] = applied.Order.Kind;
                    }
                }
            }

            foreach (UnitState unit in match.Units)
            {
                if (unit is { IsAlive: true, Weapon.Order: CombatOrder.Rearming }
                    && lastOrderOfUnit.TryGetValue(unit.Id, out MatchOrderKind last) && last == MatchOrderKind.AttackMove)
                {
                    rearmedByThemselves.Add(unit.Side);
                }
            }
        });

        Assert.Equal(MatchFormats.Sides(MatchFormat.TwoVsTwo).Count, attackMoved.Count);
        Assert.NotEmpty(rearmedByThemselves);
    }

    /// <summary>
    /// Plays <see cref="FightSeconds"/> of the stage, failing at the first shot or blow that hits an
    /// ally; returns the Teams that hit an enemy, whether a Turret did, and how many shots crossed
    /// between Elevation levels.
    /// </summary>
    private static Fight PlayFight(MatchFormat format, MapSettings? map, int seed = StageScenarios.DefaultSeed, bool inOpenCountry = false)
    {
        ScenarioBuilder scenario = StageScenarios.MidGameCombat(format, seed, map);
        StagedMatch staged = (inOpenCountry ? scenario.InOpenCountry() : scenario).Build();
        Match match = staged.Match;
        Dictionary<EntityId, SideId> sideOf = new();
        HashSet<TeamId> teamsHittingEnemies = new();
        bool turretHit = false;
        int crossLevelShots = 0;
        RememberSides(match, sideOf);

        staged.RunFor(FightSeconds, result =>
        {
            foreach ((EntityId attacker, EntityId target, long tick) in Hits(result))
            {
                if (sideOf.TryGetValue(attacker, out SideId attackerSide) && sideOf.TryGetValue(target, out SideId targetSide))
                {
                    Assert.False(
                        MatchFormats.AreAllies(format, attackerSide, targetSide),
                        $"{attackerSide}'s {attacker} hit ally {targetSide}'s {target} at tick {tick}.");
                    teamsHittingEnemies.Add(MatchFormats.TeamOf(format, attackerSide));
                    turretHit |= match.TryGetBuilding(attacker, out BuildingState turret) && turret.Definition == TestMatches.Turret;
                }
            }

            crossLevelShots += result.Events.OfType<ShotFired>().Count(shot =>
                MathF.Abs(match.GroundHeightAt(shot.Position) - match.GroundHeightAt(shot.TargetPoint)) >= MapTerrain.LevelHeight * 0.5f);
            RememberSides(match, sideOf);
        });

        return new Fight(teamsHittingEnemies, turretHit, crossLevelShots);
    }

    private static void AssertEveryTeamHitTheEnemy(Fight fight, MatchFormat format)
    {
        foreach (SideId side in MatchFormats.Sides(format))
        {
            TeamId team = MatchFormats.TeamOf(format, side);
            Assert.True(fight.TeamsHittingEnemies.Contains(team), $"{team} hit no enemy within {FightSeconds} s.");
        }
    }

    /// <summary>A Map with High ground, Cliffs and Ramps: two Elevation levels over 40% of it.</summary>
    private static MapSettings ElevatedMap() => TestMapSettings.Standard(MapShape.Square, 112, 112) with
    {
        ElevationLevels = 2,
        ElevationCoverage = 40,
        ObstacleDensity = 15,
    };

    private static IEnumerable<(EntityId Attacker, EntityId Target, long Tick)> Hits(TickResult result)
    {
        foreach (TickEvent tickEvent in result.Events)
        {
            switch (tickEvent)
            {
                case ShotFired shot:
                    yield return (shot.Shooter, shot.Target, shot.Tick);
                    break;
                case EntityDamaged damaged:
                    yield return (damaged.Source, damaged.Target, damaged.Tick);
                    break;
            }
        }
    }

    private static void RememberSides(Match match, Dictionary<EntityId, SideId> sideOf)
    {
        foreach (UnitState unit in match.Units)
        {
            sideOf[unit.Id] = unit.Side;
        }

        foreach (BuildingState building in match.Buildings)
        {
            sideOf[building.Id] = building.Side;
        }
    }
}
