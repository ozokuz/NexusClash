using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Auctions;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Screens;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Auctions;

/// <summary>Auctions and Patents from the player's side: bidding while doing something else, and licences by their buttons.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class AuctionHudTests
{
    private const int MostSeconds = 400;

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    private AuctionBar Bar => _nav.Hud!.Deals.AuctionBar;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Seats = MatchSeats.HostVsBot }, new DefinitionId("short_economy")));
        _nav = UiTestHelper.CreateMatchScene(out Node3D created, eventSeed: 2);
        _host = created;
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(2);
    }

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

    /// <summary>The bell takes no room, no focus and nothing out of the player's hand, and neither does the key that bids.</summary>
    [TestCase]
    public void AnAuctionCoversNoMoreOfTheMapThanBeforeAndBiddingInterruptsNothing()
    {
        RunSecondsBefore();
        // Only the bar is measured: a Trader is announced in the same second.
        Building hq = _nav.Arena!.PlayerHq;
        _nav.PlayerInput.Selection.SelectSingleBuilding(hq);
        _nav.Arena.PlacementController.BeginPlacement(BuildingIds.RobotFactory);
        Refresh();
        Vector2 before = Bar.GetCombinedMinimumSize();
        AssertThat(Bar.BidButton.Visible).IsFalse();

        RunToAuction();
        Refresh();

        AssertThat(Bar.BidButton.Visible).IsTrue();
        AssertThat(Bar.GetCombinedMinimumSize()).IsEqual(before);
        AssertThat(_nav.GetViewport().GuiGetFocusOwner()).IsNull();
        AssertThat(_nav.PlayerInput.HandleHotkey(ControlBindings.Bid, shiftHeld: false)).IsTrue();
        _match.RunTicks(1);
        Refresh();
        AssertThat(_match.LastView!.AuctionHouse!.Current!.Leader).IsEqual(_match.LocalSide);
        AssertThat(Bar.BidButton.Interactable).IsFalse();
        AssertThat(Bar.GetCombinedMinimumSize()).IsEqual(before);
        AssertThat(_nav.Arena.PlacementController.IsPlacing).IsTrue();
        AssertThat(_nav.PlayerInput.Selection.SelectedBuilding).IsEqual(hq);
    }

    [TestCase]
    public void AnOwnerOffersALicenceAndEitherEndsItByTheButtons()
    {
        RunToAuction();
        Refresh();
        Bar.BidButton.InvokeClick();
        RunToEnd();
        Refresh();
        AssertThat(UiTestHelper.FindAllOfType<ExchangeVisual>(_nav).Single().HasAuctionHouse).IsTrue();

        AssertThat(_nav.Hud!.Deals.BackMarket.WorkingText).IsEmpty();
        Bar.PatentButtons.Single().Button.InvokeClick();
        AssertThat(Bar.Licence.Visible).IsTrue();
        Bar.Licence.OnMorePressed();
        int price = Bar.Licence.Price;
        Bar.Licence.ActButton.InvokeClick();
        _match.RunTicks(1);
        LicenceOffer? offer = _match.LastView!.AuctionHouse!.Patents.Single().Offer;
        AssertThat(offer).IsEqual(new LicenceOffer(SideId.Orange, Credits.Of(price)));

        DefinitionId patent = _match.LastView.AuctionHouse.Patents.Single().Patent;
        _match.Submit(MatchOrder.TakeLicence(SideId.Orange, patent, Credits.Of(price)));
        _match.RunTicks(1);
        Refresh();
        AssertThat(Bar.Licence.Text).Contains("Orange pays");
        AssertThat(Bar.Licence.ActButton.Visible).IsFalse();
        Bar.Licence.EndButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.LastView!.AuctionHouse!.Patents.Single().Licensee).IsNull();
    }

    /// <summary>A rival's Patent is written on those of its buildings that have to do with it, so that whoever scouts them learns of it.</summary>
    [TestCase]
    public void ARivalsPatentShowsAtItsBuildingsThatHaveToDoWithIt()
    {
        RunToAuction();
        AuctionView auction = _match.LastView!.AuctionHouse!.Current!;
        _match.Submit(MatchOrder.Bid(SideId.Orange, auction.Id, auction.NextBid));
        RunToEnd();
        DefinitionId[] buildings = [BuildingIds.MetalFactory, BuildingIds.WoodStation, BuildingIds.Hq];
        EntityId[] ids = [.. buildings.Select((building, i) => _match.Simulation!.AddBuilding(SideId.Orange, building, new System.Numerics.Vector3(8f * (i - 1), 0f, 8f)))];
        MatchStaging.SpawnUnit(_match, _match.LocalSide, UnitIds.Worker, new Vector3(0f, 0f, 12f));
        _match.RunTicks(1);

        CardBar bar = _nav.Hud!.SelectionView.CardBar;
        DefinitionId[] shown = [.. buildings.Where((_, i) =>
        {
            AssertThat(_match.LastView!.TryGetBuilding(ids[i], out BuildingView building)).IsTrue();
            bar.Refresh(building, _match);
            return bar.StatusText.Contains(MatchConfig.GetCardDisplayName(auction.Patent!.Value), System.StringComparison.Ordinal);
        })];
        DefinitionId expected = auction.Patent!.Value.Value switch
        {
            "cold_crucible" => BuildingIds.MetalFactory,
            "deep_drill" => BuildingIds.WoodStation,
            _ => BuildingIds.Hq,
        };
        AssertThat(shown).ContainsExactly(expected);
    }

    private void Refresh() => _nav.Hud!.Deals.Refresh();

    private void RunSecondsBefore()
    {
        while (_match.LastView!.AuctionHouse!.Upcoming[0].SecondsToOpen > 1f)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
        }
    }

    private void RunToAuction() => RunUntil(isOpen: true);

    private void RunToEnd() => RunUntil(isOpen: false);

    private void RunUntil(bool isOpen)
    {
        for (int second = 0; second < MostSeconds && _match.LastView!.AuctionHouse!.Current != null != isOpen; second++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
        }

        AssertThat(_match.LastView!.AuctionHouse!.Current != null).IsEqual(isOpen);
    }
}
