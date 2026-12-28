using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Cards;
using NexusClash.Cards.Effects;
using NexusClash.Cards.Props;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Effects;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Hud.Notices;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Rivals;
using NexusClash.Ui.Hud.Schemes;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Screens;
using NexusClash.World;
using NexusClash.World.Stakes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Schemes;

/// <summary>Schemes from the player's side: every button and click gives its Order, and the HUD and the Map show what came of it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SchemesHudTests
{
    private static readonly DefinitionId _strike = new("strike");
    private static readonly DefinitionId _watchman = new("watchman");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [BeforeTest]
    public void SetUp() => Begin(MatchSeats.HostVsBot);

    private void Begin(MatchSeats seats)
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Seats = seats }, new DefinitionId("short_economy")));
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

    [TestCase]
    public void ASchemeIsBoughtFromTheStallAndUsedOnTheBuildingClicked()
    {
        BackMarketBar bar = _nav.Hud!.Deals.BackMarket;
        _nav.Hud.Deals.Refresh();
        AssertThat(bar.PocketButtons.Count).IsEqual(0);
        string sold = bar.StallButtons[0].Scheme!.Card!.Id;
        bar.StallButtons[0].Button.InvokeClick();
        Play(1);
        AssertThat(bar.PocketButtons.Single().Scheme?.Card?.Id).IsEqual(sold);

        // What the stall has is random. The Scheme is aimed at the Map alone, with no panel in its way.
        _match.Simulation!.GiveScheme(_match.LocalSide, _watchman);
        Play(1);
        bar.PocketButtons[1].Button.InvokeClick();
        AssertThat(_nav.PlayerInput.AimedScheme).IsEqual(_watchman);
        foreach (HudPanelDefinition panel in HudPanelTable.All)
        {
            _nav.Hud.Panels.Close(panel);
        }

        AssertThat(_nav.PlayerInput.AimedScheme).IsEqual(_watchman);
        _nav.PlayerInput.ConfirmScheme(_nav.Arena!.PlayerHq, Vector2.Zero);
        AssertThat(_nav.PlayerInput.AimedScheme).IsNull();
        _match.RunTicks(1);
        _nav.Hud.Deals.Refresh();

        AssertThat(bar.PocketButtons.Count).IsEqual(1);
        AssertThat(_match.LastView!.Cards.Single().Target.Building).IsEqual(_nav.Arena.PlayerHq.Id);
        AssertThat(Props().Props.Count).IsEqual(1);
    }

    [TestCase]
    public async Task AStrikeShowsItsBrazierFirstAndAClickOnThatExposesTheSender()
    {
        EntityId id = _match.Simulation!.AddBuilding(_match.LocalSide, BuildingIds.RobotFactory, new System.Numerics.Vector3(8f, 0f, 8f));
        MatchStaging.SpawnUnit(_match, SideId.Orange, UnitIds.Worker, new Vector3(12f, 0f, 8f));
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(id, out Building? factory)).IsTrue();
        _match.Simulation.GiveScheme(SideId.Orange, _strike);
        _match.Submit(MatchOrder.PlayScheme(SideId.Orange, _strike, id));
        _match.RunTicks(2);

        CardProp prop = Props().Props.Values.Single();
        AssertThat(prop.ShowsWorking).IsFalse();
        AssertThat(prop.SenderText).IsEmpty();
        AssertThat(_nav.PlayerInput.TryClickTell(prop)).IsTrue();
        _match.RunTicks(1);
        AssertThat(prop.Tell).IsNull();
        AssertThat(_match.LastView!.Market!.Ticker.OfType<SenderExposed>().Single().Side).IsEqual(SideId.Orange);

        // It works all the same, until the crew is paid.
        _match.RunTicks(Card(_strike.Value).NoticeSeconds * TickRate.TicksPerSecond);
        AssertThat(prop.ShowsWorking).IsTrue();
        _nav.Hud!.Effects.Refresh();
        _nav.Hud.Notices.Refresh();
        AssertThat(_nav.Hud.Notices.Rows.Count(line => line.Notice!.Panel == HudPanelTable.Effects)).IsEqual(1);
        EffectRow row = _nav.Hud.Effects.Rows.Single();
        AssertThat(row.EffectText).Contains("Strike");
        AssertThat(row.ClockText).IsNotEmpty();
        row.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(_nav.PlayerInput.Selection.SelectedBuilding).IsEqual(factory);
        AssertThat(_nav.Hud.SelectionView.CardBar.StatusText).StartsWith("On strike for ");
        _nav.Hud.SelectionView.CardBar.BuyOffButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.Simulation.CardsInPlay.Count).IsEqual(0);
        _nav.Hud.Effects.Refresh();
        AssertThat(_nav.Hud.Effects.Rows.Count).IsEqual(0);
        SceneTree tree = _nav.GetTree();
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(_nav.Hud.SelectionView.CardBar.Visible).IsFalse();
    }

    /// <summary>A watcher has no list of what holds on a Side, so the line of a card goes to the building it is on.</summary>
    [TestCase]
    public void AClickOnTheLineOfAStrikeTakesAWatcherToTheBuilding()
    {
        TearDown();
        Begin(MatchSeats.BotVsBot);
        EntityId id = _match.Simulation!.AddBuilding(SideId.Cyan, BuildingIds.RobotFactory, new System.Numerics.Vector3(8f, 0f, 8f));
        MatchStaging.SpawnUnit(_match, SideId.Orange, UnitIds.Worker, new Vector3(12f, 0f, 8f));
        _match.RunTicks(1);
        _match.Simulation.GiveScheme(SideId.Orange, _strike);
        LanTestHelper.SubmitAsGuest(_match, SideId.Orange, MatchOrder.PlayScheme(SideId.Orange, _strike, id));
        _match.RunTicks((Card(_strike.Value).NoticeSeconds * TickRate.TicksPerSecond) + 2);

        _nav.Hud!._Process(0.0);
        _nav.Hud.Notices.Refresh();
        _nav.Hud.Notices.Rows.Single(row => row.Notice!.Target is NoticeTarget.Place place && place.Building == id).Head.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(_nav.PlayerInput.Selection.SelectedBuilding?.Id).IsEqual(id);
    }

    /// <summary>The row of a Good is its target while the Scheme waits, and opens that Good's panel at any other time. The sender sees the crates and has nothing to find there.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public void ASchemeForAGoodIsUsedOnItsRowInTheMarket(bool isFull)
    {
        if (isFull)
        {
            _nav.Hud!.Panels.Open(HudPanelTable.Market);
        }

        Pick("false_shortage");
        AssertThat(_nav.Hud!.Deals.BackMarket.WorkingText).Contains("Market");
        MarketRow row = (isFull ? _nav.Hud.Market.Full : _nav.Hud.Market.Small).Rows[1];
        string price = row.PriceLabel.Text;

        row.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(_nav.Hud.Market.Picked).IsNull();
        Play(1);

        AssertThat(_nav.PlayerInput.AimedScheme).IsNull();
        AssertThat(row.PriceLabel.Text).IsNotEqual(price);
        AssertThat(Props().Props.Values.Single().Tell).IsNull();
        AssertThat(_nav.Hud.Deals.BackMarket.WorkingText).StartsWith($"False Shortage on {row.NameLabel.Text}: ");
    }

    [TestCase]
    public void AClickOnNewsOfAShipThatIsNotComingExposesTheSender()
    {
        _match.Simulation!.GiveScheme(SideId.Orange, new DefinitionId("phantom_ship"));
        _match.Submit(MatchOrder.PlaySchemeOnGood(SideId.Orange, new DefinitionId("phantom_ship"), 0));
        Play(2);
        TickerView ticker = _nav.Hud!.Ticker;
        AssertThat(ticker.Entries[0].Text).Contains("a Trader brings");
        AssertThat(ticker.Entries[0].MouseFilter).IsEqual(Control.MouseFilterEnum.Stop);

        ticker.LookInto(0);
        Play(2);

        AssertThat(ticker.Entries[0].Text).EndsWith("Orange was behind the Phantom Ship");
        AssertThat(ticker.Entries[0].MouseFilter).IsEqual(Control.MouseFilterEnum.Ignore);
    }

    /// <summary>What the player can do about a rumour is a button in their own row, and what they read of a rival stands in that rival's.</summary>
    [TestCase]
    public void TheRowsOfTheSidesShowARumourAndTheBooksThatAreRead()
    {
        RivalRow own = _nav.Hud!.Rivals.Rows[0];
        RivalRow rival = _nav.Hud.Rivals.Rows[1];
        _match.Simulation!.GiveScheme(SideId.Orange, new DefinitionId("planted_rumour"));
        _match.Submit(MatchOrder.PlaySchemeOnSide(SideId.Orange, new DefinitionId("planted_rumour"), _match.LocalSide));
        Play(2);
        AssertThat(own.RumourText).Contains($"{(1000 - Card("planted_rumour").Effects.OfType<MoveSharePriceDefinition>().Single().PerMille) / 10}% less");
        AssertThat(rival.BooksText).IsEmpty();

        own.OpenBooksButton.InvokeClick();
        Pick("leaked_books");
        rival.Head.EmitSignal(BaseButton.SignalName.Pressed);
        Play(2);

        AssertThat(own.RumourText).IsEmpty();
        AssertThat(own.BooksText).IsEmpty();
        AssertThat(rival.BooksText).Contains("Credits");
        AssertThat(rival.BooksText).Contains("Stockpile: ");
    }

    /// <summary>A lamp at the HQ is all the victim is told: the HUD says nothing of it.</summary>
    [TestCase]
    public void WhoseBooksAreReadSeesOnlyALampAtTheHq()
    {
        _match.Simulation!.GiveScheme(SideId.Orange, new DefinitionId("leaked_books"));
        _match.Submit(MatchOrder.PlaySchemeOnSide(SideId.Orange, new DefinitionId("leaked_books"), _match.LocalSide));
        Play(2);

        CardProp lamp = Props().Props.Values.Single();
        AssertThat(lamp.GlobalPosition.DistanceTo(_nav.Arena!.PlayerHq.GlobalPosition)).IsLess(8f);
        AssertThat(_nav.Hud!.Deals.BackMarket.WorkingText).IsEmpty();
        _nav.Hud.Effects.Refresh();
        AssertThat(_nav.Hud.Effects.Rows.Count).IsEqual(0);
        CardBar bar = _nav.Hud.SelectionView.CardBar;
        bar.Refresh(_match.LastView!.Buildings.Single(building => building.Id == _nav.Arena.PlayerHq.Id), _match);
        AssertThat(bar.StatusText).IsEmpty();
        AssertThat(_nav.PlayerInput.TryClickTell(lamp)).IsTrue();
    }

    /// <summary>He has no target to click. Straw lies at the Exchange only after a trade, and whoever bought it reads of the trades left.</summary>
    [TestCase]
    public void AGentlemanIsHiredWithOneClickAndLeavesStraw()
    {
        _match.Simulation!.GiveScheme(SideId.Orange, new DefinitionId("straw_buyer"));
        _match.Submit(MatchOrder.PlaySchemeOnSide(SideId.Orange, new DefinitionId("straw_buyer"), SideId.Orange));
        Pick("straw_buyer");
        Play(1);
        AssertThat(Props().Props.Count).IsEqual(0);
        AssertThat(_nav.Hud!.Deals.BackMarket.WorkingText).IsEqual($"Straw Buyer: {Card("straw_buyer").Effects.OfType<HideTradesDefinition>().Single().Trades} more trades");

        _match.Submit(MatchOrder.BuyShare(SideId.Orange, SideId.Orange, null, Credits.Of(9999)));
        Play(2);

        AssertThat(_nav.Hud.Ticker.Entries[0].Text).Contains("a gentleman buys an open Share of Orange");
        AssertThat(_nav.Hud.Rivals.Rows[1].Shares.Boxes.Count(box => box.Holder == SideId.Neutral)).IsEqual(1);
        AssertThat(_nav.PlayerInput.TryClickTell(Props().Props.Values.Single())).IsTrue();
    }

    /// <summary>It stands where the player clicked, and only its sender finds nothing to click there.</summary>
    [TestCase]
    public void AGateStandsOnTheGroundClickedAndAClickOnARivalsExposesThem()
    {
        Vector3 mine = _nav.Arena!.PlayerHq.GlobalPosition + new Vector3(9f, 0f, 3f);
        Vector3 theirs = _nav.Arena.PlayerHq.GlobalPosition + new Vector3(3f, 0f, 9f);
        Pick("toll_gate");
        _nav.PlayerInput.ConfirmScheme(Props(), Vector2.Zero, mine);
        _match.GiveDebugOrder(MatchOrder.DebugExploreMap(SideId.Orange));
        _match.Simulation!.GiveScheme(SideId.Orange, new DefinitionId("toll_gate"));
        _match.Submit(MatchOrder.PlaySchemeOnGround(SideId.Orange, new DefinitionId("toll_gate"), theirs.ToNumerics()));
        Play(2);

        CardProp own = Props().Props.Values.Single(prop => prop.Position.DistanceTo(mine) < 0.5f);
        CardProp rival = Props().Props.Values.Single(prop => prop.Position.DistanceTo(theirs) < 0.5f);
        AssertThat(_nav.PlayerInput.TryClickTell(own)).IsFalse();
        AssertThat(_nav.PlayerInput.TryClickTell(rival)).IsTrue();
        Play(2);
        AssertThat(_nav.Hud!.Ticker.Entries[0].Text).EndsWith("Orange was behind the Toll Gate");
        AssertThat(_nav.Hud.Deals.BackMarket.WorkingText).Contains("Toll Gate: ");
    }

    [TestCase]
    public void ASecondStakeStandsBesideTheRivalsStakeThatWasClicked()
    {
        MatchStaging.SetGoods(_match, SideId.Orange, default);
        Vector3 hq = _match.Simulation!.Buildings.First(building => building.Side == SideId.Orange).Position.ToGodot();
        DefinitionId warehouse = new("warehouse");
        PlacementValidationResult spot = LandStaging.FindSpot(_match, SideId.Orange, warehouse, hq * (1f - (10f / hq.Length())))!.Value;
        EntityId worker = MatchStaging.SpawnUnit(_match, SideId.Orange, UnitIds.Worker, spot.PlacementPosition + new Vector3(3f, 0f, 0f));
        _match.Submit(SideId.Orange, MatchOrder.SetStake(SideId.Orange, [worker], warehouse, spot.Placement), outcome => AssertThat(outcome.Rejection).IsEqual(OrderRejection.None));
        for (int second = 0; second < 30 && _match.LastView!.Land!.Stakes.Count == 0; second++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
        }

        AssertThat(_match.LastView!.Land!.Stakes.Count).IsEqual(1);
        ClaimStake stake = UiTestHelper.FindAllOfType<ClaimStakeViews>(_nav).Single().Stakes.Values.Single();
        Pick("forged_claim");
        _nav.PlayerInput.ConfirmScheme(_nav.Arena!.PlayerHq, Vector2.Zero);
        AssertThat(_nav.PlayerInput.AimedScheme).IsNotNull();

        _nav.PlayerInput.ConfirmScheme(stake, Vector2.Zero);
        Play(2);

        AssertThat(_nav.PlayerInput.AimedScheme).IsNull();
        AssertThat(Props().Props.Values.Single().Position.DistanceTo(stake.Position)).IsLess(2f);
    }

    /// <summary>The player may close their own Shares too, by clicking their own row.</summary>
    [TestCase]
    public void AClosedShareOfficeShowsInTheRowOfItsSide()
    {
        RivalRow own = _nav.Hud!.Rivals.Rows[0];
        Pick("lost_paperwork");
        own.Head.EmitSignal(BaseButton.SignalName.Pressed);
        Play(2);

        AssertThat(own.Shares.WaitText).StartsWith("Closed ");
        AssertThat(_nav.Hud.Rivals.Rows[1].Shares.WaitText).IsEmpty();
        AssertThat(Props().Props.Values.Single().StandsAtExchange).IsTrue();
    }

    /// <summary>The Inspector comes nearer until the search begins, and the ticker says what it found.</summary>
    [TestCase]
    public void AnInspectorWalksUpAndTakesASchemeAway()
    {
        _match.Simulation!.GiveScheme(_match.LocalSide, _watchman);
        _match.Simulation.GiveScheme(SideId.Orange, new DefinitionId("inspector"));
        _match.Submit(MatchOrder.PlaySchemeOnSide(SideId.Orange, new DefinitionId("inspector"), _match.LocalSide));
        Play(2);
        CardProp inspector = Props().Props.Values.Single();
        AssertThat(inspector.WalkerMetersAway).IsGreater(5f);

        Play(Card("inspector").NoticeSeconds * TickRate.TicksPerSecond);

        AssertThat(inspector.WalkerMetersAway).IsEqualApprox(0f, 0.1f);
        AssertThat(_nav.Hud!.Deals.BackMarket.PocketButtons.Count).IsEqual(0);
        AssertThat(_nav.Hud.Ticker.Entries.Any(entry => entry.Text.EndsWith("you lose a Watchman in a search"))).IsTrue();
    }

    private static CardDefinition Card(string id) => MatchConfig.FindCard(new DefinitionId(id))!;

    /// <summary>Has the player hold <paramref name="scheme"/> and click it in the HUD.</summary>
    private void Pick(string scheme)
    {
        _match.Simulation!.GiveScheme(_match.LocalSide, new DefinitionId(scheme));
        Play(1);
        _nav.Hud!.Deals.BackMarket.PocketButtons.Single().Button.InvokeClick();
    }

    private void Play(int ticks)
    {
        _match.RunTicks(ticks);
        _nav.Hud!.Deals.Refresh();
        _nav.Hud.Market.Refresh();
        _nav.Hud.Rivals.Refresh();
        _nav.Hud.Ticker.Refresh();
    }

    private CardProps Props() => UiTestHelper.FindAllOfType<CardProps>(_nav).Single();
}
