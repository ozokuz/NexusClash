using System;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The camera by hand (#246): dragging the ground, turning by the wheel meanwhile, and following while the key to center is held.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class CameraDragAndFollowTests
{
    private readonly Vector2 _start = new(500f, 260f);
    private readonly Vector2 _end = new(620f, 340f);
    private Node3D _host = null!;
    private NavSceneRoot _nav = null!;
    private RtsCameraController _camera = null!;

    [AfterTest]
    public void TearDown()
    {
        foreach (InputEvent release in new InputEvent[]
        {
            new InputEventKey { PhysicalKeycode = Key.D }, new InputEventKey { PhysicalKeycode = Key.Space },
            new InputEventMouseButton { ButtonIndex = MouseButton.Middle }, new InputEventMouseButton { ButtonIndex = MouseButton.Left },
        })
        {
            Input.ParseInputEvent(release);
        }

        Input.FlushBufferedEvents();
        UiTestHelper.CleanupUiSingletonsAndHost(_host);
    }

    [TestCase]
    public void TheGroundStaysUnderTheCursorAtAnyZoomAndHeadingAndTheWheelTurnsAroundIt()
    {
        Start();
        foreach ((float zoom, float heading, InputEvent press, InputEvent release) in new (float, float, InputEvent, InputEvent)[]
        {
            (100f, 0f, Middle(true), Middle(false)),
            (-100f, 135f, Hold(Key.D, true), Hold(Key.D, false)),
        })
        {
            _camera.CenterOn(Vector3.Zero);
            _camera.ApplyZoomDelta(zoom);
            _camera.ApplyRotationDelta(heading);
            float distance = _camera.CurrentZoomDistance;
            Move(_start);
            Vector3 grabbed = GroundAt(_start);

            Send(press);
            Move(_end);
            _camera._Process(0.016);
            AssertThat(_camera.IsDragging).IsTrue();
            AssertThat(_camera.UnprojectPosition(grabbed).DistanceTo(_end)).IsLess(1f);

            float before = _camera.HeadingDegrees;
            Send(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, Position = _end });
            _camera._Process(0.016);
            AssertThat(_camera.HeadingDegrees).IsNotEqual(before);
            AssertThat(_camera.CurrentZoomDistance).IsEqual(distance);
            AssertThat(_camera.UnprojectPosition(grabbed).DistanceTo(_end)).IsLess(1f);

            Send(release);
            _camera._Process(0.016);
            Vector3 focus = _camera.FocusPoint;
            Move(_start);
            _camera._Process(0.016);
            AssertThat(_camera.FocusPoint).IsEqual(focus);
        }
    }

    [TestCase]
    public void ADragStopsAtTheBoundsAndTakesTheSameGroundUpAgain()
    {
        Start();
        _camera.CenterOn(new Vector3(_camera.MaxPanBounds.X, 0f, 0f));
        _camera.ApplyRotationDelta(90f - _camera.HeadingDegrees);
        Vector3 edge = _camera.FocusPoint;
        Move(_start);
        Send(Middle(true));

        // Facing +X, pulling the ground down would go past the edge.
        Move(_start + new Vector2(0f, 150f));
        _camera._Process(0.016);
        AssertThat(_camera.FocusPoint.X).IsEqualApprox(edge.X, 0.001f);
        Move(_start);
        _camera._Process(0.016);
        AssertThat(_camera.FocusPoint.DistanceTo(edge)).IsLess(0.05f);
    }

    /// <summary>What would leave the view stuck to the mouse, or pull it from under a selection box.</summary>
    [TestCase]
    public async Task ADragEndsWithTheFocusOrUnderAnOverlayAndWaitsForTheLeftButton()
    {
        Start();
        foreach (Action interrupt in new Action[]
        {
            () => _camera._Notification((int)Node.NotificationApplicationFocusOut),
            () => ControlsOverlay.Ensure(_host).Open(),
        })
        {
            Move(_start);
            Send(Middle(true));
            interrupt();
            _camera._Process(0.016);
            ControlsOverlay.Ensure(_host).Close();
            Vector3 focus = _camera.FocusPoint;
            Move(_end);
            _camera._Process(0.016);
            AssertThat(_camera.IsDragging).IsFalse();
            AssertThat(_camera.FocusPoint).IsEqual(focus);
            Send(Middle(false));
        }

        // The HUD is laid out a frame later. Pressed over it the key drags nothing, also once the cursor has left it.
        await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);
        Move(_nav.Hud!.BuildBar.Cards[0].Button.GetGlobalRect().GetCenter());
        Send(Hold(Key.D, true));
        Vector3 still = _camera.FocusPoint;
        Move(_end);
        _camera._Process(0.016);
        AssertThat(_camera.FocusPoint).IsEqual(still);
        Send(Hold(Key.D, false));
        _camera._Process(0.016);

        Move(_start);
        Send(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left, Position = _start });
        Send(Hold(Key.D, true));
        _camera._Process(0.016);
        Move(_end);
        _camera._Process(0.016);
        AssertThat(_camera.FocusPoint).IsEqual(still);
        AssertThat(_nav.PlayerInput.IsBoxDragging).IsTrue();
    }

    [TestCase]
    public void HoldingTheKeyFollowsWhatIsSelectedUntilItIsLetGo()
    {
        Start();
        MatchController match = _nav.MatchController;
        Unit unit = match.GetUnits(SideId.Cyan)[0];
        Unit other = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 14f));
        SelectionManager selection = _nav.PlayerInput.Selection;
        selection.SelectSingleUnit(unit);

        Send(Hold(Key.Space, true));
        _camera._Process(0.016);
        AssertCentered(unit);
        unit.GlobalPosition += new Vector3(3f, 0f, 2f);
        _camera._Process(0.016);
        AssertCentered(unit);
        selection.SelectSingleUnit(other);
        _camera._Process(0.016);
        AssertCentered(other);

        // With nothing left it stays, rather than going to the HQ.
        selection.Clear();
        _camera._Process(0.016);
        AssertCentered(other);

        selection.SelectSingleUnit(other);
        Send(Hold(Key.Space, false));
        _camera._Process(0.016);
        other.GlobalPosition += new Vector3(3f, 0f, 0f);
        Vector3 focus = _camera.FocusPoint;
        _camera._Process(0.016);
        AssertThat(_camera.FocusPoint).IsEqual(focus);
    }

    /// <summary>A tap may start and end between two frames, where asking what is held misses it, and one of the usual length is still only one.</summary>
    [TestCase]
    public void EveryTapCentersOnceHoweverShortItIs()
    {
        Start();
        MatchController match = _nav.MatchController;
        Building first = match.PlayerHq!;
        Vector3 spot = OpenGround.Near(match, first.GlobalPosition.Lerp(match.OrangeHq!.GlobalPosition, 0.4f), 14f);
        Building second = ArenaBuilder.CreateBuildingNode("SecondHq", spot, SideId.Cyan, BuildingIds.Hq, match.Config, _nav.Arena!.BuildingsRoot, startUnderConstruction: false);
        match.RegisterBuilding(second);
        _nav.PlayerInput.Selection.Clear();
        _camera.CenterOn(first.GlobalPosition + new Vector3(3f, 0f, 3f));

        // Each tap goes to the other HQ, so one that is lost or counted twice shows.
        foreach ((bool isShort, Building hq) in new[] { (true, first), (true, second), (false, first), (false, second) })
        {
            Send(Hold(Key.Space, true));
            if (!isShort)
            {
                _camera._Process(0.016);
                AssertThat(_camera.IsFollowing).IsTrue();
            }

            Send(Hold(Key.Space, false));
            _camera._Process(0.016);
            _camera._Process(0.016);
            AssertCentered(hq);
            AssertThat(_camera.IsFollowing).IsFalse();
        }
    }

    [TestCase]
    public void TheSpeedsOfThePlayerMultiplyThoseOfTheCameraAndTheEdgesCanBeOff()
    {
        using IDisposable isolated = UiTestHelper.UseIsolatedSettings("user://test_settings_camera_248.cfg");
        GameSettings settings = GameSettings.From(null)!;
        Start();
        float Panned() => Moved(() => _camera.FocusPoint, () => _camera.ApplyPanDelta(Vector2.Up, 0.1f));
        float Zoomed() => Moved(() => new Vector3(_camera.CurrentZoomDistance, 0f, 0f), () => _camera.ApplyZoomDelta(1f));
        float Moved(Func<Vector3> state, Action move)
        {
            _camera.CenterOn(Vector3.Zero);
            Vector3 before = state();
            move();
            return state().DistanceTo(before);
        }

        (float panned, float zoomed) = (Panned(), Zoomed());
        settings.PanSpeed.Value = settings.ZoomSpeed.Value = 2f;
        AssertThat(Panned()).IsEqualApprox(panned * 2f, 0.01f);
        AssertThat(Zoomed()).IsEqualApprox(zoomed * 2f, 0.01f);

        Vector2 view = new(1280f, 720f);
        AssertThat(_camera.ComputeEdgePanDirection(new Vector2(1f, 360f), view)).IsNotEqual(Vector2.Zero);
        settings.EdgePanning.Value = false;
        AssertThat(_camera.ComputeEdgePanDirection(new Vector2(1f, 360f), view)).IsEqual(Vector2.Zero);
    }

    /// <summary>Whoever only watches has the same camera, but nothing to build.</summary>
    [TestCase]
    public void ASpectatorDragsAndFollowsToo()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.BotVsBot });
        Start();
        Unit unit = _nav.MatchController.GetUnits(SideId.Orange)[0];
        _nav.PlayerInput.Selection.SelectSingleUnit(unit);
        Send(Hold(Key.Space, true));
        _camera._Process(0.016);
        AssertCentered(unit);
        Send(Hold(Key.Space, false));
        _camera._Process(0.016);

        Move(_start);
        Send(Middle(true));
        Move(_end);
        _camera._Process(0.016);
        AssertThat(_camera.IsDragging).IsTrue();
        AssertThat(new Vector2(_camera.FocusPoint.X - unit.GlobalPosition.X, _camera.FocusPoint.Z - unit.GlobalPosition.Z).Length()).IsGreater(1f);
        Send(Hold(Key.Tab, true));
        AssertThat(_nav.PlayerInput.BuildKeys.IsBuilding || _nav.Hud!.InputMode.Button.Visible).IsFalse();
        Send(Hold(Key.Tab, false));
    }

    private static InputEventMouseButton Middle(bool isPressed) =>
        new() { ButtonIndex = MouseButton.Middle, Pressed = isPressed, ButtonMask = isPressed ? MouseButtonMask.Middle : 0, Position = new Vector2(500f, 260f) };

    private static InputEventKey Hold(Key key, bool isPressed) => new() { Keycode = key, PhysicalKeycode = key, Pressed = isPressed };

    private void Start()
    {
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _camera = _nav.Arena!.CameraController;
        _nav.Hud!.Hints.Bind(null);
        _nav.MatchController.SetBotEnabled(false);
    }

    /// <summary>As the devices do it: what is held is known from then on, and the event goes through the HUD to the game.</summary>
    private void Send(InputEvent input)
    {
        // The headless window is tiny and scaled up, and devices speak of its pixels.
        if (input is InputEventMouse mouse)
        {
            mouse.GlobalPosition = mouse.Position = _camera.GetViewport().GetFinalTransform() * mouse.Position;
        }

        Input.ParseInputEvent(input);
        Input.FlushBufferedEvents();
    }

    private void Move(Vector2 to) => Send(new InputEventMouseMotion { Position = to });

    private Vector3 GroundAt(Vector2 at)
    {
        PlayerWorldPicking.TryIntersectGround(_camera, at, _nav.MatchController.Map!.Terrain, out Vector3 point);
        return point;
    }

    private void AssertCentered(Node3D unit) =>
        AssertThat(new Vector2(_camera.FocusPoint.X - unit.GlobalPosition.X, _camera.FocusPoint.Z - unit.GlobalPosition.Z).Length()).IsLess(0.01f);
}
