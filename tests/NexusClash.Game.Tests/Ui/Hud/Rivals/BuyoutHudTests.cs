using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Rivals;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Rivals;

/// <summary>Everybody is told of a Final Call and can stop it, and the buyer picks which of its Sides to give Orders for. The result screen lists who bought whom.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class BuyoutHudTests
{
    private BuyoutRules? _rules;
    private Node3D? _host;

    [BeforeTest]
    public void SetUp() => _rules = new BuyoutRules();

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
        _rules?.Dispose();
    }

    [TestCase]
    public void APlayerStopsAFinalCallFromTheRivalsPanel()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        BuyoutRules.StartFinalCall(match, SideId.Orange, SideId.Cyan);
        Redraw(nav);

        AssertThat(nav.Hud!.BuyoutNotice.Text).IsEqual("Final Call: Orange buys you in 0:03. Take a Share from it to stop it");
        AssertThat(nav.Hud.FinalCallClocks.Shown.Single().Text).IsEqual("0:03\nOrange buys you");
        RivalRow own = nav.Hud.Rivals.Rows[0];
        AssertThat(own.CallText).IsEqual("0:03  Orange buys you");

        own.TakeShareButton.InvokeClick();
        match.RunTicks(1);
        Redraw(nav);

        AssertThat(match.Simulation!.FinalCalls.Count).IsEqual(0);
        AssertThat(nav.Hud.BuyoutNotice.Text).IsEqual("The Final Call on you stopped");
        AssertThat(nav.Hud.FinalCallClocks.Shown.Any()).IsFalse();
        AssertThat(own.CallText).IsEmpty();
    }

    [TestCase]
    public void ABuyerGivesOrdersForItsBranchAndTheResultListsTheBuyouts()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        BuyoutRules.BuyOut(match, SideId.Cyan, SideId.Orange);
        Redraw(nav);
        RivalRow own = nav.Hud!.Rivals.Rows[0];
        AssertThat(nav.Hud.Rivals.Rows.Count).IsEqual(2);
        AssertThat(own.BranchesText).StartsWith("Owns Orange since 0:0");
        AssertThat(own.PlayAsButtons.Select(button => button.Text).ToArray()).IsEqual(new[] { "Cyan", "Orange" });

        own.PlayAsButtons[1].InvokeClick();
        AssertThat(match.LocalSide).IsEqual(SideId.Orange);
        AssertThat(nav.Hud.BuildBar.Panel.Visible).IsFalse();
        DefinitionId good = match.LastView!.Market!.Goods.OrderBy(each => each.Price.Hundredths).First().Good;
        int before = match.GoodsOf(SideId.Orange)[good];
        nav.Hud.Market.Pick(good);
        nav.Hud.Market.GoodPanel.BuyFewButton.InvokeClick();
        match.RunTicks(1);
        AssertThat(match.GoodsOf(SideId.Orange)[good]).IsEqual(before + 1);

        // A Surrender and the trade in Shares are the player's own, whichever Side they play.
        AssertThat(match.ControlledSeat).IsEqual(SideId.Cyan);
        BuyoutRules.BuyOut(match, SideId.Cyan, SideId.Lime);

        AssertThat(nav.MatchFlow!.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
        AssertThat(nav.MatchFlow.VictoryScreen.ReasonText.Text).IsEqual("All rivals bought out");
        string[] lines = nav.MatchFlow.VictoryScreen.BuyoutsText.Text.Split('\n');
        AssertThat(lines.Length).IsEqual(2);
        AssertThat(lines[0]).EndsWith("Cyan bought Orange");
        AssertThat(lines[1]).EndsWith("Cyan bought Lime");
    }

    [TestCase]
    public void AnOwnerBoughtOutWatchesAsASpectator()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        BuyoutRules.BuyOut(match, SideId.Cyan, SideId.Orange);
        match.PlayAs(SideId.Orange);
        match.RunTicks(1);
        for (int i = 0; i < 6; i++)
        {
            SideId? holder = i < 3 ? SideId.Cyan : null;
            match.Submit(SideId.Lime, MatchOrder.BuyShare(SideId.Lime, SideId.Cyan, holder, Credits.Of(100)));
        }

        match.RunTicks((BuyoutRules.FinalCallSeconds * TickRate.TicksPerSecond) + 1);

        AssertThat(match.IsSpectating).IsTrue();
        AssertThat(match.LastView!.Viewer.Side).IsNull();
        AssertThat(match.OwnerOf(SideId.Orange)).IsEqual(SideId.Lime);
    }

    private NavSceneRoot Start()
    {
        SceneRoutes.UseMatchSettings(BuyoutRules.FreeForAll(SeatOccupant.Host, SeatOccupant.Bot, SeatOccupant.Bot));
        SceneRoutes.SceneChanger = _ => { };
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        nav.MatchController.RunTicks(1);
        return nav;
    }

    private static void Redraw(NavSceneRoot nav)
    {
        nav.Hud!.Rivals.Refresh();
        nav.Hud.FinalCallClocks._Process(0);
    }
}
