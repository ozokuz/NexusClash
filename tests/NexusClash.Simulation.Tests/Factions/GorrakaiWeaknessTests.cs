using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What the Gorrakai are weak to, by the shipped numbers: an enemy who reads their Oath and stops it.</summary>
public sealed class GorrakaiWeaknessTests
{
    [Fact]
    public void AnEnemyWhoStopsTheirOathWinsAnEvenFightTheyWinWhenItIsKept()
    {
        Assert.True(WinAnEvenFight(enemyStopsTheOath: false));
        Assert.False(WinAnEvenFight(enemyStopsTheOath: true));
    }

    /// <summary>
    /// Whether three Cleavers beat three others after they swore that nobody falls. The enemy lets it be kept, and the Glory
    /// makes Elites, or kills one lone Worker to break it and attacks while they are weak.
    /// </summary>
    private static bool WinAnEvenFight(bool enemyStopsTheOath)
    {
        Match match = GorrakaiStage.Sworn(ShippedGorrakai.NobodyFalls);
        EntityId worker = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, -20f);
        EntityId[] cleavers = Cleavers(match, SideId.Cyan, z: 4f);
        EntityId trespasser = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 0f, 7f, SideId.Orange);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [cleavers[0]], trespasser).Succeeded);
        GorrakaiStage.SecondsUntil(match, () => match.OathsOf(SideId.Cyan)!.Count > 0, 5f);
        if (enemyStopsTheOath)
        {
            TestDamage.Deal(match, worker, match.GetUnit(worker).Hp, by: SideId.Orange);
        }
        else
        {
            GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Goods(match).Glory > 0, 61f);
            EntityId stone = match.Buildings.First(building => building.Definition == ShippedGorrakai.MootStone).Id;
            TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, cleavers, stone, ShippedGorrakai.EliteCleaver));
            GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.EliteCleaver) == 2, 15f);
        }

        EntityId[] band = [.. match.Units.Where(unit => IsFighter(unit, SideId.Cyan)).Select(unit => unit.Id)];
        TestOrders.Move(match, band, new Vector3(0f, 0f, 4f));
        GorrakaiStage.Seconds(match, 5f);
        TestOrders.Move(match, Cleavers(match, SideId.Orange, z: 14f), new Vector3(0f, 0f, 4f), MatchOrderKind.AttackMove);
        TestOrders.Move(match, band, new Vector3(0f, 0f, 14f), MatchOrderKind.AttackMove);
        GorrakaiStage.SecondsUntil(match, () => !match.Units.Any(unit => IsFighter(unit, SideId.Cyan)) || !match.Units.Any(unit => IsFighter(unit, SideId.Orange)), 60f);
        return match.Units.Any(unit => IsFighter(unit, SideId.Cyan));
    }

    private static EntityId[] Cleavers(Match match, SideId side, float z) =>
        [.. Enumerable.Range(0, 3).Select(i => GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, i - 1f, z, side))];

    private static bool IsFighter(UnitState unit, SideId side) => unit.Side == side && unit.IsAlive && unit.IsCombatUnit;
}
