using NexusClash.Simulation.Matches;
using Xunit;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>Each Format's Sides and Teams: allies are the Sides on the same Team, every other Side an enemy.</summary>
public sealed class MatchFormatsTests
{
    [Fact]
    public void InTwoVsTwoAlliesAreTheSidesOnTheSameTeam()
    {
        Assert.Equal([SideId.Cyan, SideId.Orange, SideId.Lime, SideId.Magenta], MatchFormats.Sides(MatchFormat.TwoVsTwo));
        Assert.True(MatchFormats.AreAllies(MatchFormat.TwoVsTwo, SideId.Cyan, SideId.Orange));
        Assert.False(MatchFormats.AreAllies(MatchFormat.TwoVsTwo, SideId.Cyan, SideId.Lime));
        Assert.Equal([SideId.Cyan, SideId.Orange], MatchFormats.EnemiesOf(MatchFormat.TwoVsTwo, SideId.Magenta));
    }

    [Fact]
    public void InAFreeForAllEveryOtherSideIsAnEnemy()
    {
        Assert.Equal([SideId.Orange, SideId.Lime, SideId.Magenta], MatchFormats.EnemiesOf(MatchFormat.FreeForAllFour, SideId.Cyan));
        Assert.Equal([SideId.Cyan, SideId.Orange], MatchFormats.EnemiesOf(MatchFormat.FreeForAllThree, SideId.Lime));
        Assert.False(MatchFormats.AreAllies(MatchFormat.FreeForAllFour, SideId.Cyan, SideId.Orange));
    }
}
