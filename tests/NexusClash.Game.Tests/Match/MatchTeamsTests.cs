using GdUnit4;
using NexusClash.Simulation;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// Seam tests for how each Format forms Teams: in 2v2 Seats 1+2 and Seats 3+4 are the Teams, and in
/// 1v1 and FFA every Side is its own Team. "Enemy" means "on another Team".
/// </summary>
[TestSuite]
public sealed class MatchTeamsTests
{
    [TestCase]
    public void EachFormatHasOneSidePerSeatInSeatOrder()
    {
        AssertThat(MatchFormats.Sides(MatchFormat.OneVsOne)).ContainsExactly(SideId.Cyan, SideId.Orange);
        AssertThat(MatchFormats.Sides(MatchFormat.TwoVsTwo)).ContainsExactly(SideId.Cyan, SideId.Orange, SideId.Lime, SideId.Magenta);
        AssertThat(MatchFormats.Sides(MatchFormat.FreeForAllThree)).ContainsExactly(SideId.Cyan, SideId.Orange, SideId.Lime);
        AssertThat(MatchFormats.Sides(MatchFormat.FreeForAllFour)).ContainsExactly(SideId.Cyan, SideId.Orange, SideId.Lime, SideId.Magenta);
    }

    [TestCase]
    public void InTwoVsTwoTheFirstTwoSeatsAndTheLastTwoSeatsAreTheTeams()
    {
        MatchFormat format = MatchFormat.TwoVsTwo;

        AssertThat(MatchFormats.AreAllies(format, SideId.Cyan, SideId.Orange)).IsTrue();
        AssertThat(MatchFormats.AreAllies(format, SideId.Lime, SideId.Magenta)).IsTrue();
        AssertThat(MatchFormats.AreAllies(format, SideId.Cyan, SideId.Lime)).IsFalse();
        AssertThat(MatchFormats.AreAllies(format, SideId.Orange, SideId.Magenta)).IsFalse();
        AssertThat(MatchFormats.TeamOf(format, SideId.Cyan)).IsEqual(MatchFormats.TeamOf(format, SideId.Orange));
        AssertThat(MatchFormats.TeamOf(format, SideId.Cyan)).IsNotEqual(MatchFormats.TeamOf(format, SideId.Magenta));
    }

    [TestCase]
    public void InOneVsOneAndFreeForAllEverySideIsItsOwnTeam()
    {
        foreach (MatchFormat format in new[] { MatchFormat.OneVsOne, MatchFormat.FreeForAllThree, MatchFormat.FreeForAllFour })
        {
            foreach (SideId a in MatchFormats.Sides(format))
            {
                foreach (SideId b in MatchFormats.Sides(format))
                {
                    AssertThat(MatchFormats.AreAllies(format, a, b)).IsEqual(a == b);
                }
            }
        }
    }

    [TestCase]
    public void ASidesEnemiesAreTheSidesOnOtherTeams()
    {
        AssertThat(MatchFormats.EnemiesOf(MatchFormat.TwoVsTwo, SideId.Orange)).ContainsExactly(SideId.Lime, SideId.Magenta);
        AssertThat(MatchFormats.EnemiesOf(MatchFormat.FreeForAllThree, SideId.Lime)).ContainsExactly(SideId.Cyan, SideId.Orange);
        AssertThat(MatchFormats.EnemiesOf(MatchFormat.OneVsOne, SideId.Cyan)).ContainsExactly(SideId.Orange);
    }
}
