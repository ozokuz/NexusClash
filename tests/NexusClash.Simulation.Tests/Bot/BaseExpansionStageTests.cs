using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// The base expansion stage (<see cref="StageScenarios.BaseExpansion"/>): with its opening done a
/// Bot's factories turn Raw resources into Metal, Ammo and Combat robots, and with its economy
/// established it builds a second HQ away from the enemy, without ever Demolishing.
/// </summary>
public sealed class BaseExpansionStageTests
{
    private const float MaxSeconds = 120f;

    [Fact]
    public void EachBotBuildsASecondHqNoNearerTheEnemyThanItsFirst()
    {
        StagedMatch staged = StageScenarios.BaseExpansion().Build();
        Match match = staged.Match;
        IReadOnlyList<SideId> sides = MatchFormats.Sides(MatchFormat.OneVsOne);
        int demolishes = 0;

        bool built = staged.RunUntil(
            () => sides.All(side => SecondHqOf(match, side) is { IsUnderConstruction: false }),
            MaxSeconds,
            result => demolishes += result.Applied.Count(applied => applied.Order.Kind == MatchOrderKind.Demolish));

        Assert.True(built, $"Not every Bot finished a second HQ within {MaxSeconds} s.");
        foreach (SideId side in sides)
        {
            Vector3 first = match.GetBuilding(match.StartingHqOf(side)).Position;
            Vector3 second = SecondHqOf(match, side)!.Position;
            foreach (SideId enemy in MatchFormats.EnemiesOf(MatchFormat.OneVsOne, side))
            {
                Vector3 enemyHq = match.GetBuilding(match.StartingHqOf(enemy)).Position;
                Assert.True(Horizontal(second, enemyHq) >= Horizontal(first, enemyHq), $"{side}'s second HQ stands nearer the enemy than its first.");
            }
        }

        Assert.Equal(0, demolishes);
    }

    [Fact]
    public void TheFactoriesMakeMetalAmmoAndCombatRobots()
    {
        StagedMatch staged = StageScenarios.BaseExpansion().Build();
        Match match = staged.Match;
        GoodAmounts last = match.Goods.Available(SideId.Cyan, GoodsContext.SideWide);
        bool madeMetal = false;
        bool madeAmmo = false;
        int combatRobots = 0;

        staged.RunUntil(() => madeMetal && madeAmmo && combatRobots > 0, MaxSeconds, result =>
        {
            GoodAmounts now = match.Goods.Available(SideId.Cyan, GoodsContext.SideWide);
            madeMetal |= now.Metal > last.Metal;
            madeAmmo |= now.Ammo > last.Ammo;
            last = now;
            combatRobots += result.Events.OfType<RobotProduced>()
                .Count(produced => produced.Side == SideId.Cyan && match.GetRobot(produced.Robot).Definition == TestMatches.CombatRobot);
        });

        Assert.True(madeMetal, "Cyan's Metal Factory made no Metal.");
        Assert.True(madeAmmo, "Cyan's Munitions Factory made no Ammo.");
        Assert.True(combatRobots > 0, "Cyan's Robot Factory made no Combat robot.");
    }

    private static BuildingState? SecondHqOf(Match match, SideId side) => match.Buildings.FirstOrDefault(building =>
        building.IsAlive && building.Side == side && building.Definition == TestMatches.Hq && building.Id != match.StartingHqOf(side));

    private static float Horizontal(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}
