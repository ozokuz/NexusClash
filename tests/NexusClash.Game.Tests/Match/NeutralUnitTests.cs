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
    [TestCase]
    public async Task ANeutralUnitIsDrawnInSightAndAClickOnItShowsWhatItDoes()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "NeutralUnitScene" });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        Node3D? guestHost = null;
        byte[] snapshot;
        EntityId near;
        EntityId turret;
        try
        {
            MatchController match = nav.Arena!.MatchController;
            match.SetBotEnabled(false);
            match.SimulationSpeed = 0f;
            Vector3 hq = match.PlayerHq!.GlobalPosition;
            Vector3 spot = OpenGround.Near(match, hq + new Vector3(6f, 0f, 5f), 1f);
            near = match.Simulation!.SpawnNeutral(UnitIds.CombatRobot, spot.ToNumerics(), NeutralGoal.Stand());
            EntityId far = match.Simulation.SpawnNeutral(UnitIds.CombatRobot, OpenGround.Near(match, match.OrangeHq!.GlobalPosition + new Vector3(6f, 0f, 5f), 1f).ToNumerics(), NeutralGoal.Stand());
            turret = match.Simulation.AddBuilding(SideId.Neutral, BuildingIds.Turret, OpenGround.Near(match, hq + new Vector3(-7f, 0f, 6f), 2f).ToNumerics());
            match.RunTicks(1);

            AssertThat(match.TryGetUnit(near, out Unit? unit)).IsTrue();
            AssertThat(unit!.IsVisibleToPlayer).IsTrue();
            AssertThat(match.TryGetUnit(far, out _)).IsFalse();
            AssertThat(match.TryGetBuilding(turret, out Building? building)).IsTrue();
            AssertThat(building!.IsVisibleToPlayer).IsTrue();

            // A click on it selects it alone, and the card says what it does.
            HumanPlayerInput input = nav.Arena.PlayerInput;
            RtsCameraController camera = nav.Arena.CameraController;
            camera.CenterOn(spot);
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
            AssertThat(card.DetailsLabel.Text).IsEqual(StatusText.Goal(NeutralGoalKind.Stand));

            input.Selection.ToggleUnit(own);
            AssertThat(input.Selection.SelectedUnits).ContainsExactly(own);
            snapshot = MatchSnapshot.Encode(match.LastView!, []);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }

        try
        {
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestHost);
            MatchController guest = guestNav.Arena!.MatchController;
            LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, snapshot);

            AssertThat(guest.TryGetUnit(near, out Unit? shown)).IsTrue();
            AssertThat(shown!.Side).IsEqual(SideId.Neutral);
            AssertThat(shown.IsVisibleToPlayer).IsTrue();
            AssertThat(guest.TryGetBuilding(turret, out _)).IsTrue();
            AssertThat(guest.StartSettings().EventSeed).IsEqual(0);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(guestHost);
        }
    }
}
