using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.Shelter;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Weather;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Weather;

/// <summary>In a mode with a Weather cycle the player sees what comes, rings the bell and is told how it went; other modes show nothing of it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class WeatherHudTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void ThePlayerCallsEverybodyInDuringTheOmenAndIsToldHowTheStormWent()
    {
        Begin("long_combined");
        Building hq = _match.PlayerHq!;
        EntityId shelter = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("shelter"), hq.GlobalPosition + ((Vector3.Zero - hq.GlobalPosition).Normalized() * 9f));
        WeatherPanel panel = _nav.Hud!.Weather;
        MatchStaging.SetWeather(_match, WeatherPhase.Calm, 100f);
        AssertThat(panel.PhaseText).IsEqual("Calm");
        AssertThat(panel.Board.Visible).IsFalse();
        AssertThat(_nav.StormWeather!.Air).IsNull();

        MatchStaging.SetWeather(_match, WeatherPhase.Omen, 60f);
        int people = _match.GetUnits(SideId.Cyan).Count;
        StormBoard board = panel.Board;
        AssertThat(panel.PhaseText).IsEqual("Omen");
        AssertThat(board.Outside).IsEqual($"{people}");
        Node3D omen = _nav.StormWeather.Air!;
        AssertThat(omen).IsNotNull();
        AssertThat(_match.TryGetBuilding(shelter, out Building? node)).IsTrue();
        _nav.PlayerInput.Selection.ReplaceWithUnits(_match.GetUnits(SideId.Cyan).ToList());
        AssertThat(_nav.PlayerInput.ShelterHintFor(node)).Contains("shelter in the");

        board.BellButton.InvokeClick();
        _match.RunTicks(40 * TickRate.TicksPerSecond);
        AssertThat(board.Outside).IsEqual("0");
        AssertThat(board.BellButton.Text).IsEqual("All-clear");
        _nav.PlayerInput.Selection.SelectSingleBuilding(node!);
        SelectionPanelView selected = _nav.Hud.SelectionView;
        selected.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        InteriorView inside = node!.ShownDetail!.Interior!;
        AssertThat(selected.CrewText).Contains($"Sheltering {inside.Units.Count}/{inside.ShelterPlaces}");

        _match.RunTicks(20 * TickRate.TicksPerSecond);
        AssertThat(panel.PhaseText).IsEqual("Storm");
        AssertThat(_nav.StormWeather.Air).IsNotSame(omen);
        AssertThat(node.GetNode<ShelterVisuals>("ShelterVisuals").IsShut).IsTrue();

        MatchStaging.SetWeather(_match, WeatherPhase.Storm, 1f);
        _match.RunTicks(3 * TickRate.TicksPerSecond);
        AssertThat(panel.Board.Visible).IsFalse();
        AssertThat(_nav.Hud.TierNotice.IsVisible).IsTrue();
        AssertThat(_nav.Hud.TierNotice.Button.Text).Contains("Nobody was left outside");
    }

    [TestCase("short_combat")]
    [TestCase("short_economy")]
    public void AModeWithoutACycleShowsNothingOfIt(string mode)
    {
        Begin(mode);
        _match.RunTicks(5);

        AssertThat(_match.LastView!.Weather).IsNull();
        AssertThat(_nav.Hud!.Weather.Pill.Visible).IsFalse();
        AssertThat(_nav.Hud.Weather.Board.Visible).IsFalse();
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
