using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>An icon in a single colour, which the look says.</summary>
public sealed partial class UiTintedIcon : TextureRect
{
    /// <summary>The name of a colour of the theme's Palette.</summary>
    [Export] public string Colour { get; set; } = "text";

    public override void _Notification(int what)
    {
        if (what == NotificationThemeChanged)
        {
            SelfModulate = UiTheme.Palette(Colour);
        }
    }
}
