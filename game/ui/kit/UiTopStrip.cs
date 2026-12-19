using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// The two-colour strip along the top edge of a card or tooltip, authored in ui_top_strip.tscn.
/// The root clips the strip to the host panel's rounded corners.
/// </summary>
public sealed partial class UiTopStrip : Panel
{
    [Export] private HBoxContainer row = null!;
    [Export] private Panel left = null!;
    [Export] private Panel right = null!;

    /// <summary>Sets the strip height and picks the mask and left-half variations.</summary>
    public void Configure(float height, string maskVariation, string leftVariation)
    {
        ThemeTypeVariation = maskVariation;
        left.ThemeTypeVariation = leftVariation;
        row.OffsetBottom = height;
        left.CustomMinimumSize = new Vector2(0f, height);
        right.CustomMinimumSize = new Vector2(0f, height);
    }
}
