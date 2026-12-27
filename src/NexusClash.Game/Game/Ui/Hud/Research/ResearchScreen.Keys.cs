using System;
using System.Linq;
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
        if (@event is InputEventKey or InputEventMouseButton && @event.IsPressed() && !MatchFlowController.IsOverlayActiveIn(this)
            && GetViewport().GuiGetFocusOwner() is not (LineEdit or TextEdit)
            && HandleKey(Binding.Of(@event), ControlBindings.Current.IsHeld(GameActions.AddModifier, @event), @event.IsEcho()))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>
    /// What <paramref name="press"/> does here; false when it is nothing of the screen's. While the screen is open every key is its own but those of <see cref="InputContext.Always"/>, or
    /// one would give Orders to Units nobody sees: the arrows pick a technology, or move it in the queue with <paramref name="addHeld"/>, Enter studies it, and the rest are the
    /// actions of <see cref="InputContext.Research"/>. While the screen asks about a fork, Enter is the yes, and Escape and the key of the queue are the no.
    /// </summary>
    public bool HandleKey(Binding press, bool addHeld = false, bool isEcho = false)
    {
        ControlBindings keys = ControlBindings.Current;
        if (keys.Has(GameActions.ToggleResearch, press) && !isEcho && HasResearch)
        {
            Toggle();
            return true;
        }

        if (!_isOpen)
        {
            return false;
        }

        if (!isEcho && keys.Has(GameActions.QueueTechnology, press))
        {
            OnQueuePressed();
            return true;
        }

        if (!isEcho && keys.Has(GameActions.NextHall, press))
        {
            OnHallPressed();
            return true;
        }

        if (!isEcho && keys.Has(GameActions.NextResearchSide, press))
        {
            ShowNextSide();
            return true;
        }

        if (press.Key == Key.None || GameActions.All.Any(action => action.Context == InputContext.Always && action != GameActions.ToggleResearch && keys.Has(action, press)))
        {
            return false;
        }

        switch (press.Key)
        {
            case Key.Left or Key.Right when addHeld:
                MoveInQueue(press.Key == Key.Left ? -1 : 1);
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
