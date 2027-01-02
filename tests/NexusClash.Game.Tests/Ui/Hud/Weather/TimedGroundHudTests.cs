using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Weather;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Weather;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Weather;

/// <summary>Where ground opens and closes by a clock, the player sees how it is and what comes next, and puts a building on stilts.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class TimedGroundHudTests
{
    private const int Low = 2;

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    /// <summary>Without a Weather the clock of the ground stands alone: no Omen, no bell.</summary>
    [TestCase]
    public void TheTideIsReadOnTheHudAndSeenOnTheGround()
    {
        Begin("short_combat");
        WeatherPanel panel = _nav.Hud!.Weather;
        TimedGroundView ground = _nav.GetNode<TimedGroundView>("MatchSystems/TimedGround");
        MatchStaging.SetTimedGround(_match, 0, 20f);
        AssertThat(panel.GroundText).IsEqual("The mud is dry: Water comes 0:20");
        AssertThat(ground.IsCovered(Low)).IsFalse();

        _match.RunTicks(21 * TickRate.TicksPerSecond);

        AssertThat(panel.GroundText).Contains("High water: Water goes");
        AssertThat(ground.IsCovered(Low)).IsTrue();
        AssertThat(panel.Board.Visible).IsFalse();
    }

    /// <summary>In Long Combined the same panel shows the Weather too, and what floods the ground goes by its own name.</summary>
    [TestCase]
    public void AFloodHasItsNameAndABuildingInTheMudGetsStilts()
    {
        Begin("long_combined");
        WeatherPanel panel = _nav.Hud!.Weather;
        Building hut = MudHut();
        _nav.PlayerInput.Selection.SelectSingleBuilding(hut);
        SelectionPanelView selected = _nav.Hud.SelectionView;
        selected.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        AssertThat(selected.WorkshopBar.StiltsButton.Visible).IsTrue();

        selected.WorkshopBar.StiltsButton.InvokeClick();
        _match.RunTicks(1);
        selected.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        AssertThat(selected.WorkshopBar.StiltsButton.Visible).IsFalse();

        MatchStaging.SetWeather(_match, WeatherPhase.Storm, 60f);
        AssertThat(panel.PhaseText).IsEqual("Storm");
        AssertThat(panel.GroundText).StartsWith("King Tide");
    }

    private Building MudHut()
    {
        MapTerrain terrain = _match.Map!.Terrain;
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        Vector3 mud = Enumerable.Range(0, terrain.CellCount).Where(cell => terrain.MarkAt(cell) == Low).Select(cell => terrain.CellCenter(cell)).Where(at => IsAllMud(terrain, at)).Select(at => new Vector3(at.X, at.Y, at.Z)).MinBy(at => at.DistanceSquaredTo(hq));
        EntityId id = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("depot"), mud);
        MatchStaging.AddGoods(_match, id, Simulation.Goods.StoreRole.Depot, [new(new DefinitionId("planks"), 50)]);
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(id, out Building? hut)).IsTrue();
        return hut!;
    }

    private static bool IsAllMud(MapTerrain terrain, System.Numerics.Vector3 at) =>
        Enumerable.Range(-4, 9).All(x => Enumerable.Range(-4, 9).All(z => terrain.MarkAt(at + new System.Numerics.Vector3(x, 0f, z)) == Low));

    private void Begin(string mode)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId(mode)) with { Environment = new DefinitionId("drowned_moor") };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }
}
