using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Hoards;

/// <summary>What the Side itself, an ally, an enemy and a Spectator see of a Side's Hoard, on the Host and over LAN.</summary>
public sealed class HoardViewTests
{
    // In 2v2 Cyan and Orange are one Team; Lime and Magenta the other.
    private static readonly Viewer _enemy = Viewer.Of(SideId.Lime);

    /// <summary>Cyan as <paramref name="viewer"/> sees it; a Guest gets just the same.</summary>
    private static SideView See(Match match, Viewer viewer)
    {
        MatchView view = Observer.Observe(match, viewer);
        Assert.Equal(view with { Fog = null }, MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View);
        Assert.All(view.Sides.Where(side => side.Side != SideId.Cyan), side => Assert.Empty(side.RuleStates));
        return view.SideOf(SideId.Cyan)!;
    }

    private static Match NewMatch(int wood)
    {
        Match match = TestHoarders.OnFlatGround(MatchFormat.TwoVsTwo, fogOfWar: true);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: wood));
        TestMatches.RunTicks(match, 1);
        return match;
    }

    [Fact]
    public void EveryoneSeesTheLevelButOnlyTheSideAndSpectatorsWhatIsInIt()
    {
        Match match = NewMatch(wood: 95);
        RuleMeasure level = new(HoardStatus.Level, 2, 6);

        foreach (Viewer viewer in new[] { Viewer.Of(SideId.Cyan), Viewer.Spectator })
        {
            Assert.Equal([level, new RuleMeasure(HoardStatus.Stored, 95, 120)], Assert.Single(See(match, viewer).RuleStates).Measures);
        }

        foreach (Viewer viewer in new[] { Viewer.Of(SideId.Orange), _enemy })
        {
            SideView side = See(match, viewer);
            Assert.Null(side.Goods);
            Assert.Equal([level], Assert.Single(side.RuleStates).Measures);
        }
    }

    [Fact]
    public void AtTheHighestLevelThereIsNoNextOne()
    {
        Match match = NewMatch(wood: 300);

        Assert.Equal(
            [new RuleMeasure(HoardStatus.Level, 6, 6), new RuleMeasure(HoardStatus.Stored, 300, 240)],
            Assert.Single(See(match, Viewer.Of(SideId.Cyan)).RuleStates).Measures);
    }

    [Fact]
    public void AnEnemyLearnsWhereItIsShownOnceItHasFoundTheHq()
    {
        Match match = NewMatch(wood: 95);
        EntityId hq = match.StartingHqOf(SideId.Cyan);
        Assert.Equal(hq, See(match, Viewer.Of(SideId.Cyan)).RuleStates[0].ShownAt);
        Assert.Equal(hq, See(match, Viewer.Of(SideId.Orange)).RuleStates[0].ShownAt);
        Assert.Equal(EntityId.None, See(match, _enemy).RuleStates[0].ShownAt);

        match.SpawnUnit(SideId.Lime, TestMatches.Runner, new Vector3(-10f, 0f, 0f));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(hq, See(match, _enemy).RuleStates[0].ShownAt);
    }
}
