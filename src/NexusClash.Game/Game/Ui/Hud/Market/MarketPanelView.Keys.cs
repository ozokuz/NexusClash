using Godot;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Ui.Hud.Market;

/// <summary>Trading by keyboard, in whichever list is open. Opening the full Market takes the keys, and so does <see cref="GameActions.MarketKeyboard"/>, which also gives them back.</summary>
public sealed partial class MarketPanelView
{
    private bool _hasKeys;

    /// <summary>Knows whether the key that takes the keys counts now.</summary>
    public HumanPlayerInput? PlayerInput { get; set; }

    /// <summary>True while the Market has the keyboard.</summary>
    public bool HasKeys => _hasKeys;

    /// <summary>Under "hide all" nobody sees what the keys would trade.</summary>
    private bool IsHidden => _panels?.IsAllHidden == true;

    public override void _Input(InputEvent @event)
    {
        if (_goods.Count == 0 || MatchFlowController.IsOverlayActiveIn(this))
        {
            return;
        }

        // Somebody else's text field, such as the debug menu's.
        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit && !_goodPanel.IsTyping)
        {
            return;
        }

        // A click anywhere else ends the typing, as the Map doesn't take the focus itself.
        if (@event is InputEventMouseButton { Pressed: true } click && _goodPanel.IsTyping
            && GetViewport().GuiGetFocusOwner() is Control field && !field.GetGlobalRect().HasPoint(click.Position))
        {
            _goodPanel.StopTyping();
        }
        else if (@event is InputEventKey or InputEventMouseButton && @event.IsPressed()
            && HandleKey(Binding.Of(@event), ControlBindings.Current.IsHeld(GameActions.AddModifier, @event), @event.IsEcho()))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>
    /// What <paramref name="press"/> does on the Market; false when it is nothing of the Market's. With the keys, Up and Down pick a Good, Left sells and Right buys one of it, or ten with
    /// <paramref name="addHeld"/>, and Enter goes to its lines.
    /// </summary>
    public bool HandleKey(Binding press, bool addHeld, bool isEcho = false)
    {
        if (_goodPanel.IsTyping)
        {
            // Everything else is for the field. Enter starts the line and is done with it.
            if (press == Key.Escape)
            {
                _goodPanel.StopTyping();
            }

            return press == Key.Escape;
        }

        if (IsHidden || PlayerInput?.IsLive(GameActions.MarketKeyboard) == false)
        {
            return false;
        }

        if (!isEcho && ControlBindings.Current.Has(GameActions.MarketKeyboard, press))
        {
            return ToggleKeys();
        }

        if (press == Key.Escape)
        {
            return Leave();
        }

        if (!_hasKeys)
        {
            return false;
        }

        int amount = addHeld ? MarketTrade.Many : MarketTrade.Few;
        switch (press.Key)
        {
            case Key.Up:
                PickNext(-1);
                return true;
            case Key.Down:
                PickNext(1);
                return true;
            case Key.Left:
                _goodPanel.Trade(-amount);
                return true;
            case Key.Right:
                _goodPanel.Trade(amount);
                return true;
            case Key.Enter or Key.KpEnter:
                _goodPanel.StartTyping();
                return true;
            default:
                return false;
        }
    }

    private bool ToggleKeys()
    {
        if (_hasKeys)
        {
            Close();
            return true;
        }

        return OpenList() is MarketList list && TakeKeys(list);
    }

    /// <summary>Escape gives the keys back and closes the Good's panel, unless it closes a panel now that was opened since: one more press for that would be one too many.</summary>
    private bool Leave()
    {
        if ((!_hasKeys && _picked == null) || (_panels?.ClosedByEscape is HudPanelDefinition last && (last == PickedPanel || !_hasKeys)))
        {
            return false;
        }

        Close();
        return true;
    }

    private void TakeKeysWhenOpened(HudPanelDefinition opened)
    {
        if (opened == HudPanelTable.Market)
        {
            TakeKeys(_full);
        }
    }

    private bool TakeKeys(MarketList list)
    {
        if ((_picked is DefinitionId kept && list.Next(kept, 0) == kept ? kept : list.Next(null, 1)) is not DefinitionId good)
        {
            return false;
        }

        SetKeys(true);
        Pick(good, list);
        return true;
    }

    private void PickNext(int step)
    {
        if (PickedIn.Next(_picked, step) is DefinitionId next)
        {
            Pick(next, PickedIn);
        }
    }

    private void SetKeys(bool hasKeys)
    {
        _hasKeys = hasKeys;
        HoldKeyboard(hasKeys);
    }

    private void HoldKeyboard(bool holds)
    {
        if (holds != IsInGroup(UiGroups.KeyboardHolder))
        {
            if (holds)
            {
                AddToGroup(UiGroups.KeyboardHolder);
            }
            else
            {
                RemoveFromGroup(UiGroups.KeyboardHolder);
            }
        }
    }
}
