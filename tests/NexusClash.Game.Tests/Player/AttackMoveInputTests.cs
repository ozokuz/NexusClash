using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Tools;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.World;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Minimap;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Robots;

namespace NexusClash.Tests.Player;

/// <summary>Attack-move input (#135): Ctrl+RMB on the ground or on the Minimap orders the selection to Attack-move.</summary>
[TestSuite]
public sealed class AttackMoveInputTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void CtrlRightClickOnTheGroundAttackMovesTheSelection()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            (MatchController match, Robot combat, Robot worker) = StageSelection(nav);
            Camera3D camera = nav.GetViewport().GetCamera3D();
            Vector3 target = OpenGround.Near(match, camera.GlobalPosition + (-camera.GlobalBasis.Z * 5f), 3f);
            target = match.Map!.Terrain.OnGround(target.ToNumerics()).ToGodot();
            Vector2 screenPos = camera.UnprojectPosition(target);

            nav.PlayerInput._UnhandledInput(new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Right,
                Pressed = true,
                CtrlPressed = true,
                Position = screenPos,
            });
            match.RunTicks(1);

            AssertThat(combat.Combat!.State).IsEqual(CombatRobotState.AttackMoving);
            AssertThat(Flat(combat.Combat.AttackMovePoint - target)).IsLess(4f);
            AssertThat(worker.Worker!.Phase).IsEqual(GatheringPhase.Idle);
            AssertThat(worker.Mover!.IsMoving).IsTrue();
            AssertThat(Flat(worker.Mover.CurrentDestination - target)).IsLess(4f);

            // Shift+Ctrl queues the Attack-move after the current Order.
            nav.PlayerInput._UnhandledInput(new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Right,
                Pressed = true,
                CtrlPressed = true,
                ShiftPressed = true,
                Position = screenPos,
            });
            match.RunTicks(1);
            AssertThat(combat.SimulationState!.Queue.Count).IsEqual(1);
            AssertThat(combat.SimulationState!.Queue.Last!.Value.Kind).IsEqual(RobotOrderKind.AttackMove);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RightClickOnTheMinimapMovesAndCtrlRightClickAttackMoves()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            (MatchController match, Robot combat, _) = StageSelection(nav);
            MinimapView minimap = nav.Hud!.Minimap;
            match.FogOfWar!.RefreshVisibility();
            minimap.RefreshNow(match);
            if (minimap.Size.X <= 0f || minimap.Size.Y <= 0f)
            {
                minimap.Size = new Vector2(MinimapView.PanelSize, MinimapView.PanelSize);
            }

            Vector3 target = OpenGround.Near(match, combat.GlobalPosition + new Vector3(12f, 0f, 12f), 3f);

            ClickMinimap(minimap, target, ctrl: false);

            match.RunTicks(1);
            AssertThat(combat.Combat!.State).IsEqual(CombatRobotState.Moving);
            AssertThat(Flat(combat.Mover!.CurrentDestination - target)).IsLess(4f);

            ClickMinimap(minimap, target, ctrl: true);

            match.RunTicks(1);
            AssertThat(combat.Combat.State).IsEqual(CombatRobotState.AttackMoving);
            AssertThat(Flat(combat.Combat.AttackMovePoint - target)).IsLess(4f);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    private static (MatchController Match, Robot Combat, Robot Worker) StageSelection(NavSceneRoot nav)
    {
        MatchController match = nav.Arena!.MatchController;
        match.SetBotEnabled(false);
        Robot worker = match.GetRobots(SideId.Cyan)[0];
        Robot combat = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, worker.GlobalPosition + new Vector3(1.5f, 0f, 0f));
        nav.PlayerInput.Selection.ReplaceWithRobots(new[] { combat, worker });
        return (match, combat, worker);
    }

    private static void ClickMinimap(MinimapView minimap, Vector3 worldPoint, bool ctrl)
    {
        Vector2 normalized = minimap.WorldToNormalizedMapPoint(worldPoint);
        minimap._GuiInput(new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Right,
            Pressed = true,
            CtrlPressed = ctrl,
            Position = new Vector2(normalized.X * minimap.Size.X, (1f - normalized.Y) * minimap.Size.Y),
        });
    }

    private static float Flat(Vector3 offset) => new Vector2(offset.X, offset.Z).Length();
}
