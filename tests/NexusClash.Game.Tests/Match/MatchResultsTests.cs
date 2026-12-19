using GdUnit4;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Victory;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>The one match outcome reads as Victory, Defeat, Draw or Spectated depending on the viewer's Seat.</summary>
[TestSuite]
public sealed class MatchResultsTests
{
    private static MatchOutcome Won(TeamId? winner) =>
        new(true, winner, winner == null, MatchEndReason.HqDestroyed, [[SideId.Orange]], 120);

    [TestCase]
    public void EachSeatSeesItsOwnTeamsResult()
    {
        MatchOutcome cyanWon = Won(MatchFormats.TeamOf(MatchFormat.TwoVsTwo, SideId.Cyan));

        AssertThat(MatchResults.For(cyanWon, SideId.Cyan, MatchFormat.TwoVsTwo)).IsEqual(MatchResult.Victory);
        AssertThat(MatchResults.For(cyanWon, SideId.Orange, MatchFormat.TwoVsTwo)).IsEqual(MatchResult.Victory);
        AssertThat(MatchResults.For(cyanWon, SideId.Lime, MatchFormat.TwoVsTwo)).IsEqual(MatchResult.Defeat);
    }

    [TestCase]
    public void ASpectatorSeesSpectatedAndEveryoneSeesADraw()
    {
        MatchOutcome cyanWon = Won(MatchFormats.TeamOf(MatchFormat.OneVsOne, SideId.Cyan));
        MatchOutcome draw = Won(null);

        AssertThat(MatchResults.For(cyanWon, null, MatchFormat.OneVsOne)).IsEqual(MatchResult.Spectated);
        AssertThat(MatchResults.For(draw, null, MatchFormat.OneVsOne)).IsEqual(MatchResult.Draw);
        AssertThat(MatchResults.For(draw, SideId.Cyan, MatchFormat.OneVsOne)).IsEqual(MatchResult.Draw);
    }

    [TestCase]
    public void NothingShowsBeforeTheEnd()
    {
        AssertThat(MatchResults.For(MatchOutcome.Ongoing, SideId.Cyan, MatchFormat.OneVsOne)).IsEqual(MatchResult.None);
    }
}
