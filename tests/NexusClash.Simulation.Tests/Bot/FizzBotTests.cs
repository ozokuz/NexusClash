using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>When the Bot casts what Auntie Fizz can.</summary>
public sealed class FizzBotTests
{
    [Fact]
    public void ABombGoesOnTheEnemyWithOthersBesideIt()
    {
        BotHeroStage stage = Fizz();
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(6f, 0f, -4f));
        EntityId amongOthers = stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(6f, 0f, 3f));
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(6f, 0f, 4.5f));
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(6f, 0f, 1.5f));

        stage.Run(0.5f);

        Assert.Contains("sticky_bomb", stage.Casts);
        Assert.Contains(stage.Match.AbilityAreas, area => area.Carrier == amongOthers);
    }

    [Fact]
    public void NoBombIsWastedOnAWorker()
    {
        BotHeroStage stage = Fizz();
        stage.Spawn(SideId.Orange, ShippedSnaggletooths.Worker, new Vector3(5f, 0f, 0f));

        stage.Run(0.5f);

        Assert.Empty(stage.Casts);
    }

    [Fact]
    public void ABarrelIsForACrowdOrADefenceBuildingWithNothingInTheWay()
    {
        BotHeroStage stage = Fizz();
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(9f, 0f, 0f));
        stage.Run(0.5f);
        Assert.DoesNotContain("fire_in_the_hole", stage.Casts);

        BotHeroStage crowded = Fizz();
        Crowd(crowded);
        crowded.Run(0.5f);
        Assert.Contains("fire_in_the_hole", crowded.Casts);

        BotHeroStage walled = Fizz();
        walled.Match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.Hovel, BotHeroStage.Origin + new Vector3(4f, 0f, 0f));
        Crowd(walled);
        walled.Run(0.5f);
        Assert.DoesNotContain("fire_in_the_hole", walled.Casts);

        BotHeroStage besieged = Fizz();
        besieged.Match.AddBuilding(SideId.Orange, TestMatches.Turret, besieged.Hero.Position + new Vector3(8f, 0f, 1f));
        besieged.Run(0.5f);
        Assert.Contains("fire_in_the_hole", besieged.Casts);
    }

    [Fact]
    public void SheGoesToAnEnemySiteNearbyAndStripsItUntilAnEnemyComes()
    {
        BotHeroStage stage = Fizz();
        EntityId id = stage.Match.AddBuilding(SideId.Orange, ShippedSnaggletooths.ScrapWorkshop, stage.Hero.Position + new Vector3(9f, 0f, 0f), underConstruction: true);
        BuildingState site = stage.Match.GetBuilding(id);

        stage.Run(6f);

        Assert.Equal("finders_keepers", Assert.Single(stage.Casts));
        Assert.True(stage.Hero.Hero!.IsStripping);
        Assert.InRange(site.Hp, 1, (int)(site.MaxHp * 0.9f));

        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, stage.Hero.Position - BotHeroStage.Origin + new Vector3(0f, 0f, 6f));
        stage.Run(1f);
        Assert.False(stage.Hero.Hero!.IsStripping);
    }

    [Fact]
    public void SheLeavesASiteAloneWhileEnemiesAreNear()
    {
        BotHeroStage stage = Fizz();
        stage.Match.AddBuilding(SideId.Orange, ShippedSnaggletooths.Hovel, stage.Hero.Position + new Vector3(4f, 0f, 0f), underConstruction: true);
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(-8f, 0f, 0f));

        stage.Run(0.5f);

        Assert.DoesNotContain("finders_keepers", stage.Casts);
    }

    private static void Crowd(BotHeroStage stage)
    {
        for (int i = 0; i < 3; i++)
        {
            stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(9f, 0f, i - 1f));
        }
    }

    private static BotHeroStage Fizz() => new(ShippedSnaggletooths.Id, ShippedHeroes.BangHut);
}
