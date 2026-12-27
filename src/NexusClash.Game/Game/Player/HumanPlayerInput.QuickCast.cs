using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Player;

/// <summary>
/// Quick cast (<see cref="QuickCast"/>): the key of an ability also takes the place of the click, at the moment it goes down or is let go. For an ability with a choice
/// that is the key that makes the choice. It is aimed as for a click, and a cast that finds no target there says why and ends the aim. The buttons of the HUD always leave it to a click.
/// </summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What the player holds down to aim, and casts by letting go; none while a click is to cast.</summary>
    private Binding _heldCast;
    private bool _wasKeyboardTakenBeforeCast;

    private bool IsKeyboardTaken => GetTree().GetFirstNodeInGroup(UiGroups.KeyboardHolder) != null;

    /// <summary>What casts the aimed ability, as the cursor says it.</summary>
    private string CastWord => _heldCast.IsNone ? "Left-click" : $"Let go of {_heldCast.Label}";

    /// <summary>While a key is held to aim: letting go of it casts and a right-click puts the ability back, also over the HUD, which would keep both to itself.</summary>
    public override void _Input(InputEvent @event)
    {
        if (_heldCast.IsNone)
        {
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
        {
            CancelAim();
            GetViewport().SetInputAsHandled();
        }
        else if (!@event.IsPressed() && Binding.Of(@event) == _heldCast)
        {
            // What ended the aim since the last frame counts, too.
            KeepAimWhileItCanBeCast();
            if (!_heldCast.IsNone)
            {
                CastAtCursor();
            }
        }
    }

    public override void _Notification(int what)
    {
        // Whoever lets go in another window is not heard here.
        if ((what == NotificationApplicationFocusOut || what == NotificationWMWindowFocusOut) && !_heldCast.IsNone)
        {
            CancelAim();
        }
    }

    /// <summary>Casts the ability just aimed by <paramref name="press"/> now or once that is let go, where the player wants that; none is a click on the HUD.</summary>
    private void QuickCastBy(Binding press, UnitView hero, AbilitySlot slot)
    {
        if (press.IsNone || GameSettings.From(this) is not GameSettings settings || DefinitionOf(hero) is not UnitDefinition definition)
        {
            return;
        }

        QuickCast how = settings.QuickCasts.For(definition, slot);
        if (how == QuickCast.OnPress || (how == QuickCast.OnRelease && press.IsWheel))
        {
            CastAtCursor();
        }
        else if (how == QuickCast.OnRelease)
        {
            _heldCast = press;
            _wasKeyboardTakenBeforeCast = IsKeyboardTaken;
        }
    }

    /// <summary>Casts the aimed ability at the cursor as a click there would, and puts it back when that is no target. The HUD and the Minimap are none, as a click there casts nothing either.</summary>
    private void CastAtCursor()
    {
        Vector2 cursor = GetViewport().GetMousePosition();
        if (GetViewport().GuiGetHoveredControl() != null)
        {
            OrderRefusedAtCursor?.Invoke(NothingThere, cursor);
        }
        else
        {
            ConfirmAimAt(cursor);
        }

        CancelAim();
    }

    /// <summary>True once a menu or a part of the HUD took the keyboard from a key held to aim.</summary>
    private bool IsHeldCastInterrupted =>
        !_heldCast.IsNone && (MatchFlowController.IsOverlayActiveIn(this) || (IsKeyboardTaken && !_wasKeyboardTakenBeforeCast));

    private UnitDefinition? DefinitionOf(UnitView hero) => (ActiveMatch?.Config?.Units ?? UnitCatalog.Default).Find(hero.Detail?.Hero?.Hero ?? hero.Definition);
}
