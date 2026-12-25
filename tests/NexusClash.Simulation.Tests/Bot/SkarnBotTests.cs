using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>When the Bot casts what Skarn One-Drum can.</summary>
public sealed class SkarnBotTests
{
    private static BotHeroStage Skarn() => new(ShippedGorrakai.Id, ShippedHeroes.GreatDrum);

    [Fact]
    public void HeDrumsWhileEnoughOrcsNearHimStrikeAndThenFightsHimself()
    {
        BotHeroStage stage = Skarn();
        EntityId building = stage.Match.AddBuilding(SideId.Orange, ShippedGorrakai.BoulderTower, BotHeroStage.Origin + new Vector3(6f, 0f, 0f));
        EntityId[] band = [.. Enumerable.Range(0, 2).Select(i => stage.Spawn(SideId.Cyan, ShippedGorrakai.Cleaver, new Vector3(4f, 0f, i)))];
        stage.Run(2f);
        Assert.DoesNotContain("war_beat", stage.Casts);

        stage.Spawn(SideId.Cyan, ShippedGorrakai.Cleaver, new Vector3(4f, 0f, -1f));
        stage.Run(1.5f);
        Assert.Contains("war_beat", stage.Casts);
        Assert.True(stage.Hero.Hero!.IsDrumming);

        TestDamage.Destroy(stage.Match, building);
        stage.Run(3f);
        Assert.False(stage.Hero.Hero!.IsDrumming);
        Assert.Equal(2, band.Count(unit => stage.Match.TryGetUnit(unit, out _)));
    }

    [Theory]
    [InlineData("cleaver", 3, true)]
    [InlineData("cleaver", 2, false)]
    [InlineData("combat_robot", 3, false)]
    [InlineData("foreman_01", 1, true)]
    public void HeDrivesOffAMeleeClusterOrAHeroButNotShooters(string enemy, int count, bool casts)
    {
        BotHeroStage stage = Skarn();
        for (int i = 0; i < count; i++)
        {
            stage.Spawn(SideId.Orange, new DefinitionId(enemy), new Vector3(3f, 0f, i - 1f));
        }

        stage.Run(0.5f);

        Assert.Equal(casts, stage.Casts.Contains("break_the_beat"));
    }

    [Fact]
    public void HeCallsFarFightersWhenTheHqIsThreatened()
    {
        BotHeroStage stage = Skarn();
        stage.Spawn(SideId.Cyan, ShippedGorrakai.Cleaver, new Vector3(30f, 0f, 0f));
        stage.Spawn(SideId.Cyan, ShippedGorrakai.Cleaver, new Vector3(30f, 0f, 2f));
        stage.Run(0.5f);
        Assert.DoesNotContain("sound_the_moot", stage.Casts);

        stage.Spawn(SideId.Orange, ShippedGorrakai.Cleaver, new Vector3(6f, 0f, 0f));
        stage.Run(0.5f);

        Assert.Contains("sound_the_moot", stage.Casts);
    }
}
