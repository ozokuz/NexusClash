using System;
using Godot;
using NexusClash.Player;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Ui.Hud.Research;

/// <summary>The keyboard on the research screen.</summary>
public sealed partial class ResearchScreen
{
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true } key && !MatchFlowController.IsOverlayActiveIn(this)
            && GetViewport().GuiGetFocusOwner() is not (LineEdit or TextEdit) && HandleKey(key.Keycode, key.ShiftPressed, key.Echo))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>
    /// What <paramref name="key"/> does here; false when it is no key of the screen's. K opens and closes it. While it is open every other key is its own, or one would give Orders to
    /// Units nobody sees: the arrows pick a technology, Enter studies it, Space queues it, Shift with left and right moves it in the queue, H goes to the next hall and Tab to the next Side. While the screen asks
    /// about a fork, Enter is the yes, and Space and Escape are the no.
    /// </summary>
    public bool HandleKey(Key key, bool shiftHeld = false, bool isEcho = false)
    {
        if (key == ControlBindings.ToggleResearch && !isEcho && HasResearch)
        {
            Toggle();
            return true;
        }

        if (!_isOpen || key is >= Key.F1 and <= Key.F35)
        {
            return false;
        }

        switch (key)
        {
            case Key.Left or Key.Right when shiftHeld:
                MoveInQueue(key == Key.Left ? -1 : 1);
                break;
            case Key.Left:
                PickNext(Vector2I.Left);
                break;
            case Key.Right:
                PickNext(Vector2I.Right);
                break;
            case Key.Up:
                PickNext(Vector2I.Up);
                break;
            case Key.Down:
                PickNext(Vector2I.Down);
                break;
            case Key.Enter or Key.KpEnter when !isEcho:
                OnStudyPressed();
                break;
            case Key.Space when !isEcho:
                OnQueuePressed();
                break;
            case Key.H when !isEcho:
                OnHallPressed();
                break;
            case Key.Tab when !isEcho:
                ShowNextSide();
                break;
            case Key.Escape when !SayNo():
                Close();
                break;
        }

        return true;
    }

    private void PickNext(Vector2I step)
    {
        if (_side is { } side && _picked is { } id && _match?.TreeOf(side)?.NumberOf(id) is int number)
        {
            Pick(_board.NextTo(number, step));
        }
    }

    private void ShowNextSide()
    {
        if (Researching is { Length: > 0 } sides)
        {
            ShowSide(sides[(Array.FindIndex(sides, side => side == _side) + 1) % sides.Length]);
        }
    }

    /// <summary>Keeps the arrows from moving the camera meanwhile.</summary>
    private void HoldKeyboard(bool holds)
    {
        if (holds && !IsInGroup(UiGroups.KeyboardHolder))
        {
            AddToGroup(UiGroups.KeyboardHolder);
        }
        else if (!holds && IsInGroup(UiGroups.KeyboardHolder))
        {
            RemoveFromGroup(UiGroups.KeyboardHolder);
        }
    }
}
