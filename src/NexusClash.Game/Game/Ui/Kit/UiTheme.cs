using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// Read access to the authored UI Theme (Game/Ui/Kit/theme.tres, the project default theme).
/// Colours that code needs as values, such as icon tints or tests, live in the theme's
/// <c>Palette</c> type; nothing here defines a colour, font or StyleBox.
/// </summary>
public static class UiTheme
{
    public const string ResourcePath = "res://Game/Ui/Kit/theme.tres";
    public const string PaletteType = "Palette";

    private static Theme? _resource;

    /// <summary>The project theme, or the kit theme file when no project theme is loaded.</summary>
    public static Theme Resource => _resource ??= ThemeDB.GetProjectTheme() ?? GD.Load<Theme>(ResourcePath);

    /// <summary>A named colour from the theme's Palette type, for example "amber".</summary>
    public static Color Palette(string name) => Resource.GetColor(name, PaletteType);

    public static Color TextLight => Palette("text_light");
    public static Color TextMuted => Palette("text_muted");
    public static Color Amber => Palette("amber");
    public static Color Red => Palette("red");
    public static Color AccentTeal => Palette("accent_teal");
    public static Color PrimaryButtonBg => Palette("primary_button_bg");
}
