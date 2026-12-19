using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;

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
    [Export] private float pitchDegrees = 55f;
    [Export] private float rotateSpeedDegrees = 120f;
    [Export] private float dragRotateDegreesPerPixel = 0.3f;
    [Export] private float fieldOfView = 50f;

    [Export] private float panSpeed = 32f;
    [Export] private float zoomSpeed = 3f;
    [Export] private float minZoomDistance = 14f;
    [Export] private float maxZoomDistance = 56f;
    [Export] private float initialZoomDistance = 30f;

    [Export] private bool edgePanEnabled = true;
    [Export] private float edgePanMarginPixels = 12f;

    [Export] private Vector2 minPanBounds = new(-46f, -46f);
    [Export] private Vector2 maxPanBounds = new(46f, 46f);

    private Node3D? playerHqNode;
    private MatchController? activeMatch;
    private Vector3 focusPoint;
    private float currentZoomDistance;
    private float startHeadingDegrees = StartHeading.Fallback;
    private float headingDegrees = StartHeading.Fallback;

    public float PitchDegrees => pitchDegrees;
    /// <summary>The way the camera faces now, in compass degrees (0° along +Z, 90° along +X).</summary>
    public float HeadingDegrees => headingDegrees;

    /// <summary>The way the camera faced when the match started; Home turns it back here.</summary>
    public float StartHeadingDegrees => startHeadingDegrees;
    public float FieldOfView => fieldOfView;
    public float MinZoomDistance => minZoomDistance;
    public float MaxZoomDistance => maxZoomDistance;
    public Vector2 MinPanBounds => minPanBounds;
    public Vector2 MaxPanBounds => maxPanBounds;
    public Vector3 FocusPoint => focusPoint;
    public float CurrentZoomDistance => currentZoomDistance;

    public override void _Ready()
    {
        ControlBindings.EnsureInputMapActions();
        EnsureCameraConfigured();
        ApplyTransform();
    }

    public void InitializeForMatch(MatchController? match = null)
    {
        activeMatch = match ?? MatchController.FindFor(this);
        EnsureCameraConfigured();

        if (activeMatch != null)
        {
            Vector2 arenaSize = activeMatch.MapSize;
            float halfX = Mathf.Max(4f, arenaSize.X * 0.5f - 2f);
            float halfZ = Mathf.Max(4f, arenaSize.Y * 0.5f - 2f);
            minPanBounds = new Vector2(-halfX, -halfZ);
            maxPanBounds = new Vector2(halfX, halfZ);

            // A Spectator has no HQ of their own and starts over the Map centre.
            Building? localHq = activeMatch.LocalHq;
            if (localHq != null || activeMatch.IsSpectating)
            {
                playerHqNode = localHq;
            }
        }

        startHeadingDegrees = ResolveStartHeading();
        headingDegrees = startHeadingDegrees;

        if (playerHqNode != null && GodotObject.IsInstanceValid(playerHqNode))
        {
            CenterOn(playerHqNode.IsInsideTree() ? playerHqNode.GlobalPosition : playerHqNode.Position);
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
        if (@event is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Middle) != 0)
        {
            // Dragging right turns the view right, like looking around.
            ApplyRotationDelta(-motion.Relative.X * dragRotateDegreesPerPixel);
            return;
        }

        if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed)
        {
            if (mouseButton.ButtonIndex == MouseButton.WheelUp)
            {
                ApplyZoomDelta(1f);
            }
            else if (mouseButton.ButtonIndex == MouseButton.WheelDown)
            {
                ApplyZoomDelta(-1f);
            }
        }
    }

    public void SetPlayerHq(Node3D? hqNode)
    {
        playerHqNode = hqNode;
    }

    public void CenterOn(Vector3 worldPosition)
    {
        focusPoint = ClampFocus(new Vector3(worldPosition.X, 0f, worldPosition.Z));
        ApplyTransform();
    }

    public void CenterOnPlayerHq()
    {
        MatchController? match = activeMatch ?? MatchController.FindFor(this);
        if (match != null && match.IsSpectating)
        {
            CenterOn(Vector3.Zero);
            return;
        }

        Node3D? hq = PickHqToCenter(match);
        if (hq != null)
        {
            playerHqNode = hq;
        }

        if (playerHqNode != null && GodotObject.IsInstanceValid(playerHqNode))
        {
            CenterOn(playerHqNode.IsInsideTree() ? playerHqNode.GlobalPosition : playerHqNode.Position);
        }
    }

    /// <summary>The HQ Space centers on when nothing is selected: see <see cref="PickNearerOrOtherHq"/>.</summary>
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

        Vector3 move = (right * inputDirection.X + forward * inputDirection.Y).Normalized() * (panSpeed * deltaTime);
        focusPoint = ClampFocus(focusPoint + move);
        ApplyTransform();
    }

    /// <summary>Turns the camera around its focus point; positive degrees turn the view left.</summary>
    public void ApplyRotationDelta(float degrees)
    {
        if (Mathf.Abs(degrees) <= 0.0001f)
        {
            return;
        }

        headingDegrees = Mathf.PosMod(headingDegrees + degrees, 360f);
        ApplyTransform();
    }

    /// <summary>Turns the camera back to its <see cref="StartHeadingDegrees"/>.</summary>
    public void ResetHeading()
    {
        headingDegrees = startHeadingDegrees;
        ApplyTransform();
    }

    public void ApplyZoomDelta(float scrollUnits)
    {
        if (Mathf.Abs(scrollUnits) <= 0.0001f)
        {
            return;
        }

        EnsureCameraConfigured();
        currentZoomDistance = Mathf.Clamp(currentZoomDistance - scrollUnits * zoomSpeed, minZoomDistance, maxZoomDistance);
        ApplyTransform();
    }

    /// <summary>
    /// Computes the normalized 2D edge-pan direction from mouse position within viewportSize.
    /// Positive X = right edge, Positive Y = top edge (forward).
    /// </summary>
    public Vector2 ComputeEdgePanDirection(Vector2 mousePosition, Vector2 viewportSize)
    {
        if (!edgePanEnabled || viewportSize.X <= 0f || viewportSize.Y <= 0f)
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

        if (mousePosition.X <= edgePanMarginPixels)
        {
            x -= 1f;
        }
        else if (mousePosition.X >= viewportSize.X - edgePanMarginPixels)
        {
            x += 1f;
        }

        if (mousePosition.Y <= edgePanMarginPixels)
        {
            y += 1f;
        }
        else if (mousePosition.Y >= viewportSize.Y - edgePanMarginPixels)
        {
            y -= 1f;
        }

        return new Vector2(x, y);
    }

    private void HandlePan(float deltaTime)
    {
        Vector2 panInput = Input.GetVector(
            ControlBindings.ActionCameraPanLeft,
            ControlBindings.ActionCameraPanRight,
            ControlBindings.ActionCameraPanDown,
            ControlBindings.ActionCameraPanUp);

        if (panInput.LengthSquared() <= 0.0001f && edgePanEnabled && DisplayServer.GetName() != "headless")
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

    private void HandleRotate(float deltaTime)
    {
        float turn = Input.GetAxis(ControlBindings.ActionCameraRotateRight, ControlBindings.ActionCameraRotateLeft);
        if (Mathf.Abs(turn) > 0.0001f)
        {
            ApplyRotationDelta(turn * rotateSpeedDegrees * deltaTime);
        }

        if (Input.IsActionJustPressed(ControlBindings.ActionCameraResetHeading))
        {
            ResetHeading();
        }
    }

    private void HandleCenterOnHq()
    {
        if (Input.IsActionJustPressed(ControlBindings.ActionCameraCenterHq))
        {
            CenterOnSelectionOrHq();
        }
    }

    /// <summary>Clamps to the pan bounds and puts the focus on the base ground level, whatever the terrain there.</summary>
    private Vector3 ClampFocus(Vector3 target)
    {
        target.X = Mathf.Clamp(target.X, minPanBounds.X, maxPanBounds.X);
        target.Z = Mathf.Clamp(target.Z, minPanBounds.Y, maxPanBounds.Y);
        target.Y = 0f;
        return target;
    }

    private void EnsureCameraConfigured()
    {
        Projection = ProjectionType.Perspective;
        Fov = fieldOfView;
        if (currentZoomDistance <= 0f)
        {
            currentZoomDistance = Mathf.Clamp(initialZoomDistance, minZoomDistance, maxZoomDistance);
        }
    }

    private float ResolveStartHeading()
    {
        if (activeMatch != null)
        {
            return StartHeading.ForLocalSide(activeMatch);
        }

        if (playerHqNode != null && GodotObject.IsInstanceValid(playerHqNode))
        {
            return StartHeading.FromHq(playerHqNode.IsInsideTree() ? playerHqNode.GlobalPosition : playerHqNode.Position);
        }

        return StartHeading.Fallback;
    }

    private Vector3 ComputeLookDirection()
    {
        float pitchRad = Mathf.DegToRad(pitchDegrees);
        float headingRad = Mathf.DegToRad(headingDegrees);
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
        Vector3 camPos = focusPoint - lookDir * currentZoomDistance;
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
