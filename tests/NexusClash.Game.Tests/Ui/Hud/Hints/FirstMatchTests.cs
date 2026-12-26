using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Hints;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Hints;

/// <summary>What a first match of Short Economy tells the player, and what they hear of it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class FirstMatchTests
{
    private static readonly DefinitionId _warehouse = new("warehouse");

    private BuyoutRules? _rules;
    private IDisposable? _settings;
    private Node3D? _host;

    [BeforeTest]
    public void SetUp()
    {
        _rules = new BuyoutRules();
        _settings = UiTestHelper.UseIsolatedSettings("user://first_match_test.cfg");
    }

    [AfterTest]
    public void TearDown()
    {
        EndMatch();
        TestSceneRoutes.Reset();
        _settings?.Dispose();
        _rules?.Dispose();
    }

    [TestCase]
    public void EachHintComesAtItsMomentAndNeverAgain()
    {
        AssertThat(string.Join(", ", PlayThroughTheMoments())).IsEqual("Your first Claim, Your first sale, Your first Charter, The first Final Call");
        EndMatch();

        // The next match, after a restart of the game.
        GameSettings.From(null)!.Reload();
        AssertThat(PlayThroughTheMoments().Any(title => title.Length > 0)).IsFalse();
    }

    /// <summary>Of a Scheme that is still to be found the player hears nothing, as a hint would give it away.</summary>
    [TestCase]
    public void TheFirstTellAuctionAndForecastAreExplainedButNoHiddenScheme()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        FirstMatchHints hints = nav.Hud!.Hints;
        DefinitionId strike = new("strike");
        DefinitionId books = new("leaked_books");
        EntityId factory = match.Simulation!.AddBuilding(SideId.Cyan, BuildingIds.RobotFactory, match.PlayerHq!.GlobalPosition.ToNumerics() + new System.Numerics.Vector3(9f, 0f, 0f));
        match.RunTicks(1);
        hints.CloseButton.InvokeClick(); // The factory took a Claim.
        match.Simulation.GiveScheme(SideId.Orange, books);
        match.Simulation.GiveScheme(SideId.Orange, strike);

        match.Submit(MatchOrder.PlaySchemeOnSide(SideId.Orange, books, SideId.Cyan));
        match.RunTicks(2);
        AssertThat(match.LastView!.Tells.Count).IsEqual(1);
        AssertThat(hints.Title).IsEmpty();

        MatchStaging.SpawnUnit(match, SideId.Orange, UnitIds.Worker, match.PlayerHq.GlobalPosition + new Vector3(13f, 0f, 0f));
        match.RunTicks(1);
        match.Submit(MatchOrder.PlayScheme(SideId.Orange, strike, factory));
        match.RunTicks(2);
        AssertThat(hints.Title).IsEqual("The first Tell");
        hints.CloseButton.InvokeClick();

        HashSet<string> later = [];
        for (int second = 0; second < 700 && later.Count < 2; second++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
            if (hints.IsVisible)
            {
                later.Add(hints.Title);
                hints.CloseButton.InvokeClick();
            }
        }

        AssertThat(later).ContainsExactlyInAnyOrder("The first auction", "The first forecast");
    }

    [TestCase]
    public void ASaleByHandIsHeardAndOneByALineIsNot()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        List<AudioCue> heard = Listen(match);
        DefinitionId good = GoodInStock(match);

        match.Submit(MatchOrder.SetSellLine(SideId.Cyan, good, 0, default));
        int stock = match.GoodsOf(SideId.Cyan)[good];
        match.RunTicks(10 * TickRate.TicksPerSecond);
        AssertThat(match.GoodsOf(SideId.Cyan)[good]).IsLess(stock);
        AssertThat(heard).NotContains(AudioCue.Sale);

        SellByHand(nav);
        AssertThat(heard).Contains(AudioCue.Sale);
    }

    [TestCase]
    public void APlayerHearsWhatHappensToTheirSharesAndToSides()
    {
        MatchController match = Start().MatchController;
        List<AudioCue> heard = Listen(match);

        match.Submit(SideId.Orange, MatchOrder.BuyShare(SideId.Orange, SideId.Lime, null, Credits.Of(100)));
        match.RunTicks(2);
        AssertThat(heard).NotContains(AudioCue.ShareBought);
        match.Submit(SideId.Orange, MatchOrder.BuyShare(SideId.Orange, SideId.Cyan, null, Credits.Of(100)));
        match.RunTicks(2);
        AssertThat(heard).Contains(AudioCue.ShareBought).NotContains(AudioCue.Bell);

        BuyoutRules.StartFinalCall(match, SideId.Lime, SideId.Orange);
        AssertThat(heard).Contains(AudioCue.Bell).NotContains(AudioCue.Buyout);
        match.RunTicks(BuyoutRules.FinalCallSeconds * TickRate.TicksPerSecond);
        AssertThat(heard).Contains(AudioCue.Buyout);
    }

    private List<string> PlayThroughTheMoments()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        FirstMatchHints hints = nav.Hud!.Hints;
        List<string> shown = [];
        AssertThat(hints.IsVisible).IsFalse();

        MatchStaging.SetGoods(match, SideId.Cyan, match.Config.GetBuildingCost(_warehouse));
        AssertThat(LandStaging.Stake(match, SideId.Cyan, _warehouse, match.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 0f))).IsNotNull();
        match.RunTicks(1);
        Read();

        SellByHand(nav);
        Read();

        LandRecord land = match.Definitions!.ModeOrDefault(match.Config.Mode).Economy!.Land!;
        MatchStaging.SetGoods(match, SideId.Cyan, land.Charters[0].Goods);
        OrderRejection? refusal = null;
        match.Submit(SideId.Cyan, MatchOrder.RaiseCharter(SideId.Cyan), outcome => refusal = outcome.Rejection);
        match.RunTicks(1);
        AssertThat(refusal).IsEqual(OrderRejection.None);
        Read();

        BuyoutRules.StartFinalCall(match, SideId.Orange, SideId.Lime);
        Read();
        return shown;

        void Read()
        {
            shown.Add(hints.Title);
            if (hints.IsVisible)
            {
                hints.CloseButton.InvokeClick();
            }

            AssertThat(hints.IsVisible).IsFalse();
        }
    }

    private NavSceneRoot Start()
    {
        SceneRoutes.UseMatchSettings(BuyoutRules.FreeForAll(SeatOccupant.Host, SeatOccupant.Bot, SeatOccupant.Bot));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        nav.MatchController.RunTicks(1);
        return nav;
    }

    private void EndMatch()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
    }

    private static List<AudioCue> Listen(MatchController match)
    {
        List<AudioCue> heard = [];
        NexusClashAudio audio = NexusClashAudio.From(match)!;
        audio.ResetPlayCounts();
        audio.CuePlayed += heard.Add;
        match.TreeExiting += () => audio.CuePlayed -= heard.Add;
        return heard;
    }

    private static DefinitionId GoodInStock(MatchController match) =>
        match.LastView!.Market!.Goods.First(each => match.GoodsOf(SideId.Cyan)[each.Good] > 10).Good;

    private static void SellByHand(NavSceneRoot nav)
    {
        MatchController match = nav.MatchController;
        MatchStaging.SetGoods(match, SideId.Cyan, ShippedGoods.Of(50, 50, 50, 50));
        nav.Hud!.Market.Pick(GoodInStock(match));
        nav.Hud.Market.Refresh();
        nav.Hud.Market.GoodPanel.SellFewButton.InvokeClick();
        match.RunTicks(1);
    }
}
