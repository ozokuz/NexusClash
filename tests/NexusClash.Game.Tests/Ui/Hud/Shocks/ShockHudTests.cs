using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.Ui.Screens;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Shocks;

/// <summary>Shocks from the player's side: the forecast and paying to read it, Cover by its button, and the Map while one lasts.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ShockHudTests
{
    private const int MostSeconds = 120;

    private IDisposable? _early;
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    private ForecastBar Bar => _nav.Hud!.Deals.Forecast;

    private ShocksView Shocks => _match.LastView!.Shocks!;

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        _early?.Dispose();
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void TheForecastIsReadAndABuildingCoveredByTheirButtons()
    {
        Start("forest_world");
        Building station = AddStation("wood_station", new Vector3(0f, 0f, 12f));
        CoverBar cover = _nav.Hud!.SelectionView.CoverBar;
        _nav.Hud.Deals.Refresh();
        AssertThat(Bar.Visible).IsFalse();

        RunUntil(() => Shocks.Forecast != null);
        _nav.Hud.Panels.Open(HudPanelTable.Forecasts);
        _nav.Hud.Deals.Refresh();
        AssertThat(Bar.ForecastText).IsNotEmpty();
        AssertThat(Shocks.Forecast!.IsHard).IsNull();
        Bar.ReadButton.InvokeClick();
        _match.RunTicks(1);
        _nav.Hud.Deals.Refresh();
        AssertThat(Shocks.Forecast!.IsHard).IsNotNull();
        AssertThat(Bar.KnownText).Contains(ShockText.Strength(Shocks.Forecast.IsHard!.Value));
        AssertThat(Bar.ReadButton.Visible).IsFalse();

        cover.Refresh(ViewOf(station), _match);
        AssertThat(cover.StatusText).IsNotEmpty();
        cover.PriceButtons.First(button => button.Interactable).InvokeClick();
        _match.RunTicks(1);
        cover.Refresh(ViewOf(station), _match);
        AssertThat(cover.StatusText).IsEmpty();
        AssertThat(_match.LastView!.Cards.Count(card => card.Target.Building == station.Id && card.Card == _match.Definitions!.ModeOrDefault(_match.Config.Mode).Economy!.Shocks!.Cover.Id)).IsEqual(1);
    }

    /// <summary>Each world has light and weather of its own while its shock lasts, and an icon over each building it slows that isn't Covered; after it, all is as before.</summary>
    [TestCase("forest_world", "wood_station")]
    [TestCase("mineral_planet", "ice_station")]
    public void TheMapShowsAShockWhileItLasts(string world, string slowed)
    {
        Start(world);
        Building station = AddStation(slowed, new Vector3(0f, 0f, 12f));
        AddStation("ore_station", new Vector3(8f, 0f, 12f));
        ShockWeather weather = _nav.ShockWeather!;
        DirectionalLight3D sun = _nav.Arena!.Environment.DirectionalLight;
        (Color Color, float Energy) before = (sun.LightColor, sun.LightEnergy);
        AssertThat(weather.Weather).IsNull();

        RunUntil(() => Shocks.Current != null);
        weather.Advance(10f);
        AssertThat(weather.Weather).IsNotNull();
        AssertThat(sun.LightColor).IsNotEqual(before.Color);
        AssertThat(weather.MarkCount).IsEqual(1);
        CoverBar cover = _nav.Hud!.SelectionView.CoverBar;
        cover.Refresh(ViewOf(station), _match);
        cover.PriceButtons.First(button => button.Interactable).InvokeClick();
        _match.RunTicks(2);
        AssertThat(weather.MarkCount).IsEqual(0);

        RunUntil(() => Shocks.Current == null);
        weather.Advance(10f);
        AssertThat(weather.Weather).IsNull();
        AssertThat((sun.LightColor, sun.LightEnergy)).IsEqual((before.Color, before.Energy));
    }

    private void Start(string world)
    {
        _early = EarlyEvents.Install();
        MatchSettings settings = MatchSettings.Default with { MapSeed = 4242, Seats = MatchSeats.HostVsBot, Environment = new DefinitionId(world) };
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(settings, new DefinitionId("short_economy")));
        _nav = UiTestHelper.CreateMatchScene(out Node3D created, eventSeed: 2);
        _host = created;
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        AssertThat(_match.Config.PlayedEnvironment.Id).IsEqual(world);
        MatchStaging.SetGoods(_match, _match.LocalSide, [new GoodAmount(new DefinitionId("planks"), 20), new GoodAmount(new DefinitionId("stone"), 20)]);
        _match.RunTicks(2);
    }

    private Building AddStation(string definition, Vector3 offset)
    {
        Vector3 at = _nav.Arena!.PlayerHq.GlobalPosition + offset;
        EntityId id = _match.Simulation!.AddBuilding(_match.LocalSide, new DefinitionId(definition), at.ToNumerics());
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(id, out Building? building)).IsTrue();
        return building!;
    }

    private BuildingView ViewOf(Building building)
    {
        AssertThat(_match.LastView!.TryGetBuilding(building.Id, out BuildingView view)).IsTrue();
        return view;
    }

    private void RunUntil(Func<bool> isReached)
    {
        for (int second = 0; second < MostSeconds && !isReached(); second++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
        }

        AssertThat(isReached()).IsTrue();
    }
}
