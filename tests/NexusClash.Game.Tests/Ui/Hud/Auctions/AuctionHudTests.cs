using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Cards.Effects;
using NexusClash.Cards.Props;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Auctions;
using NexusClash.Ui.Hud.Panels;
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
    private const int MostSeconds = 60;

    private IDisposable? _early;
    private OpenCountry? _country;
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    private AuctionBar Bar => _nav.Hud!.Deals.AuctionBar;

    [BeforeTest]
    public void SetUp()
    {
        _early = EarlyEvents.Install();
        _country = new OpenCountry();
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
        _country?.Dispose();
        _early?.Dispose();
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
        AssertThat(_nav.PlayerInput.HandleHotkey(GameActions.Bid, addHeld: false)).IsTrue();
        _match.RunTicks(1);
        Refresh();
        AssertThat(_match.LastView!.AuctionHouse!.Current!.Leader).IsEqual(_match.LocalSide);
        AssertThat(Bar.BidButton.Interactable).IsFalse();
        AssertThat(Bar.GetCombinedMinimumSize()).IsEqual(before);
        AssertThat(_nav.Arena.PlacementController.IsPlacing).IsTrue();
        AssertThat(_nav.PlayerInput.Selection.SelectedBuilding).IsEqual(hq);
    }

    /// <summary>The notice says what is new until its panel was open, and a click on it opens that.</summary>
    [TestCase]
    public void AClickOnTheNoticeOfAnAuctionOpensItsPanel()
    {
        HudPanels panels = _nav.Hud!.Panels;
        RunToAuction();
        Refresh();
        _nav.Hud.Notices.Refresh();
        AssertThat(panels.IsOpen(HudPanelTable.Deals)).IsFalse();
        AssertThat(panels[HudPanelTable.Deals].WantsAttention).IsTrue();

        _nav.Hud.Notices.Rows.Single(row => row.Notice!.Key == $"auction {_match.LastView!.AuctionHouse!.Current!.Id}").Head.EmitSignal(BaseButton.SignalName.Pressed);

        AssertThat(Bar.BidButton.IsVisibleInTree()).IsTrue();
        AssertThat(panels[HudPanelTable.Deals].WantsAttention).IsFalse();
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
        Refresh();
        AssertThat(_match.LastView!.AuctionHouse!.Patents.Single().IsLicenceEnding).IsTrue();
        AssertThat(Bar.Licence.EndButton.Visible).IsFalse();
    }

    /// <summary>A rival's Patent is written on those of its buildings that have to do with it, so that whoever scouts them learns of it.</summary>
    [TestCase]
    public void ARivalsPatentShowsAtItsBuildingsThatHaveToDoWithIt()
    {
        Give("cold_crucible", SideId.Orange);
        DefinitionId[] buildings = [BuildingIds.MetalFactory, BuildingIds.WoodStation, BuildingIds.Hq];
        EntityId[] ids = [.. buildings.Select((building, i) => _match.Simulation!.AddBuilding(SideId.Orange, building, new System.Numerics.Vector3(8f * (i - 1), 0f, 8f)))];
        MatchStaging.SpawnUnit(_match, _match.LocalSide, UnitIds.Worker, new Vector3(0f, 0f, 12f));
        _match.RunTicks(1);

        CardBar bar = _nav.Hud!.SelectionView.CardBar;
        DefinitionId[] shown = [.. buildings.Where((_, i) =>
        {
            AssertThat(_match.LastView!.TryGetBuilding(ids[i], out BuildingView building)).IsTrue();
            bar.Refresh(building, _match);
            return bar.StatusText.Contains("Cold Crucible", StringComparison.Ordinal);
        })];
        AssertThat(shown).ContainsExactly(BuildingIds.MetalFactory);
    }

    /// <summary>The owner picks the new place as for a building to build, sees it fold and finds it there, with the Watchman who guards it.</summary>
    [TestCase]
    public void ABuildingFoldsUpAndIsDrawnWhereItOpens()
    {
        Give("folding_walls", _match.LocalSide);
        DefinitionId type = new("warehouse");
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        MatchStaging.SetGoods(_match, _match.LocalSide, _match.Config.GetBuildingCost(type));
        Building building = LandStaging.Stake(_match, _match.LocalSide, type, hq + new Vector3(8f, 0f, 0f))!;
        MatchStaging.FinishConstruction(building);
        DefinitionId watchman = new("watchman");
        _match.Simulation!.GiveScheme(_match.LocalSide, watchman);
        _match.Submit(MatchOrder.PlayScheme(_match.LocalSide, watchman, building.Id));
        _match.RunTicks(1);
        CardProp guard = UiTestHelper.FindAllOfType<CardProps>(_nav).Single().Props.Values.Single();
        Select(building);
        CardBar bar = _nav.Hud!.SelectionView.CardBar;
        Vector3 before = building.GlobalPosition;
        BuildingPlacementController placement = _nav.PlacementController;

        bar.MoveButton.InvokeClick();
        AssertThat(placement.IsMoving).IsTrue();
        Vector3 to = SpotToMoveTo(placement, before);
        AssertThat(placement.TryConfirmPlacementAt(to, Vector2.Zero)).IsTrue();
        _match.RunTicks(1);
        AssertThat(placement.IsPlacing).IsFalse();
        AssertThat(building.UpgradeVisuals!.ShowsScaffold).IsTrue();
        Select(building);
        AssertThat(bar.MoveButton.Visible).IsFalse();
        AssertThat(building.GlobalPosition).IsEqual(before);

        _match.RunTicks((MatchConfig.FindCard(new DefinitionId("folding_walls"))!.Effects.OfType<FoldBuildingsDefinition>().Single().Seconds + 1) * TickRate.TicksPerSecond);
        AssertThat(building.GlobalPosition.DistanceTo(to)).IsLess(0.1f);
        AssertThat(guard.GlobalPosition.DistanceTo(to)).IsLess(guard.GlobalPosition.DistanceTo(before));
        AssertThat(building.UpgradeVisuals).IsNull();
        Select(building);
        AssertThat(bar.MoveButton.Visible).IsTrue();
    }

    [TestCase]
    public void AGoodIsPickedAndThenNamedForGood()
    {
        Give("makers_mark", _match.LocalSide);
        Refresh();
        Bar.PatentButtons.Single().Button.InvokeClick();
        AssertThat(Bar.Naming.NameButton.Interactable).IsFalse();
        DefinitionId good = Bar.Naming.Choices[3];
        Bar.Naming.Pick(3);
        Bar.Naming.NameButton.InvokeClick();
        _match.RunTicks(1);
        Refresh();

        AssertThat(_match.LastView!.Cards.Single().Named).IsEqual(good);
        AssertThat(Bar.Licence.Text).Contains(_match.Config.Goods.GetDisplayName(good));
        AssertThat(Bar.Naming.Visible).IsFalse();
    }

    [TestCase]
    public void AFactoryIsChosenToRunWithoutACrewAndGivenOneAgain()
    {
        Give("self_winding_engine", _match.LocalSide);
        MatchStaging.SetGoods(_match, _match.LocalSide, _match.Config.GetBuildingCost(BuildingIds.MetalFactory));
        Building factory = LandStaging.Stake(_match, _match.LocalSide, BuildingIds.MetalFactory, _match.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 0f))!;
        MatchStaging.FinishConstruction(factory);
        _match.RunTicks(1);
        Select(factory);
        CardBar bar = _nav.Hud!.SelectionView.CardBar;
        AssertThat(bar.StatusText).IsEmpty();

        bar.RunButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.LastView!.Cards.Single().Chosen.Contains(factory.Id)).IsTrue();
        Select(factory);
        AssertThat(bar.StatusText).Contains("Self-Winding Engine");
        bar.RunButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.LastView!.Cards.Single().Chosen.Count).IsEqual(0);
    }

    private void Give(string patent, SideId side)
    {
        _match.Simulation!.GivePatent(new DefinitionId(patent), side);
        _match.RunTicks(1);
    }

    /// <summary>Selects <paramref name="building"/>, afresh so that the Info card shows it as it is now.</summary>
    private void Select(Building building)
    {
        _nav.PlayerInput.Selection.Clear();
        _nav.PlayerInput.Selection.SelectSingleBuilding(building);
    }

    private static Vector3 SpotToMoveTo(BuildingPlacementController placement, Vector3 from)
    {
        for (int ring = 6; ring < 30; ring++)
        {
            foreach (Vector3 way in new[] { Vector3.Right, Vector3.Left, Vector3.Forward, Vector3.Back })
            {
                placement.UpdatePreviewAt(from + (way * ring), Vector2.Zero);
                if (placement.LastValidation.IsValid)
                {
                    return placement.LastValidation.PlacementPosition;
                }
            }
        }

        throw new InvalidOperationException("No free place to move to");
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
