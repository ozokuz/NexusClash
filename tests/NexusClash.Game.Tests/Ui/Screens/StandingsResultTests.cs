using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens;

/// <summary>
/// The results screen with several Sides: 1v1 and 2v2 show the winning Team with its Sides, FFA
/// shows placings by order of defeat, and a Draw says so.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class StandingsResultTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
    }

    private NavSceneRoot StartMatch(MatchFormat format, MatchSeats seats)
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Format = format, Seats = seats });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        SceneRoutes.SceneChanger = _ => { };
        return nav;
    }

    private static void DestroyHq(MatchController match, SideId side)
    {
        Building hq = match.GetHq(side)!;
        MatchStaging.Destroy(hq);
    }

    [TestCase]
    public void OneVsOneVictoryNamesTheWinningSide()
    {
        NavSceneRoot nav = StartMatch(MatchFormat.OneVsOne, MatchSeats.HostVsBot);

        DestroyHq(nav.MatchController, SideId.Orange);

        AssertThat(nav.MatchFlow!.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
        AssertThat(nav.MatchFlow.VictoryScreen.StandingsText.Text).IsEqual("Cyan wins");
    }

    [TestCase]
    public void TwoVsTwoShowsTheWinningTeamWithItsSides()
    {
        NavSceneRoot nav = StartMatch(MatchFormat.TwoVsTwo, MatchSeats.DefaultFor(MatchFormat.TwoVsTwo));
        MatchController match = nav.MatchController;

        match.Surrender(SideId.Orange);
        DestroyHq(match, SideId.Cyan);

        AssertThat(nav.MatchFlow!.CurrentScreen).IsEqual(MatchFlowScreen.Defeat);
        AssertThat(nav.MatchFlow.DefeatScreen.StandingsText.Text).IsEqual("Lime + Magenta win");
    }

    [TestCase]
    public void FreeForAllShowsPlacingsByOrderOfDefeat()
    {
        NavSceneRoot nav = StartMatch(MatchFormat.FreeForAllFour, MatchSeats.DefaultFor(MatchFormat.FreeForAllFour));
        MatchController match = nav.MatchController;

        DestroyHq(match, SideId.Lime);
        DestroyHq(match, SideId.Orange);
        DestroyHq(match, SideId.Magenta);

        AssertThat(nav.MatchFlow!.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
        AssertThat(nav.MatchFlow.VictoryScreen.StandingsText.Text)
            .IsEqual("1st  Cyan\n2nd  Magenta\n3rd  Orange\n4th  Lime");
    }

    [TestCase]
    public void ASpectatorOfAFreeForAllSeesTheWinnerAndPlacings()
    {
        NavSceneRoot nav = StartMatch(MatchFormat.FreeForAllThree,
            MatchSeats.Of(SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot));
        MatchController match = nav.MatchController;

        DestroyHq(match, SideId.Cyan);
        DestroyHq(match, SideId.Lime);

        AssertThat(nav.MatchFlow!.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
        AssertThat(nav.MatchFlow.VictoryScreen.Heading.Text).IsEqual("Orange wins");
        AssertThat(nav.MatchFlow.VictoryScreen.StandingsText.Text).IsEqual("1st  Orange\n2nd  Lime\n3rd  Cyan");
    }

    [TestCase]
    public void ADrawIsShownAsADraw()
    {
        NavSceneRoot nav = StartMatch(MatchFormat.FreeForAllThree, MatchSeats.DefaultFor(MatchFormat.FreeForAllThree));
        MatchController match = nav.MatchController;
        match.Surrender(SideId.Cyan);

        // Both HQs fall in the same tick, so their Sides fall together.
        MatchStaging.Destroy(match.GetHq(SideId.Orange)!, match.GetHq(SideId.Lime)!);

        AssertThat(match.Result).IsEqual(MatchResult.Draw);
        AssertThat(nav.MatchFlow!.CurrentScreen).IsEqual(MatchFlowScreen.Defeat);
        AssertThat(nav.MatchFlow.DefeatScreen.Heading.Text).IsEqual("Draw");
        AssertThat(nav.MatchFlow.DefeatScreen.StandingsText.Text).IsEqual("1st  Orange, Lime\n3rd  Cyan");
    }
}
