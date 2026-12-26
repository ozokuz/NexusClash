using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Weather;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Research;

/// <summary>What research in Survival, Exploration and Statecraft opens has its buttons at the building it is done at, and shows on the Map.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SettlementHudTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void RationsAreChosenAtTheHqAndStandOnASignAtItsDoor()
    {
        Begin("ration_cards");
        Building hq = _match.PlayerHq!;
        SettlementBar bar = Select(hq);
        AssertThat(bar.Actions.Select(action => action.Text)).ContainsExactly("Short", "Normal", "Feast");

        bar.ButtonOf(0).InvokeClick();
        _match.RunTicks(1);

        AssertThat(Select(hq).StatusText).IsEqual("Rations: Short");
        AssertThat(hq.WorkSigns!.ShownRations).IsEqual(0);
    }

    [TestCase]
    public void ACellarIsDugAtItsBuildingAndItsHatchShutsForTheStorm()
    {
        Begin("storm_cellars");
        Building hq = _match.PlayerHq!;
        SettlementBar bar = Select(hq);
        AssertThat(bar.Actions.Single().Text).IsEqual("Dig a cellar");
        bar.ButtonOf(0).InvokeClick();
        _match.RunTicks(1);
        AssertThat(Select(hq).StatusText).StartsWith("People dig a cellar");
        AssertThat(Select(hq).Actions.Count).IsEqual(0);

        _match.RunTicks(31 * TickRate.TicksPerSecond);
        AssertThat(hq.Cellar!.IsShut).IsFalse();
        MatchStaging.SetWeather(_match, WeatherPhase.Storm, 60f);
        _match.RunTicks(1);
        AssertThat(hq.Cellar.IsShut).IsTrue();
    }

    private void Begin(params string[] technologies)
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Factions = [new("elarans"), new("clankers")] }, new DefinitionId("long_combined")));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.Simulation!.StageTechnologies(SideId.Cyan, [.. technologies.Select(id => new DefinitionId(id))]);
        _match.RunTicks(1);
    }

    private SettlementBar Select(Building building)
    {
        _nav.PlayerInput.Selection.SelectSingleBuilding(building);
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel.SettlementBar;
    }
}
