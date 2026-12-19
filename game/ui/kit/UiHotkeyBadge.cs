using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// A small rounded key cap ("Esc", "1", "Shift") for buttons and tooltips.
/// Authored in ui_hotkey_badge.tscn and styled by the HotkeyBadge theme variation.
/// </summary>
public sealed partial class UiHotkeyBadge : PanelContainer
{
    [Export] private Label label = null!;

    public Label Label => label;

    public string Key
    {
        get => label.Text;
        set
        {
            string text = value ?? string.Empty;
            if (label.Text != text)
            {
                label.Text = text;
            }
        }
    }
}
