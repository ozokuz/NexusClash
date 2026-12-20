using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// The late-game assault stage (<see cref="StageScenarios.LateGameAssault"/>): a Bot's army breaks
/// into full bases and destroys their HQs, Defeating Side after Side until one stands and its Team
/// wins; losing the last HQs together is a Draw.
/// </summary>
public sealed class LateGameAssaultStageTests
{
    // Caps, not run lengths: each run stops once the match ends.
    private const float MaxSeconds = 180f;
    private const float FreeForAllMaxSeconds = 480f;

    [Fact]
    public void TheBotDestroysTheEnemyHqAndItsTeamWins()
    {
        StagedMatch staged = StageScenarios.LateGameAssault().Build();
        Match match = staged.Match;
        List<SideDefeated> defeats = new();

        staged.RunUntil(() => match.Outcome.IsOver, MaxSeconds, result => defeats.AddRange(result.Events.OfType<SideDefeated>()));

        Assert.True(match.Outcome.IsOver, $"Cyan's Bot destroyed no HQ within {MaxSeconds} s.");
        Assert.False(match.Outcome.IsDraw);
        Assert.Equal(MatchEndReason.HqDestroyed, match.Outcome.EndReason);
        Assert.Equal(MatchFormats.TeamOf(MatchFormat.OneVsOne, SideId.Cyan), match.Outcome.WinningTeam);
        SideDefeated defeat = Assert.Single(defeats);
        Assert.Equal(SideId.Orange, defeat.Side);
        Assert.False(match.IsDefeated(SideId.Cyan));
    }

    [Fact]
    public void InAFreeForAllTheBotDefeatsSideAfterSideUntilOnlyItStands()
    {
        StagedMatch staged = StageScenarios.LateGameAssault(MatchFormat.FreeForAllFour).Build();
        Match match = staged.Match;

        staged.RunUntil(() => match.Outcome.IsOver, FreeForAllMaxSeconds);

        Assert.True(match.Outcome.IsOver, $"Cyan's Bot had not won the free-for-all after {FreeForAllMaxSeconds} s.");
        Assert.False(match.Outcome.IsDraw);
        SideId[] standing = [.. MatchFormats.Sides(MatchFormat.FreeForAllFour).Where(side => !match.IsDefeated(side))];
        Assert.Equal([SideId.Cyan], standing);
        Assert.Equal(MatchFormats.TeamOf(MatchFormat.FreeForAllFour, SideId.Cyan), match.Outcome.WinningTeam);
        // One Side falls at a time, so each has its own placing.
        Assert.Equal(3, match.Outcome.DefeatGroups.Count);
        Assert.True(TestMatches.FinishedHqsOf(match, SideId.Cyan) > 0);
    }

    [Fact]
    public void LosingTheLastHqsInOneTickIsADraw()
    {
        StagedMatch staged = StageScenarios.LateGameAssault()
            .WithoutFogOfWar()
            .WithDefinitions(TestDamage.WithAttackers(ShippedDefinitions.Create()))
            .Build();
        Match match = staged.Match;
        staged.RunFor(2f);

        foreach (SideId side in MatchFormats.Sides(MatchFormat.OneVsOne))
        {
            TestDamage.QueueDestroy(match, match.StartingHqOf(side));
        }

        staged.Step();

        Assert.True(match.Outcome.IsOver);
        Assert.True(match.Outcome.IsDraw);
        Assert.Null(match.Outcome.WinningTeam);
        Assert.Equal(MatchFormats.Sides(MatchFormat.OneVsOne), Assert.Single(match.Outcome.DefeatGroups));
    }
}
