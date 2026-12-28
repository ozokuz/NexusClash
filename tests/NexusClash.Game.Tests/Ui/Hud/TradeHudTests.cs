using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Reasons;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Trade;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>In Long Combined the player answers offers of other Sides on a card, and makes its own in the Trade panel.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class TradeHudTests
{
    private static readonly DefinitionId _planks = new("planks");
    private static readonly DefinitionId _bricks = new("bricks");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void TheCardSaysWhatIsOfferedAndWhoBearsALossBeforeTheYes()
    {
        Begin("long_combined");
        TradeStaging.StageNeighbours(_match);
        OfferCard card = _nav.Hud!.OfferCard;
        card.Refresh();
        AssertThat(card.Visible).IsFalse();

        Offer([OfferItem.Of(_bricks, 20)], [OfferItem.Of(_planks, 10)], OfferRisk.Receiver);
        card.Refresh();
        AssertThat(card.Visible).IsTrue();
        AssertThat(card.GetsText).Contains("20");
        AssertThat(card.GivesText).Contains("10");
        AssertThat(card.DrivesText).Contains("your Market Post");
        AssertThat(card.RiskText).IsEqual(OffersText.Risk(OfferRisk.Receiver));

        card.YesButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(Mine.Open).IsEmpty();
        AssertThat(Mine.Deals.Single().Brings).IsEqual(new GoodAmount(_bricks, 20));
        card.Refresh();
        AssertThat(card.Visible).IsFalse();
    }

    [TestCase]
    public void MutingASideTakesItsOfferAwayUntilThePanelHearsItAgain()
    {
        Begin("long_combined");
        TradeStaging.StageNeighbours(_match);
        Offer([OfferItem.Of(_bricks, 20)], [], OfferRisk.Sender);
        _nav.Hud!.OfferCard.Refresh();
        _nav.Hud.OfferCard.MuteButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(Mine.Open).IsEmpty();
        AssertThat(Mine.Partners.Single().IsMuted).IsTrue();

        UiTestHelper.OpenPanel(_nav, HudPanelTable.Trade);
        _nav.Hud.Trade.Refresh();
        _nav.Hud.Trade.MuteButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(Mine.Partners.Single().IsMuted).IsFalse();
    }

    [TestCase]
    public void ThePlayerMakesAnOfferInThePanelAndTakesItBack()
    {
        Begin("long_combined");
        TradeStaging.StageNeighbours(_match);
        TradePanel panel = _nav.Hud!.Trade;
        UiTestHelper.OpenPanel(_nav, HudPanelTable.Trade);
        _nav.Hud.Trade.Refresh();
        AssertThat(panel.Visible).IsTrue();
        AssertThat(panel.OfferButton.Interactable).IsFalse();

        panel.Gives.Choose(_planks, 20);
        panel.OfferButton.InvokeClick();
        _match.RunTicks(1);
        OfferCardView made = Mine.Open.Single();
        AssertThat(made.Terms.To).IsEqual(SideId.Orange);
        AssertThat(made.Terms.Gives.Single()).IsEqual(OfferItem.Of(_planks, 20));

        panel.Refresh();
        panel.Rows.Single().Button.InvokeClick();
        _match.RunTicks(1);
        AssertThat(Mine.Open).IsEmpty();
    }

    [TestCase]
    public void APromiseIsOfferedInThePanelAndItsSignStandsAtTheMarketPost()
    {
        Begin("long_combined");
        (EntityId post, _) = TradeStaging.StageNeighbours(_match);
        TradePanel panel = _nav.Hud!.Trade;
        UiTestHelper.OpenPanel(_nav, HudPanelTable.Trade);
        _nav.Hud.Trade.Refresh();
        AssertThat(panel.PromiseButton.Visible).IsFalse();
        _match.Simulation!.StageTechnologies(SideId.Cyan, new DefinitionId("standing_contracts"));
        _match.RunTicks(1);
        panel.Refresh();
        panel.PromiseButton.InvokeClick();
        panel.Gives.Choose(_planks, 20);
        panel.Asks.Choose(_bricks, 10);
        panel.OfferButton.InvokeClick();
        _match.RunTicks(1);
        OfferCardView made = Mine.Open.Single();
        AssertThat(made.Terms.IsPromise).IsTrue();
        AssertThat(LanTestHelper.SubmitAsGuest(_match, SideId.Orange, MatchOrder.AnswerOffer(SideId.Orange, made.Id, isYes: true)).Succeeded).IsTrue();
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(post, out Building? building)).IsTrue();
        AssertThat(building!.WorkSigns!.ShownPromise).IsEqual(_planks);
        panel.Refresh();
        AssertThat(panel.Rows.Single().StateText).Contains("In advance");
    }

    [TestCase]
    public void AModeWithoutOffersHasNoTradeButton()
    {
        Begin("short_combat");
        AssertThat(UiTestHelper.OpenPanel(_nav, HudPanelTable.Trade)).IsFalse();
    }

    /// <summary>What the player's part of a deal is waited for turns up among the alarms, and a click shows the deal.</summary>
    [TestCase]
    public void ADealThatWaitsForThePlayerIsAmongTheAlarms()
    {
        Begin("long_combined");
        TradeStaging.StageNeighbours(_match);
        Offer([OfferItem.Of(_bricks, 20)], [OfferItem.Of(_planks, 10)], OfferRisk.Sender);
        _nav.Hud!.OfferCard.Refresh();
        _nav.Hud.OfferCard.YesButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(Mine.Deals.Count).IsEqual(1);
        MatchStaging.SetGoods(_match, SideId.Cyan, []);
        AlarmList alarms = _nav.Hud.Alarms;
        alarms.Refresh();
        AssertThat(alarms.Rows.Any(row => row.Text.Contains("deal"))).IsFalse();

        _match.RunTicks(_match.Config.Offers!.PatienceSeconds / 2 * TickRate.TicksPerSecond);
        _nav.Hud._Process(0.0);
        alarms.Refresh();
        alarms.Rows.Single(row => row.Text.Contains("deal")).InvokeClick();
        AssertThat(_nav.Hud.Panels.IsOpen(HudPanelTable.Trade)).IsTrue();
    }

    /// <summary>A Spectator reads what each Side has going, and can neither offer nor end anything.</summary>
    [TestCase]
    public void ASpectatorReadsTheDealsOfEachSide()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Seats = MatchSeats.BotVsBot }, new DefinitionId("long_combined")));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
        TradeStaging.StageNeighbours(_match);
        Offer([OfferItem.Of(_bricks, 20)], [], OfferRisk.Sender);
        _match.RunTicks(1);
        _nav.Hud!._Process(0.0);

        TradePanel panel = _nav.Hud.Trade;
        UiTestHelper.OpenPanel(_nav, HudPanelTable.Trade);
        _nav.Hud.Trade.Refresh();
        AssertThat(panel.Visible).IsTrue();
        AssertThat(panel.OfferButton.IsVisibleInTree()).IsFalse();
        AssertThat(panel.Rows).IsEmpty();
        panel.Tabs[1].InvokeClick();
        AssertThat(panel.Rows.Single().WhatText).Contains("20");
        AssertThat(panel.Rows.Single().Button.IsVisibleInTree()).IsFalse();
    }

    /// <summary>People inside another Side's Shelter are in its panel for their own Side, one row for all of a kind, and come out by it.</summary>
    [TestCase]
    public void ThePlayerCallsItsPeopleOutOfTheShelterOfAnother()
    {
        Begin("long_combined");
        TradeStaging.StageNeighbours(_match);
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        EntityId shelter = MatchStaging.AddFinished(_match, SideId.Orange, new DefinitionId("shelter"), hq + new Vector3(hq.X < 0f ? 8f : -8f, 0f, hq.Z < 0f ? -6f : 6f));
        MatchStaging.SetWeather(_match, WeatherPhase.Omen);
        Offer([OfferItem.Places(4)], [], OfferRisk.Sender);
        _nav.Hud!.OfferCard.Refresh();
        _nav.Hud.OfferCard.YesButton.InvokeClick();
        _match.RunTicks(1);
        EntityId[] people = [.. _match.GetUnits(SideId.Cyan).Take(2).Select(unit => unit.Id)];
        AssertThat(LanTestHelper.SubmitAsGuest(_match, SideId.Cyan, MatchOrder.TakeShelter(SideId.Cyan, people, shelter)).Succeeded).IsTrue();
        _match.RunTicks(12 * TickRate.TicksPerSecond);

        AssertThat(_match.TryGetBuilding(shelter, out Building? building)).IsTrue();
        _nav.PlayerInput.Selection.SelectSingleBuilding(building!);
        SelectionPanelView view = _nav.Hud.SelectionView;
        view.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        AssertThat(view.CrewRows.Single().Text).Contains("2");
        view.CrewRows.Single().InvokeClick();
        _match.RunTicks(1);
        AssertThat(Mine.Lodgings.Single().Lodgers.Count).IsEqual(1);
    }

    private OffersView Mine => _match.LastView!.SideOf(SideId.Cyan)!.Offers!;

    private void Offer(ValueList<OfferItem> gives, ValueList<OfferItem> asks, OfferRisk risk)
    {
        _match.RunTicks(1);
        AssertThat(LanTestHelper.SubmitAsGuest(_match, SideId.Orange, MatchOrder.MakeOffer(SideId.Orange, new OfferTerms(SideId.Cyan, gives, asks, 1, risk))).Rejection).IsEqual(OrderRejection.None);
        _match.RunTicks(1);
    }

    private void Begin(string mode)
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId(mode)));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }
}
