using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>When the Bot casts what Madam Corvina can.</summary>
public sealed class CorvinaBotTests
{
    private static BotHeroStage Corvina() => new(ShippedBlackquill.Id, ShippedHeroes.BackRoom);

    [Fact]
    public void SheThrowsKnivesAtOneEnemyCloseByOrAtSeveralFurtherOff()
    {
        BotHeroStage stage = Corvina();
        EntityId far = stage.Spawn(SideId.Orange, TestDamage.Striker, new Vector3(5.5f, 0f, 0f));
        stage.Run(0.3f);
        Assert.DoesNotContain("feather_knives", stage.Casts);

        TestDamage.Destroy(stage.Match, far);
        stage.Spawn(SideId.Orange, TestDamage.Striker, new Vector3(2f, 0f, 0f));
        stage.Run(0.5f);
        Assert.Contains("feather_knives", stage.Casts);
    }

    [Fact]
    public void SheSetsHerCrowsOnACrowdAndSendsThemOnOnceItIsGone()
    {
        BotHeroStage stage = Corvina();
        EntityId[] crowd = [.. new[] { -1f, 0f, 1f }.Select(z => stage.Spawn(SideId.Orange, TestDamage.Striker, new Vector3(9f, 0f, z)))];
        stage.Run(0.5f);
        Assert.Equal(1, stage.Casts.Count(cast => cast == "murder_of_crows"));

        foreach (EntityId each in crowd)
        {
            TestDamage.Destroy(stage.Match, each);
        }

        foreach (float x in new[] { -1f, 0f, 1f })
        {
            stage.Spawn(SideId.Orange, TestDamage.Striker, new Vector3(x, 0f, 9f));
        }

        stage.Run(0.5f);
        Assert.Equal(2, stage.Casts.Count(cast => cast == "murder_of_crows"));
        Assert.Equal(BotHeroStage.Origin.Z + 9f, Assert.Single(stage.Match.AbilityAreas).Exit.Z, 1f);
    }

    [Fact]
    public void SheSpoilsAFactoryInReachOnce()
    {
        BotHeroStage stage = Corvina();
        stage.Match.AddBuilding(SideId.Orange, TestMatches.Station, BotHeroStage.Origin + new Vector3(3f, 0f, 0f));
        stage.Run(0.5f);
        Assert.DoesNotContain("counterfeit", stage.Casts);

        // It has nothing to work with, so it stays spoiled.
        TestMatches.SetGoods(stage.Match, SideId.Orange, []);
        stage.Match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, BotHeroStage.Origin + new Vector3(0f, 0f, 7f));
        stage.Run(ShippedDefinitions.Ability(ShippedHeroes.Corvina, AbilitySlot.Support).CooldownSeconds + 2f);
        Assert.Equal(1, stage.Casts.Count(cast => cast == "counterfeit"));
    }
}
