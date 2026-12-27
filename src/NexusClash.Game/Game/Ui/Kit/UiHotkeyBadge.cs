using Godot;
using NexusClash.Player;

namespace NexusClash.Ui.Kit;

/// <summary>
/// A small rounded key cap ("Esc", "1", "Shift") for buttons and tooltips, with a text of its own or the key of an action.
/// Authored in ui_hotkey_badge.tscn and styled by the HotkeyBadge theme variation.
/// </summary>
public sealed partial class UiHotkeyBadge : PanelContainer
{
    [Export] private Label _label = null!;

    /// <summary>The id of the action whose key it shows, for a cap that a scene has; empty when code says what it shows.</summary>
    [Export] private string _actionId = string.Empty;

    private GameAction? _action;
    private ControlBindings? _bindings;

    public Label Label => _label;

    public string Key
    {
        get => _label.Text;
        set
        {
            _action = null;
            _actionId = string.Empty;
            ShowText(value ?? string.Empty);
        }
    }

    /// <summary>Shows what does <paramref name="action"/>, also after the player changes that; hides while nothing does, or for none.</summary>
    public void ShowAction(GameAction? action)
    {
        _action = action;
        ShowText(ControlBindings.Current.Label(action));
        Visible = _label.Text.Length > 0;
    }

    public override void _EnterTree()
    {
        _bindings = ControlBindings.Current;
        _bindings.Changed += ShowActionAgain;
        _action ??= GameActions.Find(_actionId);
        ShowActionAgain();
    }

    public override void _ExitTree()
    {
        _bindings!.Changed -= ShowActionAgain;
        _bindings = null;
    }

    private void ShowActionAgain()
    {
        if (_action != null)
        {
            ShowAction(_action);
        }
    }

    private void ShowText(string text)
    {
        if (_label.Text != text)
        {
            _label.Text = text;
        }
    }
}
