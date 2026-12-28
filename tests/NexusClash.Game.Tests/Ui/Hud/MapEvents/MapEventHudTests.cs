using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.MapEvents;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Result;
using NexusClash.World.MapEvents;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.MapEvents;

/// <summary>A Map event from the player's side: its card and its place tell what goes on, and a button and a click send Workers with Goods.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MapEventHudTests
{
    private const int LongestWaitSeconds = 600;

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    private EventCard Card => _nav.Hud!.EventCard;

    private MapEventsView Events => _match.LastView!.Events!;

    [BeforeTest]
    public void SetUp() => Begin("long_barge");

    /// <summary>A match with <paramref name="mapEvent"/> as its first Map event.</summary>
    private void Begin(string mapEvent)
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Seats = MatchSeats.HostVsBot }, new DefinitionId("short_economy")));
        _nav = UiTestHelper.CreateMatchScene(out Node3D created, eventSeed: MapEventStaging.SeedFor(mapEvent));
        _host = created;
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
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
    public void TheCardAndThePlaceFollowAnEventFromItsRumourToItsClose()
    {
        Play(1);
        AssertThat(Card.Visible).IsFalse();

        PlayUntil(events => events.Current != null);
        AssertThat(Card.Visible).IsTrue();
        AssertThat(Card.Clock).StartsWith("begins in ");
        AssertThat(Card.Board).IsNull();
        EventPlace place = PlaceOfEvent();
        AssertThat(place.SignText).Contains(Card.Title);
        AssertThat(place.Prop).IsNull();

        PlayUntil(events => events.Current is { IsOpen: true });
        AssertThat(Card.Clock).StartsWith("closes in ");
        AssertThat(Card.Prize).IsNotEmpty();
        AssertThat(((FillHoldsBoard)Card.Board!).Rows.Count(row => row.Visible)).IsEqual(HoldsNow().Count);
        AssertThat(place.Prop).IsNotNull();

        PlayUntil(events => events.Last != null);
        AssertThat(Card.Task).IsEqual("Nobody came.");
        AssertThat(place.SignText).IsEmpty();
        AssertThat(place.Prop).IsNull();
        _nav.Hud!.Panels.Open(HudPanelTable.Events);
        _nav.Hud.EventDeck.Refresh();
        AssertThat(_nav.Hud.EventDeck.Cards.Count(card => card.IsOver)).IsEqual(Events.Played.Count);
    }

    /// <summary>The Idle finder makes room for the button, which only comes once the match has a deck.</summary>
    [TestCase]
    public async Task TheEventsButtonAndTheIdleFinderStandBesideEachOther()
    {
        Play(1);
        var tree = (SceneTree)Engine.GetMainLoop();
        for (int frame = 0; frame < 3; frame++)
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }

        ArenaHudController hud = _nav.Hud!;
        UiButton button = hud.Panels.ButtonOf(HudPanelTable.Events);
        AssertThat(button.IsVisibleInTree() && hud.Market.Small.Panel.Visible).IsTrue();
        AssertThat(((Control)hud.HudRoot.FindChild("IdleFinder", true, false)).GetGlobalRect().Intersects(button.GetGlobalRect())).IsFalse();
    }

    [TestCase]
    public void AButtonAndARightClickSendTheSelectedWorkersWithGoods()
    {
        PlayUntil(events => events.Current is { IsOpen: true });
        ValueList<HoldView> holds = HoldsNow();
        MatchStaging.SetGoods(_match, _match.LocalSide, [.. holds.Select(hold => new GoodAmount(hold.Good, 10))]);
        EventPlace place = PlaceOfEvent();
        Unit[] workers = [.. Enumerable.Range(0, 2).Select(n => SpawnWorker(place.GlobalPosition + new Vector3(n, 0f, 6f)))];

        _nav.PlayerInput.Selection.SelectSingleUnit(workers[0]);
        ((FillHoldsBoard)Card.Board!).Rows[0].SendButton.InvokeClick();

        Vector3 lastHold = place.Prop!.GetNode<Node3D>($"Barge/Ship/Hold{holds.Count}").GlobalPosition;
        _nav.PlayerInput.Selection.SelectSingleUnit(workers[1]);
        AssertThat(_nav.PlayerInput.EventHintFor(place, lastHold)).Contains(_match.Config.Goods.GetDisplayName(holds[^1].Good));
        _nav.PlayerInput.HandleRightClickTarget(place.GetNode("HitBody"), lastHold, false);

        PlayUntil(_ => HoldsNow()[0].Count > 0 && HoldsNow()[^1].Count > 0);
        AssertThat(((LongBargeProp)place.Prop).CratesIn(0)).IsGreater(0);
        AssertThat(HoldsNow().Skip(1).SkipLast(1).All(hold => hold.Count == 0)).IsTrue();
    }

    /// <summary>A right-click on one of several places sends there, not to the first.</summary>
    [TestCase]
    public void ARightClickSendsWorkersToTheStakeOfThatPlace()
    {
        TearDown();
        Begin("surveyor");
        PlayUntil(events => events.Current is { IsOpen: true });
        EventPlace third = UiTestHelper.FindAllOfType<EventPlaces>(_nav).Single().Places[Events.Current!.Grounds[2]];
        _nav.PlayerInput.Selection.SelectSingleUnit(SpawnWorker(third.GlobalPosition + new Vector3(5f, 0f, 0f)));
        AssertThat(_nav.PlayerInput.EventHintFor(third, third.GlobalPosition)).IsNotEmpty();
        _nav.PlayerInput.HandleRightClickTarget(third.GetNode("HitBody"), third.GlobalPosition, false);

        PlayUntil(events => ((PlantStakesView)events.Current!.Contest!).Stakes[2].IsPlanted);
        AssertThat(((PlantStakesView)Events.Current!.Contest!).Stakes.Select(stake => stake.Holders.Count)).ContainsExactly(0, 0, 1, 0, 0);
        AssertThat(((PlantStakesBoard)Card.Board!).Rows[2].Text).IsEqual(SideNames.Of(_match.LocalSide));
    }

    [TestCase]
    public void ATypedEventSeedCountsForOneMatch()
    {
        TearDown();
        SceneRoutes.EventSeed = 77;
        _match = UiTestHelper.CreateMatchScene(out Node3D created).MatchController;
        _host = created;

        AssertThat(_match.Simulation!.Settings.EventSeed).IsEqual(77);
        AssertThat(SceneRoutes.EventSeed).IsNull();
    }

    [TestCase]
    public void TheEventSeedIsReadOnceTheMatchIsOver()
    {
        Play(1);
        AssertThat(_match.EventSeedOfEnded).IsNull();
        _match.Surrender(SideId.Orange);
        AssertThat(UiTestHelper.FindAllOfType<MatchResultScreen>(_nav).Any(screen => screen.SummaryText.Text.EndsWith($"Event seed: {MapEventStaging.SeedFor("long_barge")}", System.StringComparison.Ordinal))).IsTrue();
    }

    private Unit SpawnWorker(Vector3 position)
    {
        EntityId id = MatchStaging.SpawnUnit(_match, _match.LocalSide, new DefinitionId("worker"), position);
        Play(1);
        return _match.GetUnits(_match.LocalSide).Single(unit => unit.Id == id);
    }

    private ValueList<HoldView> HoldsNow() => ((FillHoldsView)Events.Current!.Contest!).Holds;

    private EventPlace PlaceOfEvent() => UiTestHelper.FindAllOfType<EventPlaces>(_nav).Single().Places[Events.Current!.Grounds[0]];

    private void PlayUntil(System.Func<MapEventsView, bool> isThere)
    {
        for (int second = 0; second < LongestWaitSeconds && !isThere(Events); second++)
        {
            Play(TickRate.TicksPerSecond);
        }

        AssertThat(isThere(Events)).IsTrue();
    }

    private void Play(int ticks)
    {
        _match.RunTicks(ticks);
        Card.Refresh();
    }
}
