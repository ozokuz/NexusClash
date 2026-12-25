using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>How the Bot gets, keeps and uses its Hero.</summary>
public sealed class BotHeroTests
{
    private static readonly DefinitionId _factory = new("robot_factory");

    [Fact]
    public void ItBuildsOneHeroBuildingBeforeASecondHqTheSameForTheSameMap()
    {
        DefinitionId[] built = ParallelWork.Run([4242, 4242, 7], seed =>
        {
            MatchRunner runner = BotMatches.Create(seed);
            Match match = runner.Match;
            for (int tick = 0; tick < 300 * TickRate.TicksPerSecond; tick++)
            {
                runner.Step();
                if (match.Buildings.FirstOrDefault(building => building.Side == SideId.Orange && match.Definitions.GetBuilding(building.Definition).HeroHome != null) is { } home)
                {
                    Assert.Single(match.Buildings, building => building.Side == SideId.Orange && match.Definitions.GetBuilding(building.Definition).IsHq);
                    return home.Definition;
                }
            }

            return default;
        });

        Assert.Equal(ShippedHeroes.SwitchRoom, built[0]);
        Assert.Equal(built[0], built[1]);
        Assert.Equal(ShippedHeroes.BlastDock, built[2]);
    }

    [Fact]
    public void ABadlyHurtHeroGoesIntoItsBuilding()
    {
        Stage stage = new(TestHeroes.Clankers, ShippedHeroes.SwitchRoom);
        stage.Run(1f);
        Assert.True(stage.Hero.Inside.IsNone);
        TestDamage.Deal(stage.Match, stage.Hero.Id, 240);

        stage.Run(5f);

        Assert.Equal(stage.Home, stage.Hero.Inside);
    }

    [Fact]
    public void ItRevivesItsHeroOnlyWithPlentyInTheStockpile()
    {
        Stage stage = new(TestHeroes.Clankers, ShippedHeroes.SwitchRoom);
        TestMatches.SetGoods(stage.Match, SideId.Cyan, ShippedGoods.Of(crystal: 10, metal: 20));
        TestHeroes.Kill(stage.Match, stage.Hero.Id);
        stage.Run(2f);
        Assert.False(stage.Match.HeroOf(SideId.Cyan).IsAlive);

        TestMatches.SetGoods(stage.Match, SideId.Cyan, ShippedGoods.Of(crystal: 100, metal: 100));
        stage.Run(1f);

        Assert.True(stage.Match.HeroOf(SideId.Cyan).IsAlive);
    }

    [Fact]
    public void ForemanOverclocksARobotCrowdAndDropsATurretInAFightOnly()
    {
        Stage stage = new(TestHeroes.Clankers, ShippedHeroes.SwitchRoom);
        for (int i = 0; i < 3; i++)
        {
            stage.Spawn(SideId.Cyan, TestMatches.CombatRobot, new Vector3(2f, 0f, i - 1f));
        }

        stage.Run(3f);
        Assert.Empty(stage.Casts);

        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(8f, 0f, 0f));
        stage.Run(2f);

        Assert.Contains("overclock", stage.Casts);
        Assert.Contains("drop_turret", stage.Casts);
    }

    [Fact]
    public void ForemanGoesToAFactoryAtWorkForADoubleShift()
    {
        Stage stage = new(TestHeroes.Clankers, ShippedHeroes.SwitchRoom);
        EntityId factory = stage.Match.AddBuilding(SideId.Cyan, _factory, new Vector3(-24f, 0f, -14f));
        TestMatches.SetGoods(stage.Match, SideId.Cyan, ShippedGoods.Of(wood: 5, ore: 5, crystal: 60, metal: 60));

        stage.Run(12f);

        Assert.Contains("double_shift", stage.Casts);
        Assert.True(stage.Match.GetBuilding(factory).Conditions.IsBursting);
    }

    [Fact]
    public void BulwarkStandsBeforeItsFriendsUnderFireAndPacksUpAfterwards()
    {
        Stage stage = new(TestHeroes.Clankers, ShippedHeroes.BlastDock);
        stage.Spawn(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-2f, 0f, 2f));
        stage.Spawn(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-2f, 0f, 0f));
        EntityId enemy = stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(6f, 0f, 1f));
        TestDamage.Deal(stage.Match, stage.Hero.Id, 1);
        stage.Run(0.5f);
        Assert.True(stage.Hero.Hero!.IsWall);

        if (stage.Match.TryGetUnit(enemy, out _))
        {
            TestHeroes.Kill(stage.Match, enemy, SideId.Orange);
        }

        stage.Run(1f);

        Assert.False(stage.Hero.Hero.IsWall);
    }

    [Fact]
    public void BulwarkStandsBeforeItsFriendsUnderFireFromATurret()
    {
        Stage stage = new(TestHeroes.Clankers, ShippedHeroes.BlastDock);
        stage.Spawn(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-2f, 0f, 2f));
        stage.Spawn(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-2f, 0f, 0f));
        stage.Match.AddBuilding(SideId.Orange, new DefinitionId("turret"), stage.Hero.Position + new Vector3(7f, 0f, 1f));
        TestDamage.Deal(stage.Match, stage.Hero.Id, 1);

        stage.Run(0.5f);

        Assert.True(stage.Hero.Hero!.IsWall);
    }

    [Fact]
    public void MarenCallsThreatenedWorkersToArms()
    {
        Stage stage = new(ShippedElarans.Id, ShippedHeroes.CaptainsQuarters);
        for (int i = 0; i < 3; i++)
        {
            stage.Spawn(SideId.Cyan, ShippedElarans.Worker, new Vector3(2f, 0f, i));
        }

        stage.Run(1f);
        Assert.DoesNotContain("to_arms", stage.Casts);
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(7f, 0f, 0f));
        stage.Run(0.5f);

        Assert.Contains("to_arms", stage.Casts);
    }

    [Fact]
    public void YsoldeAimsAtACrowdAndSparesALoneEnemy()
    {
        Stage stage = new(ShippedElarans.Id, ShippedHeroes.ManaSpire);
        TestMatches.SetGoods(stage.Match, SideId.Cyan, [new GoodAmount(ShippedGoods.Mana, 100)]);
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(7f, 0f, 0f));
        stage.Run(0.5f);
        Assert.Empty(stage.Casts);

        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(8.2f, 0f, 0f));
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(9.4f, 0f, 0f));
        stage.Run(0.5f);

        Assert.Contains("starfall", stage.Casts);
        Assert.Contains("mana_lance", stage.Casts);
    }

    [Fact]
    public void NoWaveLeavesWhileTheHeroHealsHoweverLongTheLastOneIsAgo()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        Stage stage = new(TestHeroes.Clankers, ShippedHeroes.SwitchRoom, shipped.With(botTuning: shipped.BotTuning with { FallbackWaitSeconds = 1f }));
        TestMatches.SetGoods(stage.Match, SideId.Cyan, ShippedGoods.Of(crystal: 100, metal: 100));
        TestDamage.Deal(stage.Match, stage.Hero.Id, 240);
        stage.Run(1f);
        SpawnRobots(stage, 6);

        stage.Run(6f);
        Assert.Equal(stage.Home, stage.Hero.Inside);
        Assert.Equal(0, stage.Bot.LaunchCount);

        stage.Hero.Heal(1000);
        stage.Run(3f);
        Assert.Equal(1, stage.Bot.LaunchCount);
    }

    [Fact]
    public void AWaveDoesNotWaitForAHeroThatIsHurtButDoesNotGoBackToHeal()
    {
        Stage stage = new(TestHeroes.Clankers, ShippedHeroes.SwitchRoom);
        TestMatches.SetGoods(stage.Match, SideId.Cyan, ShippedGoods.Of(crystal: 100, metal: 100));
        TestDamage.Deal(stage.Match, stage.Hero.Id, 100);
        SpawnRobots(stage, 6);

        stage.Run(3f);

        Assert.True(stage.Hero.IsDamaged);
        Assert.Equal(1, stage.Bot.LaunchCount);
    }

    [Fact]
    public void WithoutItsBuildingABadlyHurtHeroHealsAtTheHq()
    {
        Stage stage = new(TestHeroes.Clankers, ShippedHeroes.SwitchRoom);
        TestHeroes.Kill(stage.Match, stage.Home);
        stage.Hero.Position += new Vector3(3f, 0f, 3f); // Near the rally point, but out of heal range.
        TestDamage.Deal(stage.Match, stage.Hero.Id, 260);
        int hurt = stage.Hero.Hp;

        stage.Run(15f);

        Assert.True(stage.Hero.Hp > hurt);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(100, 0)] // Enough Wood and Ore to make the Metal from.
    public void TheReserveJoinsALastPushOnceTheGoodsForAFighterCannotBeMade(int rawForMetal, int launches)
    {
        // The Map has no Deposits, and Crystal alone makes no robot.
        Stage stage = new(TestHeroes.Clankers, ShippedHeroes.SwitchRoom);
        TestMatches.SetGoods(stage.Match, SideId.Cyan, ShippedGoods.Of(wood: rawForMetal, ore: rawForMetal, crystal: 100));
        SpawnRobots(stage, 2);

        stage.Run(3f);

        Assert.Equal(launches, stage.Bot.LaunchCount);
    }

    private static void SpawnRobots(Stage stage, int count)
    {
        for (int i = 0; i < count; i++)
        {
            EntityId robot = stage.Spawn(SideId.Cyan, TestMatches.CombatRobot, new Vector3(1f + (i % 3), 0f, 1f + (i / 3)));
            stage.Match.SetAmmo(robot, stage.Match.GetUnit(robot).Weapon!.MagazineCapacity);
        }
    }

    /// <summary>A 1v1 on flat ground where a Bot plays Cyan, with its Hero standing beside its Hero building in the middle.</summary>
    private sealed class Stage
    {
        private readonly MatchRunner _runner;
        private readonly EntityId _hero;

        public Stage(DefinitionId faction, DefinitionId home, MatchDefinitions? definitions = null)
        {
            Match = TestHeroes.Match(faction, definitions: definitions);
            // Beside the HQ's rally point, so the Hero has nowhere to go.
            Home = Match.AddBuilding(SideId.Cyan, home, new Vector3(-22f, 0f, -29f));
            TestHeroes.RunSeconds(Match, 0.2f);
            _hero = Match.HeroOf(SideId.Cyan).Unit;
            Match.GetUnit(_hero).Position = Origin;
            _runner = new MatchRunner(Match, [Bot], record: false);
        }

        /// <summary>Where the Bot's Units gather.</summary>
        private static Vector3 Origin => new(-22f, 0f, -22f);

        public Match Match { get; }
        public MatchBot Bot { get; } = new(SideId.Cyan);
        public EntityId Home { get; }
        public List<string> Casts { get; } = [];

        public UnitState Hero => TestHeroes.HeroOf(Match)!;

        /// <summary>Puts a Unit at <paramref name="offset"/> from where the Hero stands.</summary>
        public EntityId Spawn(SideId side, DefinitionId unit, Vector3 offset) => Match.SpawnUnit(side, unit, Origin + offset);

        public void Run(float seconds)
        {
            for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
            {
                Casts.AddRange(_runner.Step().Events.OfType<AbilityCast>().Select(cast => cast.Ability.Value));
            }
        }
    }
}
