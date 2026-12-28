using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.MapEvents;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World.MapEvents;
using NexusClash.World;
using NexusClash.Simulation.Orders;
using NexusClash.Ui.Hud.Trade;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.MapEvents;

/// <summary>A Map event of Long Combined from the player's side: it asks for help on the offer card, beside its own card, and in the trade panel the player pays another Side for its help.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LongEventHudTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    private OffersView Mine => _match.LastView!.SideOf(SideId.Cyan)!.Offers!;

    private FieldSide? CyanAtTheDam => LongEventStaging.ContestOf(_match)!.Sides.Cast<FieldSide?>().FirstOrDefault(side => side!.Value.Side == SideId.Cyan);

    [BeforeTest]
    public void SetUp()
    {
        MatchSettings settings = LongCombinedStaging.SettingsFor(onMineralPlanet: false);
        LongCombinedStaging.Play(settings);
        _nav = UiTestHelper.CreateMatchScene(out Node3D created, eventSeed: LongEventStaging.SeedFor("cracked_dam", settings.Environment));
        _host = created;
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        TradeStaging.StageNeighbours(_match);
        LongEventStaging.CallFirst(_match);
        _nav.Hud!._Process(0.0);
        _nav.Hud.EventCard.Refresh();
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void AYesOnTheOfferCardOfAnEventIsAPromiseThatEverybodyReads()
    {
        OfferCard card = _nav.Hud!.OfferCard;
        card.Refresh();
        AssertThat(card.Visible).IsTrue();
        AssertThat(card.Title).Contains(_nav.Hud.EventCard.Title);
        AssertThat(card.MuteButton.Visible).IsFalse();
        _nav.Hud.Notices.Refresh();
        AssertThat(_nav.Hud.Notices.Rows.Any(row => row.Notice!.Panel == HudPanelTable.Trade)).IsTrue();
        AssertThat(UiTestHelper.OpenPanel(_nav, HudPanelTable.Trade)).IsTrue();

        card.YesButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(Mine.Open).IsEmpty();
        AssertThat(CyanAtTheDam).IsNotNull();
    }

    [TestCase]
    public void ThePlayerSignsAtTheTableOfTheCompanyAndTheCardTellsWhatCameOfIt()
    {
        CallStep("the_company_long");
        RowWith("Sign").Button.InvokeClick();
        _match.RunTicks(2);
        StoryPlotView plot = _match.LastView!.Events!.Story!.Plots.Single();
        AssertThat(plot.Land).IsEqual(SideId.Cyan);
        AssertThat(_nav.FindChildren("StoryPlaces", owned: false).OfType<StoryPlaces>().Single().Plots).IsEqual(1);
        Card.Refresh();
        AssertThat(Board.Rows.Any(row => row.Button.Visible && row.Button.Text == "Sign")).IsFalse();

        // Somebody buys the plot with the shop on it, which goes on when no event does.
        CallStep("company_sells_plots_long");
        LongEventStaging.RunUntil(_match, () => LongEventStaging.ContestOf(_match) is not { Phase: 0 }, 200);
        MatchStaging.AddGoods(_match, _match.GetHq(SideId.Orange)!.Id, StoreRole.Depot, [new GoodAmount(new DefinitionId("planks"), 30)]);
        _match.Submit(MatchOrder.ChooseAtEvent(SideId.Orange, _match.LastView!.Events!.Current!.Id, 0, default));
        LongEventStaging.RunUntil(_match, () => _match.LastView!.Events!.Current == null, 60);
        _match.RunTicks(20 * TickRate.TicksPerSecond);
        Card.Refresh();
        AssertThat(Card.Title).IsEqual("The Company from Elsewhere");
        AssertThat(Card.Task).Contains("The plot beside Cyan's HQ belongs to Orange.");
    }

    [TestCase]
    public void AWorkerFetchesTheCrateThatTheCompanyLeftForItsSide()
    {
        CallStep("company_leaves_long");
        EntityId worker = MatchStaging.SpawnUnit(_match, SideId.Cyan, _match.Definitions!.Units.First(unit => unit is { Gathering: not null, Hero: null }).Id, LongEventStaging.ContestOf(_match)!.Parts[0].Place.ToGodot() + new Vector3(3f, 0f, 3f));
        _match.RunTicks(1);
        _nav.PlayerInput.Selection.SelectSingleUnit(_match.GetUnits(SideId.Cyan).Single(unit => unit.Id == worker));
        RowWith("Fetch").Button.InvokeClick();
        LongEventStaging.RunUntil(_match, () => LongEventStaging.ContestOf(_match)!.Parts.Single(part => part.Side == SideId.Cyan).State == 1, 30);
        AssertThat(LongEventStaging.ContestOf(_match)!.Parts.Single(part => part.Side == SideId.Orange).State).IsEqual(0);
    }

    private EventCard Card => _nav.Hud!.EventCard;

    private RowsBoard Board => (RowsBoard)Card.Board!;

    private EventRow RowWith(string button) => Board.Rows.First(row => row.Button.Visible && row.Button.Text == button);

    /// <summary>Has <paramref name="step"/> of a story be the event that is on.</summary>
    private void CallStep(string step)
    {
        _match.Simulation!.StageStory(new DefinitionId(step), SideId.Cyan, _match.LastView!.Events!.Grounds[0].Position);
        LongEventStaging.CallFirst(_match);
        AssertThat(_match.LastView!.Events!.Current!.Event.Value).IsEqual(step);
        Card.Refresh();
    }

    [TestCase]
    public void ThePlayerPaysAnotherSideForItsHelp()
    {
        TradePanel panel = _nav.Hud!.Trade;
        UiTestHelper.OpenPanel(_nav, HudPanelTable.Trade);
        panel.Refresh();
        panel.Gives.Choose(new DefinitionId("planks"), 20);
        panel.Asks.ChooseHelp();
        AssertThat(panel.OfferButton.Interactable).IsTrue();
        panel.OfferButton.InvokeClick();
        _match.RunTicks(1);
        OfferCardView made = Mine.Open.Single(card => card.Terms.To == SideId.Orange);
        AssertThat(made.Terms.Asks.Single().Kind).IsEqual(OfferItemKind.Help);
    }
}
