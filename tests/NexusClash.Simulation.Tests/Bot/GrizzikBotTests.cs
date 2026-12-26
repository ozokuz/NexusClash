using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>When the Bot casts what Boss Grizzik can, and how it gets his walker back.</summary>
public sealed class GrizzikBotTests
{
    [Fact]
    public void RocketsAreForACrowdOrADefenceBuilding()
    {
        BotHeroStage stage = Grizzik();
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(7f, 0f, 0f));
        stage.Run(0.5f);
        Assert.DoesNotContain("shoulder_rockets", stage.Casts);

        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(8f, 0f, 0f));
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(8f, 0f, 1f));
        stage.Run(0.5f);
        Assert.Contains("shoulder_rockets", stage.Casts);

        BotHeroStage besieged = Grizzik();
        besieged.Match.AddBuilding(SideId.Orange, TestMatches.Turret, besieged.Hero.Position + new Vector3(8f, 0f, 1f));
        besieged.Run(0.5f);
        Assert.Contains("shoulder_rockets", besieged.Casts);
    }

    [Fact]
    public void BadlyHurtInAFightHeEjectsTowardHomeAndIsRebuiltInHisShed()
    {
        BotHeroStage stage = Grizzik();
        TestMatches.SetGoods(stage.Match, SideId.Cyan, ShippedGoods.Of(scrap: 40));
        stage.Hero.Position += new Vector3(14f, 0f, 6f);
        TestDamage.Deal(stage.Match, stage.Hero.Id, 270);
        stage.Run(0.5f);
        Assert.DoesNotContain("eject", stage.Casts); // Nobody is after him.

        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, stage.Hero.Position - BotHeroStage.Origin + new Vector3(6f, 0f, 0f));
        float before = Vector3.Distance(stage.Hero.Position, BotHeroStage.Origin);
        stage.Run(1f);
        Assert.Contains("eject", stage.Casts);
        Assert.InRange(Vector3.Distance(stage.Hero.Position, BotHeroStage.Origin), 0f, before - 5f);

        stage.Run(8f);
        Assert.Equal((ShippedHeroes.Grizzik, stage.Home), (stage.Hero.Definition, stage.Hero.Inside));
    }

    [Fact]
    public void WithoutScrapAtHomeHeGoesForAPileNearTheBase()
    {
        BotHeroStage stage = Grizzik();
        TestMatches.SetGoods(stage.Match, SideId.Cyan, ShippedGoods.Of(wood: 100, ore: 100, crystal: 50)); // Else its last push begins.
        TestHeroes.MustCast(stage.Match, stage.Hero.Id, AbilitySlot.SecondCombat, stage.Hero.Position + new Vector3(2f, 0f, 0f));
        stage.Run(2f);
        Assert.Equal(ShippedHeroes.GrizzikOnFoot, stage.Hero.Definition);

        // Further off than Scrap rolls to him by itself.
        stage.Match.AddPile(ShippedGoods.Scrap, stage.Hero.Position + new Vector3(10.5f, 0f, 0f), ShippedDefinitions.Effect<LeaveBody>(ShippedHeroes.Grizzik).RebuildGoods, 120f);
        stage.Run(6f);

        Assert.Equal(ShippedHeroes.Grizzik, stage.Hero.Definition);
    }

    [Fact]
    public void HeGivesHisWalkerForACrowdOnceItsArmourIsGone()
    {
        BotHeroStage stage = Grizzik();
        stage.Match.AddPile(ShippedGoods.Scrap, stage.Hero.Position, 50, 120f);
        TestHeroes.RunSeconds(stage.Match, 0.1f);
        for (int i = 0; i < 3; i++)
        {
            stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(2f, 0f, i - 1f));
        }

        stage.Run(0.5f);
        Assert.DoesNotContain("eject", stage.Casts);

        BotHeroStage bare = Grizzik();
        for (int i = 0; i < 3; i++)
        {
            bare.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(2f, 0f, i - 1f));
        }

        bare.Run(0.5f);
        Assert.Contains("eject", bare.Casts);
    }

    [Fact]
    public void HeKicksCranksWhereTwoBuildingsAreBusyAndGoesThereForIt()
    {
        BotHeroStage stage = Grizzik();
        TestMatches.SetGoods(stage.Match, SideId.Cyan, []);
        EntityId first = stage.Match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.Hovel, new Vector3(-10f, 0f, -14f));
        stage.Run(3f);
        Assert.DoesNotContain("kick_it", stage.Casts);

        EntityId second = stage.Match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.Hovel, new Vector3(-6f, 0f, -18f));
        stage.Run(6f);

        Assert.Contains("kick_it", stage.Casts);
        Assert.True(stage.Match.GetBuilding(first).RunsCranked);
        Assert.True(stage.Match.GetBuilding(second).RunsCranked);
    }

    private static BotHeroStage Grizzik() => new(ShippedSnaggletooths.Id, ShippedHeroes.WalkerShed);
}
