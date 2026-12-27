using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Rivals;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Rivals;

/// <summary>The rivals panel shows every Side's Worth and Debt, and what the own Worth is made of.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class RivalsPanelTests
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

    [TestCase]
    public void TheOwnWorthOpensIntoItsLinesAndARivalsDoesNot()
    {
        NavSceneRoot nav = Start(new DefinitionId("short_economy"));
        MatchController match = nav.MatchController;
        RivalRow own = nav.Hud!.Rivals.Rows[0];
        RivalRow rival = nav.Hud.Rivals.Rows[1];
        AssertThat(nav.Hud.Panels.Open(HudPanelTable.Rivals)).IsTrue();
        AssertThat(nav.Hud.Rivals.Panel.Visible).IsTrue();
        AssertThat(own.NameText).IsEqual("Cyan (you)");

        own.Head.EmitSignal(BaseButton.SignalName.Pressed);
        WorthBreakdown parts = match.Simulation!.WorthOf(match.LocalSide)!.Value;
        AssertThat(own.IsOpen).IsTrue();
        AssertThat(own.WorthText).IsEqual(parts.Worth.Whole.ToString());
        AssertThat(own.StockpileText).IsEqual(parts.Stockpile.Whole.ToString());

        rival.Head.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(rival.IsOpen).IsFalse();
        AssertThat(rival.WorthText).IsEqual(match.Simulation.WorthOf(SideId.Orange)!.Value.Worth.Whole.ToString());
    }

    [TestCase]
    public void TheMarketSellsOnDebtAndTheHudShowsIt()
    {
        NavSceneRoot nav = Start(new DefinitionId("short_economy"));
        MatchController match = nav.MatchController;
        MarketGoodView dearest = match.LastView!.Market!.Goods.OrderByDescending(good => good.Price.Hundredths).First();
        nav.Hud!.Market.Pick(dearest.Good);
        for (int bought = 0; bought < 100 && match.Simulation!.BooksOf(match.LocalSide)!.Debt == default; bought++)
        {
            AssertThat(nav.Hud.Market.GoodPanel.BuyFewButton.Interactable).IsTrue();
            nav.Hud.Market.GoodPanel.BuyFewButton.InvokeClick();
            Play(nav, 1);
        }

        Play(nav, TickRate.TicksPerSecond);

        AssertThat(nav.Hud.StockpileBar.CreditsText).StartsWith("Debt ");
        AssertThat(nav.Hud.Rivals.Rows[0].DebtText).IsEqual(match.Simulation!.BooksOf(match.LocalSide)!.Debt.Whole.ToString());
        AssertThat(nav.Hud.Rivals.Rows[1].DebtText).IsEqual("-");
    }

    [TestCase]
    public void AClickOnABoxBuysAShareAndARightClickSellsItAgain()
    {
        NavSceneRoot nav = Start(new DefinitionId("short_economy"));
        MatchController match = nav.MatchController;
        SideShares shares = match.Simulation!.SharesOf(SideId.Orange)!;
        ShareLine line = nav.Hud!.Rivals.Rows[1].Shares;
        AssertThat(line.TooltipOf(null).Body).Contains(CreditsText.Exact(match.Simulation.SharePricesOf(SideId.Orange)!.Value.Open));

        line.Boxes[^1].EmitSignal(BaseButton.SignalName.Pressed);
        Play(nav, 1);
        AssertThat(shares.HeldBy(match.LocalSide)).IsEqual(1);
        ShareBox own = line.Boxes.Single(box => box.Holder == match.LocalSide);
        AssertThat(line.WaitText).StartsWith("Wait ");
        AssertThat(line.TooltipOf(SideId.Orange).Body).Contains("Held by Orange. Taking it costs " + CreditsText.Exact(match.Simulation.SharePricesOf(SideId.Orange)!.Value.Held));

        // A left click on one's own Share does nothing.
        own.EmitSignal(BaseButton.SignalName.Pressed);
        Play(nav, 1);
        AssertThat(shares.HeldBy(match.LocalSide)).IsEqual(1);

        own._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true });
        Play(nav, 1);
        AssertThat(shares.HeldBy(match.LocalSide)).IsEqual(0);
        AssertThat(line.Boxes.Count(box => box.Holder == null)).IsEqual(shares.Open);
    }

    [TestCase]
    public void ThereIsNoPanelInAModeWithoutWorth() => AssertThat(Start(null).Hud!.Panels.Open(HudPanelTable.Rivals)).IsFalse();

    private NavSceneRoot Start(DefinitionId? mode)
    {
        MatchSettings settings = MatchSettings.Default with { MapSeed = 4242, Seats = MatchSeats.HostVsBot };
        SceneRoutes.UseMatchSettings(mode is DefinitionId named ? PresetLibrary.BuiltIn.ApplyMode(settings, named) : settings);
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        Play(nav, 1);
        return nav;
    }

    private static void Play(NavSceneRoot nav, int ticks)
    {
        nav.MatchController.RunTicks(ticks);
        nav.Hud!.Market.Refresh();
        nav.Hud.Rivals.Refresh();
        nav.Hud.StockpileBar.Refresh();
    }
}
