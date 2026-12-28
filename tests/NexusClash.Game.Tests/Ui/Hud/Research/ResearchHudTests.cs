using System;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.StudyHall;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Research;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Research;

/// <summary>In Long Combined the player reads the whole tree on one screen, studies and queues by keyboard, and sees at the hall and on the build bar what comes of it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ResearchHudTests
{
    private static readonly DefinitionId _elarans = new("elarans");
    private static readonly DefinitionId _clankers = new("clankers");
    private static readonly DefinitionId _waystations = new("waystations");
    private static readonly DefinitionId _waystation = new("waystation");
    private static readonly DefinitionId _planks = new("planks");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private StagedTechnologies? _staged;

    private ResearchScreen Screen => _nav.Hud!.Research;

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _staged?.Dispose();
        _staged = null;
    }

    [TestCase]
    public async Task AWholeTreeWithAFactionsOwnFitsTheScreenWithoutCuttingAName()
    {
        _staged = new StagedTechnologies(withOwn: true);
        Begin(withRocksAndCliffs: true);
        Open();
        await Frames();

        TechnologyCard[] cards = [.. Screen.Board.Cards];
        AssertThat(cards.Length).IsEqual(StagedTechnologies.Shared + 5);
        AssertThat(Screen.Size.X).IsLessEqual(1280f);
        foreach (TechnologyCard card in cards)
        {
            AssertThat(Screen.Board.GetGlobalRect().Encloses(card.GetGlobalRect())).OverrideFailureMessage($"{card.NameText} is off the board").IsTrue();
            AssertThat(card.IsCut).OverrideFailureMessage($"{card.NameText} is cut").IsFalse();
            AssertThat(cards.Any(other => other != card && other.GetGlobalRect().Intersects(card.GetGlobalRect()))).OverrideFailureMessage($"{card.NameText} is covered").IsFalse();
        }

        AssertThat(Screen.Details.IsCut).IsFalse();
        AssertThat(_nav.Hud!.HudRoot.GetGlobalRect().Encloses(Screen.GetGlobalRect())).IsTrue();
    }

    [TestCase]
    public void ThePlayerPicksStudiesAndQueuesByKeyboardAlone()
    {
        _staged = new StagedTechnologies();
        Begin();
        Building hall = AddHall();
        AssertThat(Screen.HandleKey(Key.Q)).IsFalse();
        Open();
        AssertThat(Screen.IsOpen).IsTrue();
        AssertThat(_nav.Hud!.Notices.Board.IsUrgentOnly).IsTrue();
        AssertThat(GameSettings.From(_nav)!.PanelIn("long_combined", HudPanelTable.Research.Id)).OverrideFailureMessage("The next match would begin with the screen open.").IsNull();

        // No other key gives Orders to Units behind the screen.
        AssertThat(Screen.HandleKey(Key.Q)).IsTrue();
        while (Pick(Key.Up) || Pick(Key.Left))
        {
        }

        AssertThat(Screen.Details.NameText).IsEqual("Swing Crews");
        Press(Key.Down);
        AssertThat(Screen.Details.NameText).IsEqual("Second Seam");
        Press(Key.Enter);
        AssertThat(Screen.NowText).StartsWith("Second Seam");
        Press(Key.Right);
        AssertThat(Screen.Details.NameText).IsEqual("Boiler Houses");

        // It needs Swing Crews, and a Settlement.
        AssertThat(Screen.Details.QueueButton.Interactable).IsFalse();
        MatchStaging.SetTier(_match, SideId.Cyan, 1);
        _match.RunTicks(1);
        Screen.Refresh();
        Press(Key.Space);
        Press(Key.Enter);
        AssertThat(QueueText).IsEqual("Swing Crews, Boiler Houses");
        Press(Key.Down);
        Press(Key.Left);
        AssertThat(Screen.Details.NameText).IsEqual("Waystations");
        Press(Key.Space);
        Press(Key.Left, shift: true);
        AssertThat(QueueText).IsEqual("Swing Crews, Waystations, Boiler Houses");
        Press(Key.Space);
        AssertThat(QueueText).IsEqual("Swing Crews, Boiler Houses");

        Screen.HandleKey(Key.Tab);
        AssertThat(Screen.ShownSide).IsEqual(SideId.Orange);
        AssertThat(Screen.Details.StudyButton.IsVisibleInTree()).IsFalse();
        _nav.GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true });
        AssertThat(Screen.IsOpen).IsFalse();
        AssertThat(_nav.MatchFlow!.IsPaused).IsFalse();
        AssertThat(hall.GetNode<StudyVisuals>("StudyVisuals").IsLit).IsTrue();

        bool Pick(Key key)
        {
            DefinitionId? before = Screen.Picked;
            Screen.HandleKey(key);
            return Screen.Picked != before;
        }
    }

    /// <summary>Nobody closes a way by a slip of the hand: the first press only says what is lost, for the queue too.</summary>
    /// <summary>An action does nothing outside of its context, also where no other one has its key.</summary>
    [TestCase]
    public void WithABuildingInHandOrTheScreenOpenOtherActionsOfTheMatchDoNothing()
    {
        using IDisposable isolated = UiTestHelper.UseIsolatedSettings("user://test_settings_contexts_244.cfg");
        _staged = new StagedTechnologies();
        Begin();
        HumanPlayerInput input = _nav.PlayerInput;
        ControlBindings keys = GameSettings.From(null)!.Bindings;
        keys.Set(GameActions.RearmCombatUnits, [Key.F12]);
        input.Selection.SelectSingleUnit(_match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, _match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 10f)));
        AssertThat(input.HandleHotkey(GameActions.RearmCombatUnits, addHeld: false, _match)).IsTrue();

        BuildingPlacementController placement = _nav.Arena!.PlacementController;
        placement.BeginPlacement(_match.Config.BuildableBy(SideId.Cyan)[0]);
        AssertThat(placement.IsPlacing).IsTrue();
        AssertThat(input.HandleHotkey(GameActions.RearmCombatUnits, addHeld: false, _match)).IsFalse();
        AssertThat(input.HandleHotkey(GameActions.RotatePlacement, addHeld: false, _match)).IsTrue();
        placement.CancelPlacement();

        AssertThat(input.IsLive(GameActions.ShowFlow)).IsTrue();
        Open();
        AssertThat(GameActions.All.Where(input.IsLive).All(action => action.Context is InputContext.Always or InputContext.Research)).IsTrue();
        AssertThat(input.HandleHotkey(GameActions.SelectCombatUnits, addHeld: false, _match)).IsFalse();
        Close();
        AssertThat(input.IsLive(GameActions.ShowFlow)).IsTrue();
    }

    [TestCase]
    public void AForkAsksBeforeItClosesTheOtherWay()
    {
        _staged = new StagedTechnologies();
        Begin(withRocksAndCliffs: true);
        AddHall();
        MatchStaging.SetTier(_match, SideId.Cyan, 2);
        _match.RunTicks(1);
        Open();
        Screen.PickTechnology(new DefinitionId("cargo_balloons"));
        AssertThat(Screen.Details.NeedsText).Contains("this or Buried Pipes, never both");
        Press(Key.Space);
        AssertThat(Screen.Details.StateText).IsEqual("This closes Buried Pipes to you for good");
        AssertThat(Screen.NowText).IsEqual("Nothing is being studied");
        Press(Key.Space);
        AssertThat(Screen.IsOpen).IsTrue();
        AssertThat(Screen.IsAsking).IsFalse();

        // What it needs has no fork, and then the hall takes the first of them.
        Press(Key.Space);
        Press(Key.Enter);
        AssertThat(QueueText).IsEqual("Cliff Hoists, Cargo Balloons");
        AssertThat(Screen.Board.Cards.First(card => card.NameText == "Buried Pipes").MarkText).IsNotEqual("✕");

        _match.Simulation!.StageTechnologies(SideId.Cyan, new DefinitionId("swing_crews"));
        _match.RunTicks(1);
        Screen.PickTechnology(new DefinitionId("wind_and_water"));
        Press(Key.Enter);
        Press(Key.Enter);
        AssertThat(Screen.Board.Cards.First(card => card.NameText == "Boiler Houses").MarkText).IsEqual("✕");
        Screen.PickTechnology(new DefinitionId("boiler_houses"));
        AssertThat(Screen.Details.StateText).IsEqual("Closed for good: you went for Wind and Water");
        AssertThat(Screen.Details.StudyButton.Interactable || Screen.Details.QueueButton.Interactable).IsFalse();
    }

    [TestCase]
    public void TheTreeShowsHowFarABreakthroughIsAndWhatItSaves()
    {
        _staged = new StagedTechnologies();
        Begin();
        Lose(2);
        Open();
        Screen.PickTechnology(new DefinitionId("tame_guardians"));
        TechnologyCard card = Screen.Board.Cards.First(card => card.NameText == "Tame Guardians");
        AssertThat(card.DeedShare).IsEqual(0.5f);
        AssertThat(Screen.Details.CheaperText).EndsWith("(2 of 4)");

        int before = int.Parse(card.MarkText);
        Lose(2);
        Screen.Refresh();
        AssertThat(int.Parse(card.MarkText)).IsLess(before);
        AssertThat(card.DeedShare).IsEqual(0f);
        AssertThat(Screen.Details.CheaperText).IsEqual("You have its Breakthrough");
        AssertThat(_nav.Hud!.NewsNotice.Button.Text).StartsWith("A Breakthrough: ");
    }

    private void Lose(int count)
    {
        DefinitionId worker = _match.Config!.UnitsOf(SideId.Cyan).First(unit => unit.CanGather).DefinitionId;
        for (int i = 0; i < count; i++)
        {
            Give(MatchOrder.DebugDestroy(SideId.Cyan, MatchStaging.SpawnUnit(_match, SideId.Cyan, worker, _match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 9f))));
        }

        _match.RunTicks(1);
    }

    [TestCase]
    public void WhatIsLearnedOpensItsCardAndTheHallAndANoticeTellOfIt()
    {
        Begin();
        Building hall = AddHall();
        StudyVisuals visuals = hall.GetNode<StudyVisuals>("StudyVisuals");
        AssertThat(visuals.IsLit).IsFalse();
        BuildCard card = CardOf(_waystation);
        AssertThat(card.LockText).IsEqual("Waystations");
        AssertThat(_match.LockTextOf(SideId.Cyan, _waystation, true)).IsEqual("Needs Waystations");

        Give(MatchOrder.Study(SideId.Cyan, hall.Id, _waystations));
        MatchStaging.AddGoods(_match, hall.Id, StoreRole.InTray, [new GoodAmount(_planks, 2)]);
        _match.RunTicks(1);
        AssertThat(Select(hall).StudyBar.TitleText).StartsWith("Waystations: 0 of");
        AssertThat(visuals.ShownReaders).IsEqual(2);
        _nav.Hud!._Process(0.0);
        Select(hall).StudyBar.Button.InvokeClick();
        AssertThat(Screen.IsOpen).IsTrue();
        AssertThat(Screen.Details.NameText).IsEqual("Waystations");
        Close();

        _match.Simulation!.StageKnowledge(hall.Id, 1000f);
        _match.RunTicks(2 * TickRate.TicksPerSecond);
        AssertThat(_nav.Hud.NewsNotice.Button.Text).IsEqual("You know Waystations now");
        AssertThat(visuals.IsRinging).IsTrue();
        AssertThat(CardOf(_waystation).LockText).IsEmpty();
    }

    [TestCase]
    public void OfARivalTheScreenHasTotalsAndOnlyTheNamesEverybodyHears()
    {
        _staged = new StagedTechnologies();
        Begin();
        _match.Simulation!.StageTechnologies(SideId.Orange, new DefinitionId("swing_crews"), new DefinitionId("boiler_houses"));
        _match.RunTicks(1);
        Open();
        Screen.ShowSide(SideId.Orange);

        AssertThat(Screen.Board.Cards.Select(card => card.NameText)).ContainsExactly("Boiler Houses");
        AssertThat(Screen.Board.Texts.Count(text => text == "1 known")).IsEqual(2);
        AssertThat(Screen.Board.Texts).Contains("2 known");
    }

    [TestCase]
    public void ASpectatorReadsTheNotesOfAllAndIsNotSpokenToAsTheirPlayer()
    {
        _staged = new StagedTechnologies();
        Begin(seats: MatchSeats.BotVsBot);
        _match.Simulation!.StageTechnologies(SideId.Orange, new DefinitionId("swing_crews"), new DefinitionId("boiler_houses"));
        _match.RunTicks(1);
        Open();
        Press(Key.Tab);
        Screen.PickTechnology(new DefinitionId("wind_and_water"));

        AssertThat(Screen.ShownSide).IsEqual(SideId.Orange);
        AssertThat(Screen.Tabs.Select(tab => tab.Text)).NotContains("You");
        AssertThat(Screen.Details.StateText).IsEqual("Closed for good: Orange went for Boiler Houses");
        AssertThat(Screen.Details.StudyButton.IsVisibleInTree()).IsFalse();
    }

    private void Open()
    {
        AssertThat(UiTestHelper.OpenPanel(_nav, HudPanelTable.Research)).IsTrue();
        _nav.Hud!._Process(0.0);
    }

    private void Close() => _nav.Hud!.Panels.Close(HudPanelTable.Research);

    private string QueueText => Screen.NowText.Split("Next: ").Last();

    /// <summary>With <paramref name="withRocksAndCliffs"/> the whole tree is shown: what is for those isn't in it on a Map without any.</summary>
    private void Begin(bool withRocksAndCliffs = false, MatchSeats? seats = null)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Factions = [_elarans, _clankers] }, new DefinitionId("long_combined"));
        MapSettings map = settings.Fit(settings.Map);
        settings = settings with { Seats = seats ?? settings.Seats };
        SceneRoutes.UseMatchSettings(settings with { Map = withRocksAndCliffs ? map with { ObstacleDensity = 70, ElevationLevels = 1, ElevationCoverage = 40 } : map });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }

    /// <summary>A hall with a whole crew at its desks.</summary>
    private Building AddHall()
    {
        Vector3 at = _match.PlayerHq!.GlobalPosition + new Vector3(12f, 0f, 8f) * (_match.PlayerHq.GlobalPosition.X < 0f ? 1f : -1f);
        EntityId id = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("study_hall"), at);
        DefinitionId worker = _match.Config!.UnitsOf(SideId.Cyan).First(unit => unit.CanGather).DefinitionId;
        EntityId[] crew = [.. Enumerable.Range(0, 2).Select(i => MatchStaging.SpawnUnit(_match, SideId.Cyan, worker, at + new Vector3(i, 0f, 3f)))];
        Give(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, crew, id));
        _match.RunTicks(8 * TickRate.TicksPerSecond);
        AssertThat(_match.TryGetBuilding(id, out Building? hall)).IsTrue();
        return hall!;
    }

    private void Give(MatchOrder order) => _match.Submit(order, outcome => AssertThat(outcome.Succeeded).OverrideFailureMessage($"{order.Kind}: {outcome.Rejection}").IsTrue());

    private void Press(Key key, bool shift = false)
    {
        Screen.HandleKey(key, shift);
        _match.RunTicks(1);
        Screen.Refresh();
    }

    private BuildCard CardOf(DefinitionId building)
    {
        BuildBarView bar = _nav.Hud!.BuildBar;
        bar.ShowPage(_match.Config.BuildMenuOf(SideId.Cyan).PageOf(building));
        _nav.Hud.RefreshBuildMenuVisuals();
        return bar.Cards.First(card => card.Type == building);
    }

    private SelectionPanelView Select(Building building)
    {
        _nav.PlayerInput.Selection.SelectSingleBuilding(building);
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel;
    }

    private static async Task Frames()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        for (int i = 0; i < 3; i++)
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
    }
}
