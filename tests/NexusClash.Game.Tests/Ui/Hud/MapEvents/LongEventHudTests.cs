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
        AssertThat(card.GetGlobalRect().Intersects(_nav.Hud.EventCard.GetGlobalRect())).IsFalse();

        card.YesButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(Mine.Open).IsEmpty();
        AssertThat(CyanAtTheDam).IsNotNull();
    }

    [TestCase]
    public void ThePlayerPaysAnotherSideForItsHelp()
    {
        TradePanel panel = _nav.Hud!.Trade;
        _nav.Hud.TradeButton.InvokeClick();
        panel.Gives.Choose(new DefinitionId("planks"), 20);
        panel.Asks.ChooseHelp();
        AssertThat(panel.OfferButton.Interactable).IsTrue();
        panel.OfferButton.InvokeClick();
        _match.RunTicks(1);
        OfferCardView made = Mine.Open.Single(card => card.Terms.To == SideId.Orange);
        AssertThat(made.Terms.Asks.Single().Kind).IsEqual(OfferItemKind.Help);
    }
}
