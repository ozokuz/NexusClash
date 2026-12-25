using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Minimap;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Each side's camera and Minimap in Solo and LAN matches:
/// - Every player starts at their own HQ facing the Map centre (their Start heading)
/// - Screen-up pans toward midfield, Space returns to the own HQ, panning clamps to bounds
/// - The Minimap is turned in quarter turns to match the Start heading, with terrain, fog/Exploration,
///   Deposits, entity markers and camera outline turned together, and never mirrored
/// - Clicking the displayed Minimap pans to the corresponding world point
/// </summary>
[TestSuite]
public sealed class LanGuestCameraAndMinimapTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void GuestCameraOrientationPanCenterAndBounds()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out hostRoot);
            MatchController match = nav.Arena!.MatchController;
            RtsCameraController cam = nav.Arena.CameraController;
            cam.InitializeForMatch(match);

            AssertThat(match.LocalSide).IsEqual(SideId.Orange);
            Vector3 guestHqPos = new(match.OrangeHq!.GlobalPosition.X, 0f, match.OrangeHq.GlobalPosition.Z);
            AssertThat(cam.StartHeadingDegrees).IsEqualApprox(StartHeading.FromHq(guestHqPos), 0.5f);

            AssertThat(cam.FocusPoint.DistanceTo(guestHqPos)).IsLess(0.05f);

            // Screen-up pan (+Y in ApplyPanDelta) moves closer to midfield (0, 0)
            float startDist = cam.FocusPoint.DistanceTo(Vector3.Zero);
            cam.ApplyPanDelta(new Vector2(0f, 1f), 0.5f);
            float afterDist = cam.FocusPoint.DistanceTo(Vector3.Zero);
            AssertThat(afterDist).IsLess(startDist - 5f);

            // Space returns to Guest HQ
            cam.CenterOnPlayerHq();
            AssertThat(cam.FocusPoint.DistanceTo(guestHqPos)).IsLess(0.05f);

            // Pan bounds clamp
            Vector2 arenaSize = match.MapSize;
            float maxX = arenaSize.X * 0.5f - 2f;
            float maxZ = arenaSize.Y * 0.5f - 2f;
            cam.ApplyPanDelta(new Vector2(0f, -1f), 10f);
            AssertThat(Mathf.Abs(cam.FocusPoint.X)).IsLessEqual(maxX + 0.01f);
            AssertThat(Mathf.Abs(cam.FocusPoint.Z)).IsLessEqual(maxZ + 0.01f);
            cam.ApplyPanDelta(new Vector2(0f, 1f), 20f);
            AssertThat(Mathf.Abs(cam.FocusPoint.X)).IsLessEqual(maxX + 0.01f);
            AssertThat(Mathf.Abs(cam.FocusPoint.Z)).IsLessEqual(maxZ + 0.01f);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SoloAndHostCameraParity()
    {
        foreach (NetworkRole mode in new[] { NetworkRole.Solo, NetworkRole.LanHost })
        {
            Node3D? hostRoot = null;
            try
            {
                NavSceneRoot nav = mode == NetworkRole.Solo
                    ? UiTestHelper.CreateMatchScene(out hostRoot)
                    : LanTestHelper.CreateLanMatchScene(mode, out hostRoot);

                MatchController match = nav.Arena!.MatchController;
                RtsCameraController cam = nav.Arena.CameraController;
                cam.InitializeForMatch(match);

                AssertThat(match.LocalSide).IsEqual(SideId.Cyan);
                Vector3 hostHqPos = new(match.PlayerHq!.GlobalPosition.X, 0f, match.PlayerHq.GlobalPosition.Z);
                AssertThat(cam.StartHeadingDegrees).IsEqualApprox(StartHeading.FromHq(hostHqPos), 0.5f);
                AssertThat(cam.FocusPoint.DistanceTo(hostHqPos)).IsLess(0.05f);

                float startDist = cam.FocusPoint.DistanceTo(Vector3.Zero);
                cam.ApplyPanDelta(new Vector2(0f, 1f), 0.5f);
                AssertThat(cam.FocusPoint.DistanceTo(Vector3.Zero)).IsLess(startDist - 5f);

                cam.CenterOnPlayerHq();
                AssertThat(cam.FocusPoint.DistanceTo(hostHqPos)).IsLess(0.05f);
            }
            finally
            {
                LanTestHelper.CleanupLanAndUi(hostRoot);
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GuestMinimapRotationFogMarkersAndClicks()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out hostRoot);
            MatchController match = nav.Arena!.MatchController;
            RtsCameraController cam = nav.Arena.CameraController;
            cam.InitializeForMatch(match);
            MinimapView minimap = nav.Hud!.Minimap;
            FogOfWarSystem? fog = match.FogOfWar;

            // The Guest's fog comes only from the views the Host sends: nothing is explored before the first.
            fog!.RefreshVisibility();
            AssertThat(fog.GetPlayerVisibilityAt(match.OrangeHq!.GlobalPosition)).IsEqual(VisibilityState.Unexplored);
            BuildingView ownHq = TestViews.Building(1, SideId.Orange, BuildingIds.Hq, match.OrangeHq.GlobalPosition, 1000, 1000);
            match.ShowGuestSnapshot(new MatchSnapshot(
                new MatchView(1, 0, Viewer.Of(SideId.Orange), [], [], [ownHq], [], null, MatchOutcome.Ongoing), []));
            minimap.RefreshNow(match);

            AssertThat(minimap.UpHeadingDegrees).IsEqual(MinimapTerrainShading.UpHeadingFor(cam.StartHeadingDegrees));
            AssertThat(minimap.TerrainTexture).IsNotNull();

            Vector3 guestHqPos = match.OrangeHq!.GlobalPosition;
            Vector3 hostHqPos = match.PlayerHq!.GlobalPosition;
            Vector2 guestHqMap = minimap.WorldToNormalizedMapPoint(guestHqPos);
            Vector2 hostHqMap = minimap.WorldToNormalizedMapPoint(hostHqPos);

            // The Guest's own HQ appears in the bottom half, below the Host HQ.
            AssertThat(guestHqMap.Y).IsLess(0.5f);
            AssertThat(hostHqMap.Y).IsGreater(guestHqMap.Y);

            // An asymmetric point survives the round trip.
            Vector3 asymWorld = new(-24f, 0f, 12f);
            Vector2 asymMap = minimap.WorldToNormalizedMapPoint(asymWorld);
            Vector3 roundTrip = minimap.NormalizedMapPointToWorld(asymMap);
            AssertThat(roundTrip.DistanceTo(asymWorld)).IsLess(0.05f);

            // Terrain visibility
            AssertThat(minimap.GetTerrainVisibilityAt(guestHqPos)).IsEqual(VisibilityState.Visible);
            AssertThat(minimap.GetTerrainVisibilityAt(hostHqPos)).IsEqual(VisibilityState.Unexplored);

            // Fog semantics
            AssertThat(minimap.IsEntityVisibleOnMinimap(match.PlayerHq)).IsFalse();
            AssertThat(minimap.IsEntityVisibleOnMinimap(match.OrangeHq)).IsTrue();

            // Clicking displayed minimap pans camera to corresponding world point
            SimulateMinimapClick(minimap, asymMap);
            AssertThat(cam.FocusPoint.DistanceTo(asymWorld)).IsLess(0.25f);

            SimulateMinimapClick(minimap, hostHqMap);
            AssertThat(cam.FocusPoint.DistanceTo(new Vector3(hostHqPos.X, 0f, hostHqPos.Z))).IsLess(0.25f);

            SimulateMinimapClick(minimap, guestHqMap);
            AssertThat(cam.FocusPoint.DistanceTo(new Vector3(guestHqPos.X, 0f, guestHqPos.Z))).IsLess(0.25f);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MinimapOrientationMatchesCameraWithoutMirroring()
    {
        foreach (NetworkRole mode in new[] { NetworkRole.Solo, NetworkRole.LanHost, NetworkRole.LanGuest })
        {
            Node3D? hostRoot = null;
            try
            {
                NavSceneRoot nav = mode == NetworkRole.Solo
                    ? UiTestHelper.CreateMatchScene(out hostRoot)
                    : LanTestHelper.CreateLanMatchScene(mode, out hostRoot);

                MatchController match = nav.Arena!.MatchController;
                RtsCameraController cam = nav.Arena.CameraController;
                cam.InitializeForMatch(match);
                MinimapView minimap = nav.Hud!.Minimap;
                match.FogOfWar!.RefreshVisibility();
                minimap.RefreshNow(match);

                Vector3 camForward = -cam.GlobalBasis.Z;
                camForward = new Vector3(camForward.X, 0f, camForward.Z).Normalized();
                Vector3 camRight = cam.GlobalBasis.X;
                camRight = new Vector3(camRight.X, 0f, camRight.Z).Normalized();

                Vector2 centerMap = minimap.WorldToNormalizedMapPoint(Vector3.Zero);
                Vector2 upDelta = minimap.WorldToNormalizedMapPoint(camForward * 10f) - centerMap;
                Vector2 rightDelta = minimap.WorldToNormalizedMapPoint(camRight * 10f) - centerMap;

                // At the Start heading, screen-up points within 45° of the Minimap's up and
                // screen-right within 45° of its right.
                AssertThat(upDelta.Y).IsGreater(0.05f);
                AssertThat(upDelta.Y).IsGreaterEqual(Mathf.Abs(upDelta.X) - 0.001f);
                AssertThat(rightDelta.X).IsGreater(0.05f);
                AssertThat(rightDelta.X).IsGreaterEqual(Mathf.Abs(rightDelta.Y) - 0.001f);

                // Orientation-preserving (det > 0): moving right on screen never mirrors to left on minimap.
                float det = rightDelta.X * upDelta.Y - rightDelta.Y * upDelta.X;
                AssertThat(det).IsGreater(0f);
            }
            finally
            {
                LanTestHelper.CleanupLanAndUi(hostRoot);
            }
        }
    }

    private static void SimulateMinimapClick(MinimapView minimap, Vector2 normalizedPoint)
    {
        Vector2 size = minimap.Size;
        if (size.X <= 0f || size.Y <= 0f)
        {
            minimap.Size = new Vector2(MinimapView.PanelSize, MinimapView.PanelSize);
            size = minimap.Size;
        }

        Vector2 localPos = new(normalizedPoint.X * size.X, (1f - normalizedPoint.Y) * size.Y);
        InputEventMouseButton ev = new()
        {
            ButtonIndex = MouseButton.Left,
            Pressed = true,
            Position = localPos
        };
        minimap._GuiInput(ev);
    }
}
