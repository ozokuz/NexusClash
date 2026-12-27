using Godot;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Player;

/// <summary>
/// <see cref="GameActions.DragCamera"/>: while it is held the ground stays under the cursor, as far as the pan bounds allow, and what zooms turns the view around that place instead.
/// A press over the HUD drags nothing. The left mouse button comes first: while it draws a selection box or a road, the view stays put and is taken up again after.
/// </summary>
public sealed partial class RtsCameraController
{
    /// <summary>A ray flatter than this meets the ground too far away to drag by, as with the cursor above the window.</summary>
    private const float FlattestDragRay = -0.1f;

    [Export] private float _scrollRotateDegrees = 15f;

    private bool _isDragHeld;
    private bool _wasKeyboardTakenBeforeDrag;

    /// <summary>The place on the ground that is held under the cursor; null until it is taken up.</summary>
    private Vector3? _grabbedPoint;

    /// <summary>True while the player drags the view.</summary>
    public bool IsDragging { get; private set; }

    public override void _Input(InputEvent @event)
    {
        // The cursor may be over a list of the HUD by now, which would scroll.
        if (IsDragging && ZoomStepsOf(@event) is float steps and not 0f)
        {
            ZoomOrTurn(steps);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        // Whoever lets go in another window is not heard here.
        if (what == NotificationApplicationFocusOut || what == NotificationWMWindowFocusOut)
        {
            EndDrag();
        }
    }

    private static float ZoomStepsOf(InputEvent input) =>
        ControlBindings.Current.IsPress(GameActions.ZoomIn, input, orRepeats: true) ? 1f
        : ControlBindings.Current.IsPress(GameActions.ZoomOut, input, orRepeats: true) ? -1f
        : 0f;

    private void ZoomOrTurn(float steps)
    {
        if (_isDragHeld)
        {
            // Scrolling up turns the view right.
            ApplyRotationDelta(-steps * _scrollRotateDegrees * RotateFactor);
        }
        else
        {
            ApplyZoomDelta(steps);
        }
    }

    private void BeginDrag(InputEvent press)
    {
        _isDragHeld = true;
        _wasKeyboardTakenBeforeDrag = UiGroups.IsKeyboardTaken(this);
        IsDragging = GetViewport().GuiGetHoveredControl() == null;
        _grabbedPoint = IsDragging ? GroundAt(press is InputEventMouse mouse ? mouse.Position : GetViewport().GetMousePosition()) : null;
    }

    private void EndDrag()
    {
        _isDragHeld = false;
        IsDragging = false;
        _grabbedPoint = null;
    }

    private void HandleDrag()
    {
        if (!_isDragHeld)
        {
            return;
        }

        if (!ControlBindings.Current.IsHeld(GameActions.DragCamera) || MatchFlowController.IsOverlayActiveIn(this) || (UiGroups.IsKeyboardTaken(this) && !_wasKeyboardTakenBeforeDrag))
        {
            EndDrag();
            return;
        }

        if (!IsDragging)
        {
            return;
        }

        Vector2 cursor = GetViewport().GetMousePosition();
        if (IsFollowing || ((Binding)MouseButton.Left).IsDown())
        {
            _grabbedPoint = null;
        }
        else if (_grabbedPoint is not Vector3 grabbed)
        {
            _grabbedPoint = GroundAt(cursor);
        }
        else if (TryMeet(cursor, grabbed.Y, out Vector3 under))
        {
            _focusPoint = ClampFocus(_focusPoint + grabbed - under);
        }
    }

    /// <summary>The ground under <paramref name="screenPos"/>, at the height it has there; past the Map's edge the base level.</summary>
    private Vector3? GroundAt(Vector2 screenPos) =>
        PlayerWorldPicking.TryIntersectGround(this, screenPos, _activeMatch?.Map?.Terrain, out Vector3 point) || TryMeet(screenPos, 0f, out point) ? point : null;

    /// <summary>Where the ray through <paramref name="screenPos"/> is at <paramref name="height"/>.</summary>
    private bool TryMeet(Vector2 screenPos, float height, out Vector3 point)
    {
        Vector3 origin = ProjectRayOrigin(screenPos);
        Vector3 direction = ProjectRayNormal(screenPos);
        bool meets = direction.Y < FlattestDragRay;
        point = meets ? origin + (direction * ((height - origin.Y) / direction.Y)) : Vector3.Zero;
        return meets;
    }
}
