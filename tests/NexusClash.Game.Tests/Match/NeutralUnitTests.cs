using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>Neutral Units and buildings on screen: drawn in sight only, on a Guest too, and open to a look but not to Orders.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class NeutralUnitTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_host);
        _host = null;
    }

    [TestCase]
    public void ANeutralUnitAndBuildingAreDrawnInSightOnly()
    {
        MatchController match = Stage(out EntityId near, out EntityId turret).MatchController;
        EntityId far = match.Simulation!.SpawnNeutral(UnitIds.CombatRobot, OpenGround.Near(match, match.OrangeHq!.GlobalPosition + new Vector3(6f, 0f, 5f), 1f).ToNumerics(), NeutralGoal.Stand());
        match.RunTicks(1);

        AssertThat(match.TryGetUnit(near, out Unit? unit)).IsTrue();
        AssertThat(unit!.IsVisibleToPlayer).IsTrue();
        AssertThat(match.TryGetUnit(far, out _)).IsFalse();
        AssertThat(match.TryGetBuilding(turret, out Building? building)).IsTrue();
        AssertThat(building!.IsVisibleToPlayer).IsTrue();
    }

    [TestCase]
    public async Task AClickSelectsANeutralUnitAloneAndShowsWhatItDoesButGivesItNoOrders()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "NeutralUnitScene" });
        NavSceneRoot nav = Stage(out EntityId near, out _);
        MatchController match = nav.MatchController;
        AssertThat(match.TryGetUnit(near, out Unit? unit)).IsTrue();
        HumanPlayerInput input = nav.Arena!.PlayerInput;
        RtsCameraController camera = nav.Arena.CameraController;
        camera.CenterOn(unit!.GlobalPosition);
        await runner.SimulateFrames(3);
        await ISceneRunner.SyncPhysicsFrame;
        Vector2 onScreen = camera.UnprojectPosition(unit.GlobalPosition + (Vector3.Up * 0.6f));
        Unit own = match.GetUnits(SideId.Cyan)[0];

        input.Selection.SelectSingleUnit(own);
        input.PerformClickSelection(onScreen, shiftHeld: true);
        AssertThat(input.Selection.SelectedUnits).ContainsExactly(own);
        input.PerformClickSelection(onScreen, shiftHeld: false);
        AssertThat(input.Selection.SelectedUnits).ContainsExactly(unit);
        AssertThat(input.Selection.CanTakeOrders).IsFalse();
        SelectionPanelView card = nav.Hud!.SelectionView;
        card.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);
        AssertThat(card.DetailsLabel.Text).EndsWith(StatusText.Goal(NeutralGoalKind.Stand));

        input.Selection.ToggleUnit(own);
        AssertThat(input.Selection.SelectedUnits).ContainsExactly(own);
    }

    [TestCase]
    public void AGuestSeesTheSameNeutralsAndNotTheEventSeed()
    {
        MatchController host = Stage(out EntityId near, out EntityId turret).MatchController;
        byte[] snapshot = MatchSnapshot.Encode(host.LastView!, []);
        LanTestHelper.CleanupLanAndUi(_host);

        MatchController guest = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out _host).MatchController;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, snapshot);

        AssertThat(guest.TryGetUnit(near, out Unit? shown)).IsTrue();
        AssertThat(shown!.Side).IsEqual(SideId.Neutral);
        AssertThat(shown.IsVisibleToPlayer).IsTrue();
        AssertThat(guest.TryGetBuilding(turret, out _)).IsTrue();
        AssertThat(guest.StartSettings().EventSeed).IsEqual(0);
    }

    /// <summary>A match that stands still, with a neutral Combat robot and a neutral Turret beside Cyan's HQ.</summary>
    private NavSceneRoot Stage(out EntityId near, out EntityId turret)
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        match.SimulationSpeed = 0f;
        Vector3 hq = match.PlayerHq!.GlobalPosition;
        near = match.Simulation!.SpawnNeutral(UnitIds.CombatRobot, OpenGround.Near(match, hq + new Vector3(6f, 0f, 5f), 1f).ToNumerics(), NeutralGoal.Stand());
        turret = match.Simulation.AddBuilding(SideId.Neutral, BuildingIds.Turret, OpenGround.Near(match, hq + new Vector3(-7f, 0f, 6f), 2f).ToNumerics());
        match.RunTicks(1);
        return nav;
    }
}
