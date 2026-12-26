using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.BorderStone;
using NexusClash.Entities.Buildings.GreatDome;
using NexusClash.Entities.Buildings.SoundingLine;
using NexusClash.Entities.Buildings.StormCatchers;
using NexusClash.Entities.Buildings.StormweedField;
using NexusClash.Entities.Buildings.WeatherEngine;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.IdleFinder;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using NexusClash.World.Borders;
using NexusClash.World.Wounded;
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

    [TestCase]
    public void ABasinShowsThatItIsFullAndItsButtonSendsSomebodyToEmptyIt()
    {
        Begin("storm_catchers");
        Building basin = Add("storm_basin");
        CatcherVisuals visuals = basin.GetNode<CatcherVisuals>("CatcherVisuals");
        AssertThat(Select(basin).Actions.Count).IsEqual(0);
        AssertThat(visuals.IsFull).IsFalse();

        MatchStaging.SetWeather(_match, WeatherPhase.Storm, 0f);
        _match.RunTicks(80 * TickRate.TicksPerSecond);
        AssertThat(visuals.IsFull).IsTrue();
        AssertThat(Select(basin).StatusText).Contains("Water");
        Select(basin).ButtonOf(0).InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.LastView!.Units.Any(unit => unit.Detail?.Activity.Kind == UnitActivityKind.EmptyingCatcher)).IsTrue();
    }

    [TestCase]
    public void AFieldShowsWhenItsCropIsRipeAndForHowLong()
    {
        Begin("storm_harvest");
        Building field = Add("stormweed_field");
        CropVisuals visuals = field.GetNode<CropVisuals>("CropVisuals");
        _match.RunTicks(1);
        AssertThat(visuals.Shown).IsEqual(CropStage.Sown);
        MatchStaging.SetWeather(_match, WeatherPhase.Storm, 40f);
        _match.RunTicks(30 * TickRate.TicksPerSecond);
        AssertThat(visuals.Shown).IsEqual(CropStage.Growing);
        _match.RunTicks(11 * TickRate.TicksPerSecond);
        AssertThat(visuals.Shown).IsEqual(CropStage.Ripe);
        AssertThat(Select(field).StatusText).StartsWith("Ripe: bring the Stormweed in");
    }

    [TestCase]
    public void ASoundingLineMarksWhatItHearsAndItsButtonDigsItOpen()
    {
        Begin("sounding_line");
        Building line = Add("sounding_line");
        SoundingVisuals visuals = line.GetNode<SoundingVisuals>("SoundingVisuals");
        AssertThat(Select(line).Actions.Count).IsEqual(0);
        _match.Submit(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [.. _match.GetUnits(SideId.Cyan).Take(2).Select(unit => unit.Id)], line.Id));
        for (int i = 0; i < 130 && visuals.Markers.Count == 0; i++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
        }

        AssertThat(visuals.Markers.Count).IsGreater(0);
        SettlementBar bar = Select(line);
        AssertThat(bar.StatusText).Contains("heard");
        bar.ButtonOf(0).InvokeClick();
        _match.RunTicks(1);
        AssertThat(Select(line).StatusText).Contains("digs");
        AssertThat(Select(line).Actions[0].IsOn).IsTrue();
    }

    [TestCase]
    public void ABorderLiesOnTheGroundAndItsStonesGlowWhenARivalCrossesIt()
    {
        Begin("border_stones");
        BorderViews drawn = UiTestHelper.FindAllOfType<BorderViews>(_nav).Single();
        BorderVisuals stone = Add("border_stone").GetNode<BorderVisuals>("BorderVisuals");
        AssertThat(drawn.Multimesh.InstanceCount).IsEqual(0);
        Add("border_stone", 9f, 14f);
        AssertThat(drawn.Multimesh.InstanceCount).IsGreater(1);
        AssertThat(stone.IsLit).IsFalse();

        BorderStretch line = drawn.Shown.Single().Stretches.Single();
        System.Numerics.Vector3 middle = (line.From + line.To) * 0.5f;
        System.Numerics.Vector3 across = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(line.To.Z - line.From.Z, 0f, line.From.X - line.To.X)) * 3f;
        EntityId rival = _match.Simulation!.SpawnUnit(SideId.Orange, _match.Simulation.Units.First(unit => unit.Side == SideId.Orange).Definition, middle + across);
        _match.Submit(MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Orange, [rival], middle - across, 1f, 0f));
        _match.RunTicks(4 * TickRate.TicksPerSecond);
        AssertThat(stone.IsLit).IsTrue();
    }

    [TestCase]
    public void TheHqCallsTheLevyOnceAndAPitchforkStandsAtItsDoorMeanwhile()
    {
        Begin("citizen_levy");
        Building hq = _match.PlayerHq!;
        SettlementBar bar = Select(hq);
        AssertThat(bar.Actions.Single().Text).IsEqual("Call the levy");
        bar.ButtonOf(0).InvokeClick();
        _match.RunTicks(1);
        AssertThat(Select(hq).StatusText).StartsWith("The Workers fight");
        AssertThat(hq.WorkSigns!.IsLevyShown).IsTrue();

        _match.RunTicks(121 * TickRate.TicksPerSecond);
        AssertThat(hq.WorkSigns.IsLevyShown).IsFalse();
        AssertThat(Select(hq).Actions.Single().Warning).IsNotNull();
    }

    [TestCase]
    public void AGatePostsAFighterAndRelievesIt()
    {
        Begin("standing_army");
        Building gate = Add("road_gate");
        _match.Simulation!.SpawnUnit(SideId.Cyan, new DefinitionId("guard"), OpenGround.Near(_match, gate.GlobalPosition + new Vector3(4f, 0f, 0f), 1f).ToNumerics());
        _match.RunTicks(1);
        SettlementBar bar = Select(gate);
        AssertThat(bar.Actions.Select(action => action.Text)).ContainsExactly("Post a fighter");
        bar.ButtonOf(0).InvokeClick();
        _match.RunTicks(1);
        AssertThat(Select(gate).StatusText).StartsWith("1 of 4");
        AssertThat(gate.WorkSigns!.IsPostShown).IsTrue();

        Select(gate).ButtonOf(1).InvokeClick();
        _match.RunTicks(1);
        AssertThat(gate.WorkSigns.IsPostShown).IsFalse();
    }

    [TestCase]
    public void ALeverOfTheWeatherEngineStaysDownUnderItsCloudAndTheMinimapShadesTheWorseHalf()
    {
        Begin("weather_engine");
        Building engine = Add("weather_engine");
        WeatherEngineVisuals visuals = engine.GetNode<WeatherEngineVisuals>("WeatherEngineVisuals");
        AssertThat(Select(engine).Actions.All(action => action.Warning != null)).IsTrue();
        Add("pylon", 9f, 5f);
        MatchStaging.AddGoods(_match, Add("generator_large", 9f, 10f).Id, StoreRole.InTray, [new GoodAmount(new DefinitionId("coal"), 10)]);
        _match.RunTicks(3 * TickRate.TicksPerSecond);

        SettlementBar bar = Select(engine);
        AssertThat(bar.Actions.Select(action => action.Text)).ContainsExactly("Storm now", "Hold back", "Worse: upper", "Worse: lower", "Worse: left", "Worse: right");
        AssertThat(visuals.HasCloud).IsFalse();
        bar.ButtonOf(2).InvokeClick();
        _match.RunTicks(1);

        AssertThat(visuals.HasCloud && visuals.IsDown(WeatherLever.WorseNorth) && !visuals.IsDown(WeatherLever.Now)).IsTrue();
        AssertThat(Select(engine).StatusText).Contains("upper half");
        _nav.Hud!.Minimap.RefreshNow(_match);
        Rect2 part = MinimapHalves.PartOf(_match.LastView!.Weather!.WorseHalves, _nav.Hud.Minimap.UpHeadingDegrees);
        AssertThat(part).IsEqual(new Rect2(0f, 0.5f, 1f, 0.5f));
    }

    /// <summary>What is done under the dome can be seen: near the camera most of it is gone.</summary>
    [TestCase]
    public void TheDomeShutsItsGatesForAStormShowsItsBrokenGlassAndHidesNobodyUnderIt()
    {
        Begin("great_dome");
        Building dome = Add("great_dome", 12f, 0f);
        GreatDomeVisuals visuals = dome.GetNode<GreatDomeVisuals>("GreatDomeVisuals");
        Add("pylon", 9f, 5f);
        MatchStaging.AddGoods(_match, Add("generator_large", 9f, 10f).Id, StoreRole.InTray, [new GoodAmount(new DefinitionId("coal"), 10)]);
        _match.RunTicks(3 * TickRate.TicksPerSecond);
        AssertThat(visuals.AreGatesShut).IsFalse();
        MatchStaging.SetWeather(_match, WeatherPhase.Storm, 60f);
        _match.RunTicks(1);
        AssertThat(visuals.IsWhole && visuals.AreGatesShut).IsTrue();
        AssertThat(Select(dome).StatusText).IsEqual("No Storm gets in here");

        MatchStaging.Damage(_match, dome.Id, 304);
        _match.RunTicks(1);
        AssertThat(!visuals.IsWhole && !visuals.AreGatesShut).IsTrue();

        NearCameraFade fade = dome.GetNode<NearCameraFade>("NearCameraFade");
        Camera3D camera = dome.GetViewport().GetCamera3D();
        camera.GlobalPosition = dome.GlobalPosition + new Vector3(0f, 40f, 0f);
        fade._Process(0d);
        AssertThat(fade.Faded).IsEqual(0f);
        camera.GlobalPosition = dome.GlobalPosition + new Vector3(0f, 14f, 0f);
        fade._Process(0d);
        AssertThat(fade.Faded).IsGreater(0.5f);
    }

    /// <summary>The button by the Idle counts sends who has nothing to do, and the one who fell hangs on a stretcher behind them.</summary>
    [TestCase]
    public void TheWoundedLieOnTheMapUntilTheirButtonSendsWorkersWithAStretcher()
    {
        Begin("stretcher_teams");
        Add("field_camp", 12f, 0f);
        Vector3 place = OpenGround.Near(_match, _match.PlayerHq!.GlobalPosition + new Vector3(14f, 0f, 8f), 2f);
        EntityId fallen = MatchStaging.SpawnUnit(_match, SideId.Cyan, new DefinitionId("human_worker"), place);
        MatchStaging.Hurt(_match, fallen, 0);
        _match.RunTicks(1);
        WoundedViews wounded = WoundedViews.FindFor(_match)!;
        wounded.Refresh();
        AssertThat(!wounded.Shown[fallen].IsOnStretcher && wounded.Shown[fallen].CountdownText.EndsWith(" s")).IsTrue();

        MatchStaging.SpawnUnit(_match, SideId.Cyan, new DefinitionId("human_worker"), place + new Vector3(2f, 0f, 0f));
        _match.RunTicks(1);
        IdleFinderView finder = _nav.Hud!.IdleFinder;
        finder.Refresh();
        AssertThat(finder.Wounded.Button.Visible && finder.Wounded.CountText == "1").IsTrue();
        finder.Wounded.Button.InvokeClick();
        _match.RunTicks(TickRate.TicksPerSecond);
        finder.Refresh();
        AssertThat(finder.Wounded.Button.Interactable).IsFalse();
        wounded.Refresh();
        AssertThat(wounded.Shown[fallen].IsOnStretcher).IsTrue();
        AssertThat(wounded.Shown[fallen].CountdownText).IsEmpty();
    }

    private Building Add(string building, float x = 9f, float z = 0f)
    {
        EntityId id = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId(building), OpenGround.Near(_match, _match.PlayerHq!.GlobalPosition + new Vector3(x, 0f, z), 2f));
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(id, out Building? added)).IsTrue();
        return added!;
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
