using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What a Bot does with buildings that help their neighbours, fighters that die of their strike and fighters at their best at home, with the shipped Combhold.</summary>
public sealed class BotSpecialistTests
{
    /// <summary>On the real Maps, where Deposits and Cliffs leave little room, over the minutes its base grows most.</summary>
    [Theory]
    [InlineData(4242)]
    [InlineData(31)]
    public void ItBuildsAgainstItsOwnBuildingsAndShutsNobodyIn(int seed)
    {
        MatchRunner runner = BotMatches.Create(seed, MatchFormat.OneVsOne, factions: [ShippedCombhold.Id, ShippedCombhold.Id]);
        Match match = runner.Match;
        for (int minute = 0; minute < 4; minute++)
        {
            foreach (SideId side in MatchFormats.Sides(MatchFormat.OneVsOne))
            {
                TestMatches.SetGoods(match, side, ShippedGoods.Of(wood: 300, ore: 200, crystal: 20, metal: 40, honey: 60));
            }

            runner.Run(60 * TickRate.TicksPerSecond);
        }

        foreach (SideId side in MatchFormats.Sides(MatchFormat.OneVsOne))
        {
            BuildingState[] own = [.. match.Buildings.Where(building => building.IsAlive && building.Side == side)];
            Assert.True(own.Length >= 6, $"{side} has {own.Length} buildings");
            Assert.True(own.Count(building => match.NeighbourBonusOf(building)?.Count > 0) > own.Length / 2);

            Vector3 enemyHq = match.Buildings.First(building => building.Side != side && building.IsAlive).Position;
            Assert.All(match.Units.Where(unit => unit.IsAlive && unit.Side == side && unit.Inside.IsNone), unit =>
                Assert.True(unit.Mover.TryMoveTo(match, enemyHq + new Vector3(4f, 0f, 0f), 2f, 4f), $"{side}'s {unit.Definition} at {unit.Position} can't get out"));
        }
    }

    [Fact]
    public void ItSendsNoMoreOneStrikeFightersAtTheStrongestEnemyThanThatTakes()
    {
        Match match = CombholdStage.OnFlatGround();
        for (int i = 0; i < 5; i++)
        {
            CombholdStage.Unit(match, ShippedCombhold.Stinger, -14f, -14f + i);
        }

        DefinitionId strong = TestMatches.CombatRobot;
        EntityId robot = CombholdStage.Unit(match, strong, -4f, -12f, SideId.Orange);
        EntityId weak = CombholdStage.Unit(match, TestMatches.Worker, -6f, -12f, SideId.Orange);
        int hp = match.GetUnit(robot).Hp;
        int damage = ShippedDefinitions.Unit(ShippedCombhold.Stinger).Weapon!.Damage;

        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        for (int tick = 0; tick < 10 * TickRate.TicksPerSecond && match.Units.Any(unit => unit.Id == robot && unit.IsAlive); tick++)
        {
            runner.Step();
        }

        Assert.DoesNotContain(match.Units, unit => unit.Id == robot && unit.IsAlive);
        Assert.Equal(5 - ((hp + damage - 1) / damage), CombholdStage.Count(match, ShippedCombhold.Stinger));
        Assert.Contains(match.Units, unit => unit.Id == weak);
    }

    [Fact]
    public void AnAttackOfOneStrikeFightersTakesTheHqTheyCanDestroyBeforeItsDefenders()
    {
        Match match = CombholdStage.OnFlatGround();
        int needed = (ShippedDefinitions.Building(TestMatches.Hq).MaxHp / ShippedDefinitions.Unit(ShippedCombhold.Stinger).Weapon!.Damage) + 1;
        for (int i = 0; i < needed + 2; i++)
        {
            CombholdStage.Unit(match, ShippedCombhold.Stinger, 20f + (i % 7), 15f + (i / 7));
        }

        // They have no Ammo; enough of them that striking them first would leave too few for the HQ.
        for (int i = 0; i < 3; i++)
        {
            CombholdStage.Unit(match, TestMatches.CombatRobot, 22f, 24f + (i * 2f), SideId.Orange);
        }

        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        runner.Run(60 * TickRate.TicksPerSecond);

        Assert.DoesNotContain(match.Buildings, building => building.Side == SideId.Orange && building.IsAlive);
    }

    [Fact]
    public void FightersBestAtHomeStayThereWhenTheRestAttack()
    {
        Match match = CombholdStage.OnFlatGround();
        int wave = match.Definitions.GetFaction(ShippedCombhold.Id).BotPlan!.WaveSize;
        for (int i = 0; i < wave + 4; i++)
        {
            CombholdStage.Unit(match, i < 4 ? ShippedCombhold.DroneGuard : ShippedCombhold.Stinger, -20f + i, -20f);
        }

        MatchBot bot = new(SideId.Cyan);
        MatchRunner runner = new(match, [bot], record: false);
        for (int tick = 0; tick < 60 * TickRate.TicksPerSecond && bot.LaunchCount == 0; tick++)
        {
            runner.Step();
        }

        Assert.True(bot.LaunchCount > 0, "It launched no attack.");
        Assert.All(bot.AttackGroup, id => Assert.Equal(ShippedCombhold.Stinger, match.GetUnit(id).Definition));
        runner.Run(10 * TickRate.TicksPerSecond);
        float radius = ShippedDefinitions.Unit(ShippedCombhold.DroneGuard).HomeGround!.Radius;
        Assert.All(match.Units.Where(unit => unit.Definition == ShippedCombhold.DroneGuard), guard => Assert.True(Vector3.Distance(guard.Position, CombholdStage.CyanHq) < radius + 2f));
    }
}
