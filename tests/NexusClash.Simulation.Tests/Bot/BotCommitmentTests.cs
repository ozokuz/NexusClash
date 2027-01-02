using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What a Bot does with its last fighters where Goods lie in stores, when it has too few for a usual wave and gets no more.</summary>
public sealed class BotCommitmentTests
{
    private const int Fighters = 4;

    /// <summary>Two would else stay at home and the third wait for more for good, and the match would never end.</summary>
    [Fact]
    public void ItEndsTheMatchWithThemWhenNobodyDefendsTheEnemyHq()
    {
        (Match match, MatchRunner runner) = Begin(fighters: 3, defenders: 0);
        match.StageWeather(WeatherPhase.Calm, secondsLeft: 900f); // A Storm would only send them home in between.

        Assert.True(FieldBotStage.Until(runner, () => match.Outcome.IsOver, 600f), "The enemy HQ still stands.");
        Assert.True(match.GetBuilding(TestColonies.HqOf(match)).IsAlive);
    }

    /// <summary>Their one strike is for the HQ, however many Workers they meet before.</summary>
    [Fact]
    public void ThoseThatDieOfTheirStrikePassByAWorkerOnTheWay()
    {
        (Match match, MatchRunner runner) = Begin(fighters: 8, defenders: 0, ShippedCombhold.Id, unit => unit is { Weapon.KillsUser: true });
        match.StageWeather(WeatherPhase.Calm, secondsLeft: 900f);
        BuildingState enemyHq = match.GetBuilding(match.StartingHqOf(SideId.Orange));
        UnitState worker = match.GetUnit(match.SpawnUnit(SideId.Orange, match.Definitions.Units.First(unit => unit.Gathering != null).Id, enemyHq.Position + new Vector3(-16f, 0f, 0f)));

        FieldBotStage.Until(runner, () => enemyHq.Hp < enemyHq.MaxHp || FightersOf(match).Length == 0, 400f);

        Assert.True(enemyHq.Hp < enemyHq.MaxHp, "None struck the HQ.");
        Assert.True(worker.IsAlive);
    }

    [Fact]
    public void ItKeepsThemWhenAsManyDefendTheEnemyHq()
    {
        (Match match, MatchRunner runner) = Begin(Fighters, Fighters);
        float nearest = float.PositiveInfinity;
        Vector3 enemyHq = match.GetBuilding(match.StartingHqOf(SideId.Orange)).Position;

        FieldBotStage.Until(runner, () =>
        {
            nearest = SimMath.Min(nearest, FightersOf(match).Select(unit => Vector3.Distance(unit.Position, enemyHq)).DefaultIfEmpty(nearest).Min());
            return false;
        }, 360f);

        Assert.True(nearest < 30f, $"It never looked there: {nearest} m.");
        Assert.True(FightersOf(match).Length >= Fighters - 1, $"{FightersOf(match).Length} are left.");
    }

    /// <summary>Of three colonies the nearest may be the one it can't beat. A Bot that waits until it can leaves the third, which nobody defends, alone for good.</summary>
    [Fact]
    public void AfterTheNearestTurnedItBackItGoesForTheNextEnemy()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed, MatchFormat.FreeForAllThree).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
            .WithFactions(ShippedElarans.Id, ShippedElarans.Id, ShippedElarans.Id).WithUnits(SideId.Cyan, new DefinitionId("guard"), 6).WithBot(SideId.Cyan).Build();
        Match match = stage.Match;
        Vector3 home = match.GetBuilding(TestColonies.HqOf(match)).Position;
        SideId[] enemies = [.. new[] { SideId.Orange, SideId.Lime }.OrderBy(side => Vector3.Distance(match.GetBuilding(match.StartingHqOf(side)).Position, home))];
        ScenarioStaging.SpawnNearHq(match, enemies[1], new DefinitionId("guard"), 8, loaded: true, enemies[1]);
        match.StageWeather(WeatherPhase.Calm, secondsLeft: 1500f);
        BuildingState target = match.GetBuilding(match.StartingHqOf(enemies[0]));

        Assert.True(stage.RunUntil(() => target.Hp < target.MaxHp, 900f), $"It never went there, and has {FightersOf(match).Length} fighters left.");
    }

    /// <summary>A battery sends its Unit to charge only when it is too low for the way back from an enemy HQ, and a flat one takes a place in the army for good.</summary>
    [Fact]
    public void ItFillsTheBatteriesOfThoseThatWaitAndWakesAFlatOne()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        Vector3 home = match.GetBuilding(TestColonies.HqOf(match)).Position;
        DefinitionId fighter = new("combat_robot");
        EntityId[] robots = [.. Enumerable.Range(0, 3).Select(i => match.SpawnUnit(SideId.Cyan, fighter, home + new Vector3(i == 2 ? 20f : 7f, 0f, i * 2f)))];
        TestBatteries.Of(match, robots[0]).Charge = TestBatteries.Of(match, robots[0]).Full * 2 / 5;
        TestBatteries.Drain(match, robots[2]);

        Assert.True(FieldBotStage.Until(runner, () => robots.All(robot => TestBatteries.Of(match, robot).PerMille > 500), 180f),
            $"They have {string.Join(", ", robots.Select(robot => TestBatteries.Of(match, robot).PerMille))}.");
    }

    private static UnitState[] FightersOf(Match match) => [.. match.Units.Where(unit => unit is { Side: SideId.Cyan, IsAlive: true, Weapon: not null, Gathering: null, Hero: null })];

    private static (Match Match, MatchRunner Runner) Begin(int fighters, int defenders, DefinitionId? faction = null, Func<UnitRecord, bool>? fights = null)
    {
        Match match = TestColonies.Begin(faction);
        EntityId enemyHq = match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(22f, 0f, 0f));
        DefinitionId fighter = match.Definitions.Units.First(fights ?? (unit => unit is { Weapon.Magazine: not null, Gathering: null, Hero: null })).Id;
        Spawn(SideId.Cyan, fighters, match.GetBuilding(TestColonies.HqOf(match)).Position + new Vector3(6f, 0f, 6f));
        Spawn(SideId.Orange, defenders, match.GetBuilding(enemyHq).Position + new Vector3(-7f, 0f, 0f));
        return (match, new MatchRunner(match, [new MatchBot(SideId.Cyan)], record: false));

        void Spawn(SideId side, int count, Vector3 at)
        {
            for (int i = 0; i < count; i++)
            {
                UnitState unit = match.GetUnit(match.SpawnUnit(side, fighter, at + new Vector3(0f, 0f, i * 1.3f)));
                unit.Weapon!.Ammo = unit.Weapon.MagazineCapacity;
            }
        }
    }
}
