using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>When the Bot casts what Skitch the Taxman can.</summary>
public sealed class SkitchBotTests
{
    private static BotHeroStage Skitch() => new(ShippedCinderhoard.Id, ShippedHeroes.TaxVault);

    [Fact]
    public void HeTrapsTheNearestFighterAndLeavesWorkersAlone()
    {
        BotHeroStage stage = Skitch();
        stage.Spawn(SideId.Orange, ShippedCinderhoard.Worker, new Vector3(4f, 0f, 0f));
        stage.Run(1f);
        Assert.DoesNotContain("trapwork", stage.Casts);

        EntityId fighter = stage.Spawn(SideId.Orange, ShippedCinderhoard.Spearling, new Vector3(5f, 0f, 3f));
        stage.Run(0.3f);

        AbilityArea trap = Assert.Single(stage.Match.AbilityAreas);
        Assert.InRange(Vector3.Distance(trap.Position, stage.Match.GetUnit(fighter).Position), 0f, 1.5f);
    }

    [Fact]
    public void BadlyHurtHeLeavesATrapForWhoFollowsHim()
    {
        BotHeroStage stage = Skitch();
        TestDamage.Deal(stage.Match, stage.Hero.Id, stage.Hero.MaxHp * 9 / 10);
        stage.Spawn(SideId.Orange, ShippedCinderhoard.Spearling, new Vector3(5f, 0f, 0f));
        Vector3 stood = stage.Hero.Position;

        stage.Run(0.3f);

        Assert.InRange(Vector3.Distance(Assert.Single(stage.Match.AbilityAreas).Position, stood), 0f, 1.5f);
    }

    [Theory]
    [InlineData(0, 200, 0)] // Nobody beside him to help.
    [InlineData(3, 12, 0)] // 3 of 12 Wood are too little armour to take a hit.
    [InlineData(3, 200, 160)] // With the HQ in danger, half is 100 of Hoard: 37 armour each; all of it gives the most.
    public void HeSpendsTheHoardInAFightOfHisKobolds(int spearlings, int wood, int least)
    {
        BotHeroStage stage = Skitch();
        for (int i = 0; i < spearlings; i++)
        {
            stage.Spawn(SideId.Cyan, ShippedCinderhoard.Spearling, new Vector3(1f, 0f, i - 1f));
        }

        stage.Spawn(SideId.Orange, ShippedCinderhoard.Spearling, new Vector3(3f, 0f, 0f));
        TestMatches.SetGoods(stage.Match, SideId.Cyan, ShippedGoods.Of(wood: wood));
        stage.Run(2f);

        Assert.Equal(least > 0, stage.Casts.Contains("for_the_hoard"));
        Assert.True(TestMatches.GoodsOf(stage.Match, SideId.Cyan)[ShippedGoods.Wood] <= wood - least);
    }

    [Theory]
    [InlineData(0, false, 1)]
    [InlineData(-1, false, 0)] // Too few to be worth it yet.
    [InlineData(0, true, 0)] // Not in a fight.
    public void HeCollectsTaxesInPeaceOnceEnoughBuildingsPayThem(int more, bool fights, int casts)
    {
        BotHeroStage stage = Skitch();
        int buildings = stage.Match.Definitions.BotTuning.HeroBuildingsToTax + more;
        for (int i = stage.Match.Buildings.Count(building => building.Side == SideId.Cyan); i < buildings; i++)
        {
            stage.Match.AddBuilding(SideId.Cyan, ShippedCinderhoard.WarrenHole, new Vector3(-10f + (5f * i), 0f, -29f));
        }

        if (fights)
        {
            stage.Spawn(SideId.Orange, ShippedCinderhoard.Spearling, new Vector3(4f, 0f, 0f));
        }

        stage.Run(1f);

        Assert.Equal(casts, stage.Casts.Count(cast => cast == "tax_season"));
    }
}
