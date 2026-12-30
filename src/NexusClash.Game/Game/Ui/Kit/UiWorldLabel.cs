using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>A label in the world, in a colour that the look says.</summary>
public sealed partial class UiWorldLabel : Label3D
{
    /// <summary>The name of a colour of the theme's Palette.</summary>
    [Export] public string Colour { get; set; } = "text";

    public override void _Ready()
    {
        Modulate = UiTheme.Palette(Colour);
        OutlineModulate = UiTheme.Palette("outline");
    }
}
