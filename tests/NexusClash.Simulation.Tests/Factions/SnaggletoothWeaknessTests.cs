using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What the Snaggletooths are weak to, by the shipped numbers: a match with no wrecks, and damage to a wide area.</summary>
public sealed class SnaggletoothWeaknessTests
{
    [Fact]
    public void AQuietMatchLeavesThemFarLessScrap()
    {
        int quiet = ScrapAfterAMinute(wrecks: 0);
        int loud = ScrapAfterAMinute(wrecks: 6);

        // What a full crew makes in a minute, and nothing else.
        Assert.InRange(quiet, 1, 60);
        Assert.True(loud >= quiet * 1.5f, $"{loud} Scrap with wrecks and {quiet} without.");
    }

    [Fact]
    public void StarfallKillsACrowdOfStabbersButNotAsManyPlacesOfGuards()
    {
        Assert.Equal(0f, HpShareAfterStarfall(ShippedSnaggletooths.Id, ShippedSnaggletooths.Stabber, count: 8));
        Assert.True(HpShareAfterStarfall(ShippedElarans.Id, ShippedElarans.Guard, count: 4) > 0.4f);
    }

    /// <summary>The Scrap in the Stockpile a minute after <paramref name="wrecks"/> enemy Combat robots fell by the Workshop, with six Workers: three in it and three outside.</summary>
    private static int ScrapAfterAMinute(int wrecks)
    {
        Match match = SnaggletoothStage.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100, ore: 100));
        EntityId workshop = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop);
        EntityId[] workers = [.. Enumerable.Range(0, 6).Select(i => SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, (i * 0.9f) - 2.5f, 4f))];
        TestMatches.RunTicks(match, 1);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, workers[..3], workshop)).Succeeded);
        for (int i = 0; i < wrecks; i++)
        {
            TestHeroes.Kill(match, SnaggletoothStage.Unit(match, new DefinitionId("combat_robot"), (i * 1.5f) - 4f, 8f, SideId.Orange), SideId.Orange);
        }

        TestMatches.RunTicks(match, 1);
        if (match.Piles.Count > 0)
        {
            Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.GatherPile, SideId.Cyan, workers[3..], match.Piles[0].Id)).Succeeded);
        }

        SnaggletoothStage.Seconds(match, 60f);
        return SnaggletoothStage.Goods(match)[ShippedGoods.Scrap];
    }

    /// <summary>The share of its HP a crowd that fills four places has left after Archmage Ysolde Tarn's Starfall on it.</summary>
    private static float HpShareAfterStarfall(DefinitionId faction, DefinitionId fighter, int count)
    {
        Match match = TestHeroes.Match(ShippedElarans.Id, faction);
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Ysolde, new Vector3(0f, 0f, -10f));
        EntityId[] crowd = [.. Enumerable.Range(0, count).Select(i => match.SpawnUnit(SideId.Orange, fighter, new Vector3(((i % 4) * 0.8f) - 1.2f, 0f, (i / 4) * 0.8f)))];
        int full = crowd.Sum(unit => match.GetUnit(unit).Hp);
        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat, Vector3.Zero);
        TestHeroes.RunSeconds(match, 4.5f);
        return crowd.Sum(unit => match.TryGetUnit(unit, out UnitState state) && state.IsAlive ? state.Hp : 0) / (float)full;
    }
}
