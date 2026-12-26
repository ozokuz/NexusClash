using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.Infirmary;
using NexusClash.Entities.Buildings.RoadGate;
using NexusClash.Entities.Buildings.Watchtower;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>In Long Combined the player sees who lies in an Infirmary, hears of enemies from a Watchtower, and works a Road Gate.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PostHudTests
{
    private static readonly DefinitionId _elarans = new("elarans");
    private static readonly DefinitionId _clankers = new("clankers");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void TheHurtLieInTheInfirmaryAndThePlayerSaysWhoGetsTheMedicineFirst()
    {
        Begin();
        Building infirmary = AddManned("infirmary");
        EntityId hurt = MatchStaging.SpawnUnit(_match, SideId.Cyan, _match.GetUnits(SideId.Cyan)[0].Type, infirmary.GlobalPosition + new Vector3(0f, 0f, 3f));
        MatchStaging.Hurt(_match, hurt, 10);
        RunUntil(() => ViewOf(infirmary).Detail!.Interior!.Units.Any(unit => unit.HurtSeconds != null));

        CareVisuals visuals = infirmary.GetNode<CareVisuals>("CareVisuals");
        AssertThat(visuals.IsLit).IsTrue();
        AssertThat(visuals.ShownPatients).IsEqual(1);
        SelectionPanelView panel = Select(infirmary);
        AssertThat(panel.CrewText).StartsWith("Crew 1/1");
        AssertThat(panel.PostBar.TitleText).Contains("1/8");

        panel.PostBar.Button.InvokeClick();
        _match.RunTicks(1);
        AssertThat(ViewOf(infirmary).Detail!.Care!.WorkersFirst).IsEqual(true);
    }

    [TestCase]
    public void AWatchtowerRingsAndTheNoticeAndTheMinimapSayWhere()
    {
        Begin();
        Building tower = AddManned("watchtower");
        AssertThat(_nav.Hud!.TheftNotice.IsVisible).IsFalse();
        MatchStaging.SpawnUnit(_match, SideId.Orange, _match.Config!.UnitsOf(SideId.Orange).First(unit => unit.IsCombatUnit).DefinitionId, tower.GlobalPosition + new Vector3(0f, 0f, 12f));
        _match.RunTicks(10);

        AssertThat(_nav.Hud.TheftNotice.Button.Text).Contains("sees an enemy");
        AssertThat(_nav.Hud.Minimap.PingAt.HasValue).IsTrue();
        AssertThat(tower.GetNode<WatchVisuals>("WatchVisuals").IsRinging).IsTrue();
    }

    [TestCase]
    public void ThePlayerLeavesAGateOpenForEverybody()
    {
        Begin();
        Building gate = AddManned("road_gate");
        GateVisuals visuals = gate.GetNode<GateVisuals>("GateVisuals");
        AssertThat(visuals.IsShut).IsTrue();

        Select(gate).PostBar.Button.InvokeClick();
        _match.RunTicks(2);
        AssertThat(ViewOf(gate).Post!.IsShut).IsFalse();
        AssertThat(visuals.IsLifted).IsTrue();
        AssertThat(Select(gate).PostBar.TitleText).IsEqual("Left open for everybody");
    }

    private void Begin()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Factions = [_elarans, _clankers] }, new DefinitionId("long_combined")));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
        MatchStaging.SetTier(_match, SideId.Cyan, 1);
    }

    private Building AddManned(string type)
    {
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        EntityId id = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId(type), hq + new Vector3(hq.X < 0f ? 9f : -9f, 0f, 0f));
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(id, out Building? added)).IsTrue();
        _match.Submit(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [_match.GetUnits(SideId.Cyan)[0].Id], id));
        RunUntil(() => ViewOf(added!).Post!.IsManned);
        _match.RunTicks(2);
        return added!;
    }

    private void RunUntil(System.Func<bool> isSo)
    {
        for (int second = 0; second < 40 && !isSo(); second++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
        }

        AssertThat(isSo()).IsTrue();
    }

    private BuildingView ViewOf(Building building) => _match.LastView!.Buildings.Single(view => view.Id == building.Id);

    private SelectionPanelView Select(Building building)
    {
        _nav.PlayerInput.Selection.SelectSingleBuilding(building);
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel;
    }
}
