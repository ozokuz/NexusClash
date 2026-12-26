using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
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

        _nav.Hud.TradeButton.InvokeClick();
        _nav.Hud.Trade.MuteButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(Mine.Partners.Single().IsMuted).IsFalse();
    }

    [TestCase]
    public void ThePlayerMakesAnOfferInThePanelWhichMakesRoomForASelection()
    {
        Begin("long_combined");
        TradeStaging.StageNeighbours(_match);
        TradePanel panel = _nav.Hud!.Trade;
        _nav.Hud.TradeButton.InvokeClick();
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

        _nav.PlayerInput.Selection.SelectSingleBuilding(_match.PlayerHq!);
        _nav.Hud._Process(0.0);
        AssertThat(panel.IsOpen).IsFalse();
    }

    [TestCase]
    public void AModeWithoutOffersHasNoTradeButton()
    {
        Begin("short_combat");
        _nav.Hud!._Process(0.0);
        AssertThat(_nav.Hud.TradeButton.Visible).IsFalse();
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
