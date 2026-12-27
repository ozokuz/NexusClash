using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Ui.Kit;

namespace NexusClash.Player;

/// <summary>
/// The 55° perspective RTS camera: 50° FOV, WASD/Arrows + edge pan, scroll zoom 14..56 m starting
/// at 30 m, Space to center once on the selection, or on the local HQ when nothing is selected (the Map centre for a Spectator). It aims at a point on the base ground level, so it
/// keeps its height over Cliffs and only zoom moves it up or down. The player turns it around that
/// point by dragging with the middle mouse button or holding comma/period, and Home turns it back to
/// the <see cref="StartHeading"/>. Panning follows the current heading.
/// </summary>
public sealed partial class RtsCameraController : Camera3D
{
    [Export] private float _pitchDegrees = 55f;
    [Export] private float _rotateSpeedDegrees = 120f;
    [Export] private float _dragRotateDegreesPerPixel = 0.3f;
    [Export] private float _fieldOfView = 50f;

    [Export] private float _panSpeed = 32f;
    [Export] private float _zoomSpeed = 3f;
    [Export] private float _minZoomDistance = 14f;
    [Export] private float _maxZoomDistance = 56f;
    [Export] private float _initialZoomDistance = 30f;

    [Export] private bool _edgePanEnabled = true;
    [Export] private float _edgePanMarginPixels = 12f;

    [Export] private Vector2 _minPanBounds = new(-46f, -46f);
    [Export] private Vector2 _maxPanBounds = new(46f, 46f);

    private Node3D? _playerHqNode;
    private MatchController? _activeMatch;
    private Vector3 _focusPoint;
    private float _currentZoomDistance;
    private float _startHeadingDegrees = StartHeading.Fallback;
    private float _headingDegrees = StartHeading.Fallback;
    private bool _wasCenterHeld;

    public float PitchDegrees => _pitchDegrees;
    /// <summary>The way the camera faces now, in compass degrees (0° along +Z, 90° along +X).</summary>
    public float HeadingDegrees => _headingDegrees;

    /// <summary>The way the camera faced when the match started; the reset turns it back here.</summary>
    public float StartHeadingDegrees => _startHeadingDegrees;
    public float FieldOfView => _fieldOfView;
    public float MinZoomDistance => _minZoomDistance;
    public float MaxZoomDistance => _maxZoomDistance;
    public Vector2 MinPanBounds => _minPanBounds;
    public Vector2 MaxPanBounds => _maxPanBounds;
    public Vector3 FocusPoint => _focusPoint;
    public float CurrentZoomDistance => _currentZoomDistance;

    public override void _Ready()
    {
        EnsureCameraConfigured();
        ApplyTransform();
    }

    public void InitializeForMatch(MatchController? match = null)
    {
        _activeMatch = match ?? MatchController.FindFor(this);
        EnsureCameraConfigured();

        if (_activeMatch != null)
        {
            Vector2 arenaSize = _activeMatch.MapSize;
            float halfX = Mathf.Max(4f, arenaSize.X * 0.5f - 2f);
            float halfZ = Mathf.Max(4f, arenaSize.Y * 0.5f - 2f);
            _minPanBounds = new Vector2(-halfX, -halfZ);
            _maxPanBounds = new Vector2(halfX, halfZ);

            // A Spectator has no HQ of their own and starts over the Map centre.
            Building? localHq = _activeMatch.LocalHq;
            if (localHq != null || _activeMatch.IsSpectating)
            {
                _playerHqNode = localHq;
            }
        }

        _startHeadingDegrees = ResolveStartHeading();
        _headingDegrees = _startHeadingDegrees;

        if (_playerHqNode != null && GodotObject.IsInstanceValid(_playerHqNode))
        {
            CenterOn(_playerHqNode.IsInsideTree() ? _playerHqNode.GlobalPosition : _playerHqNode.Position);
        }
        else
        {
            CenterOn(Vector3.Zero);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        HandlePan(dt);
        HandleRotate(dt);
        HandleCenterOnHq();
        ApplyTransform();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        ControlBindings keys = ControlBindings.Current;
        if (@event is InputEventMouseMotion motion)
        {
            if (keys.IsHeld(GameActions.RotateDrag, motion))
            {
                // Dragging right turns the view right, like looking around.
                ApplyRotationDelta(-motion.Relative.X * _dragRotateDegreesPerPixel);
            }
        }
        else if (keys.IsPress(GameActions.ZoomIn, @event, orRepeats: true))
        {
            ApplyZoomDelta(1f);
        }
        else if (keys.IsPress(GameActions.ZoomOut, @event, orRepeats: true))
        {
            ApplyZoomDelta(-1f);
        }
        else if (!IsKeyboardTaken && keys.IsPress(GameActions.ResetHeading, @event))
        {
            ResetHeading();
        }
    }

    public void SetPlayerHq(Node3D? hqNode)
    {
        _playerHqNode = hqNode;
    }

    public void CenterOn(Vector3 worldPosition)
    {
        _focusPoint = ClampFocus(new Vector3(worldPosition.X, 0f, worldPosition.Z));
        ApplyTransform();
    }

    public void CenterOnPlayerHq()
    {
        MatchController? match = _activeMatch ?? MatchController.FindFor(this);
        if (match != null && match.IsSpectating)
        {
            CenterOn(Vector3.Zero);
            return;
        }

        Node3D? hq = PickHqToCenter(match);
        if (hq != null)
        {
            _playerHqNode = hq;
        }

        if (_playerHqNode != null && GodotObject.IsInstanceValid(_playerHqNode))
        {
            CenterOn(_playerHqNode.IsInsideTree() ? _playerHqNode.GlobalPosition : _playerHqNode.Position);
        }
    }

    /// <summary>The HQ the camera centers on when nothing is selected: see <see cref="PickNearerOrOtherHq"/>.</summary>
    private Node3D? PickHqToCenter(MatchController? match)
    {
        return PickNearerOrOtherHq(match) ?? match?.LocalHq;
    }

    public void ApplyPanDelta(Vector2 inputDirection, float deltaTime)
    {
        if (inputDirection.LengthSquared() <= 0.0001f || deltaTime <= 0f)
        {
            return;
        }

        Vector3 lookDir = ComputeLookDirection();
        Vector3 forward = new Vector3(lookDir.X, 0f, lookDir.Z).Normalized();
        Vector3 right = lookDir.Cross(Vector3.Up).Normalized();
        right.Y = 0f;
        right = right.Normalized();

        Vector3 move = (right * inputDirection.X + forward * inputDirection.Y).Normalized() * (_panSpeed * deltaTime);
        _focusPoint = ClampFocus(_focusPoint + move);
        ApplyTransform();
    }

    /// <summary>Turns the camera around its focus point; positive degrees turn the view left.</summary>
    public void ApplyRotationDelta(float degrees)
    {
        if (Mathf.Abs(degrees) <= 0.0001f)
        {
            return;
        }

        _headingDegrees = Mathf.PosMod(_headingDegrees + degrees, 360f);
        ApplyTransform();
    }

    /// <summary>Turns the camera back to its <see cref="StartHeadingDegrees"/>.</summary>
    public void ResetHeading()
    {
        _headingDegrees = _startHeadingDegrees;
        ApplyTransform();
    }

    public void ApplyZoomDelta(float scrollUnits)
    {
        if (Mathf.Abs(scrollUnits) <= 0.0001f)
        {
            return;
        }

        EnsureCameraConfigured();
        _currentZoomDistance = Mathf.Clamp(_currentZoomDistance - scrollUnits * _zoomSpeed, _minZoomDistance, _maxZoomDistance);
        ApplyTransform();
    }

    /// <summary>
    /// Computes the normalized 2D edge-pan direction from mouse position within viewportSize.
    /// Positive X = right edge, Positive Y = top edge (forward).
    /// </summary>
    public Vector2 ComputeEdgePanDirection(Vector2 mousePosition, Vector2 viewportSize)
    {
        if (!_edgePanEnabled || viewportSize.X <= 0f || viewportSize.Y <= 0f)
        {
            return Vector2.Zero;
        }

        if (mousePosition.X < 0f || mousePosition.Y < 0f
            || mousePosition.X > viewportSize.X || mousePosition.Y > viewportSize.Y)
        {
            return Vector2.Zero;
        }

        float x = 0f;
        float y = 0f;

        if (mousePosition.X <= _edgePanMarginPixels)
        {
            x -= 1f;
        }
        else if (mousePosition.X >= viewportSize.X - _edgePanMarginPixels)
        {
            x += 1f;
        }

        if (mousePosition.Y <= _edgePanMarginPixels)
        {
            y += 1f;
        }
        else if (mousePosition.Y >= viewportSize.Y - _edgePanMarginPixels)
        {
            y -= 1f;
        }

        return new Vector2(x, y);
    }

    private void HandlePan(float deltaTime)
    {
        ControlBindings keys = ControlBindings.Current;
        Vector2 panInput = IsKeyboardTaken ? Vector2.Zero
            : new Vector2(keys.Axis(GameActions.PanLeft, GameActions.PanRight), keys.Axis(GameActions.PanDown, GameActions.PanUp));

        if (panInput.LengthSquared() <= 0.0001f && _edgePanEnabled && DisplayServer.GetName() != "headless")
        {
            Viewport viewport = GetViewport();
            if (viewport != null && DisplayServer.WindowIsFocused())
            {
                panInput = ComputeEdgePanDirection(viewport.GetMousePosition(), viewport.GetVisibleRect().Size);
            }
        }

        if (panInput.LengthSquared() > 0.0001f)
        {
            ApplyPanDelta(panInput, deltaTime);
        }
    }

    /// <summary>True while a part of the HUD has the keyboard, so the camera leaves its keys alone.</summary>
    private bool IsKeyboardTaken => GetTree().GetFirstNodeInGroup(UiGroups.KeyboardHolder) != null;

    private void HandleRotate(float deltaTime)
    {
        if (IsKeyboardTaken)
        {
            return;
        }

        float turn = ControlBindings.Current.Axis(GameActions.RotateRight, GameActions.RotateLeft);
        if (Mathf.Abs(turn) > 0.0001f)
        {
            ApplyRotationDelta(turn * _rotateSpeedDegrees * deltaTime);
        }
    }

    private void HandleCenterOnHq()
    {
        // Asked for each frame, as a HUD button that was clicked last has the focus and keeps the event of Space to itself.
        bool isHeld = ControlBindings.Current.IsHeld(GameActions.CenterCamera);
        if (isHeld && !_wasCenterHeld && !IsKeyboardTaken)
        {
            CenterOnSelectionOrHq();
        }

        _wasCenterHeld = isHeld;
    }

    /// <summary>Clamps to the pan bounds and puts the focus on the base ground level, whatever the terrain there.</summary>
    private Vector3 ClampFocus(Vector3 target)
    {
        target.X = Mathf.Clamp(target.X, _minPanBounds.X, _maxPanBounds.X);
        target.Z = Mathf.Clamp(target.Z, _minPanBounds.Y, _maxPanBounds.Y);
        target.Y = 0f;
        return target;
    }

    private void EnsureCameraConfigured()
    {
        Projection = ProjectionType.Perspective;
        Fov = _fieldOfView;
        if (_currentZoomDistance <= 0f)
        {
            _currentZoomDistance = Mathf.Clamp(_initialZoomDistance, _minZoomDistance, _maxZoomDistance);
        }
    }

    private float ResolveStartHeading()
    {
        if (_activeMatch != null)
        {
            return StartHeading.ForLocalSide(_activeMatch);
        }

        if (_playerHqNode != null && GodotObject.IsInstanceValid(_playerHqNode))
        {
            return StartHeading.FromHq(_playerHqNode.IsInsideTree() ? _playerHqNode.GlobalPosition : _playerHqNode.Position);
        }

        return StartHeading.Fallback;
    }

    private Vector3 ComputeLookDirection()
    {
        float pitchRad = Mathf.DegToRad(_pitchDegrees);
        float headingRad = Mathf.DegToRad(_headingDegrees);
        float cosPitch = Mathf.Cos(pitchRad);
        return new Vector3(
            Mathf.Sin(headingRad) * cosPitch,
            -Mathf.Sin(pitchRad),
            Mathf.Cos(headingRad) * cosPitch).Normalized();
    }

    private void ApplyTransform()
    {
        EnsureCameraConfigured();
        Vector3 lookDir = ComputeLookDirection();
        Vector3 camPos = _focusPoint - lookDir * _currentZoomDistance;
        var camBasis = Basis.LookingAt(lookDir, Vector3.Up);
        if (IsInsideTree())
        {
            GlobalTransform = new Transform3D(camBasis, camPos);
        }
        else
        {
            Transform = new Transform3D(camBasis, camPos);
        }
    }
}
