using System;
using System.Globalization;
using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// The Theme of the UI (Game/Ui/Kit/theme.tres, the project default theme) in the look it has now. The file holds what every look shares, and two tables in its
/// metadata, "colours" and "icons", that say which colour or icon of a <see cref="UiLook"/> each item of the Theme has; <see cref="Show"/> fills those in.
/// Colours that code needs as values, such as icon tints, are in the theme's <c>Palette</c> type; nothing here defines a colour, font or StyleBox.
/// </summary>
public static class UiTheme
{
    public const string ResourcePath = "res://Game/Ui/Kit/theme.tres";
    public const string PaletteType = "Palette";
    private const string ColourTable = "colours";
    private const string IconTable = "icons";

    private static Theme? _resource;

    /// <summary>The project theme, or the kit theme file when no project theme is loaded.</summary>
    public static Theme Resource => _resource ??= ThemeDB.GetProjectTheme() ?? GD.Load<Theme>(ResourcePath);

    /// <summary>A named colour from the theme's Palette type, for example "attention".</summary>
    public static Color Palette(string name) => Resource.GetColor(name, PaletteType);

    public static Color TextLight => Palette("text");
    public static Color TextMuted => Palette("text_muted");
    /// <summary>What runs out, wants attention or has a star.</summary>
    public static Color Attention => Palette("attention");
    /// <summary>What the Side can't pay, what falls and what went wrong.</summary>
    public static Color Alarm => Palette("alarm");
    /// <summary>What goes well or rises.</summary>
    public static Color Good => Palette("good");
    /// <summary>Text and marks on a selected row of a table.</summary>
    public static Color OnRow => Palette("on_row");

    /// <summary>The colour of a Side on a selected row of a table, or what the look has instead where that can't be read.</summary>
    public static Color OnRowOf(Color side) => side.Blend(Palette("on_row_instead"));

    /// <summary>The colour of a Side as text: itself, or as much lighter as the look needs to keep it readable.</summary>
    public static Color SideInk(Color side)
    {
        Color light = side.SrgbToLinear();
        float least = UiLook.Shown.SideInkLight;
        if (light.Luminance >= least)
        {
            return side;
        }

        // Brighter in its own hue as far as that goes, and only then towards white.
        light *= Math.Min(least / light.Luminance, 1f / Math.Max(light.R, Math.Max(light.G, light.B)));
        light = light.Lerp(Colors.White, Math.Max(0f, (least - light.Luminance) / (1f - light.Luminance)));
        return new Color(light.LinearToSrgb(), side.A);
    }

    /// <summary>Gives the whole UI the colours, icons and surfaces of <paramref name="look"/>.</summary>
    public static void Show(UiLook look)
    {
        ArgumentNullException.ThrowIfNull(look);
        UiLook.Shown = look;
        UiGlass.Clear();
        Theme theme = Resource;
        // Every item would tell every Control; once at the end is enough.
        theme.SetBlockSignals(true);
        foreach (string name in look.ColourNames)
        {
            theme.SetColor(name, PaletteType, look.Colour(name));
        }

        foreach ((string item, string role) in theme.GetMeta(ColourTable).AsGodotDictionary<string, string>())
        {
            string[] place = item.Split('/');
            theme.SetColor(place[1], place[0], ColourOf(look, role));
        }

        foreach ((string item, string icon) in theme.GetMeta(IconTable).AsGodotDictionary<string, string>())
        {
            string[] place = item.Split('/');
            theme.SetIcon(place[1], place[0], look.Icon(icon));
        }

        theme.SetBlockSignals(false);
        theme.EmitChanged();
    }

    /// <summary>Gives <paramref name="material"/>, which every copy of a bar in the world shares, the colour <paramref name="name"/> of the Palette.</summary>
    public static void Paint(StandardMaterial3D material, string name)
    {
        ArgumentNullException.ThrowIfNull(material);
        Color colour = Palette(name);
        if (material.AlbedoColor != colour)
        {
            material.AlbedoColor = colour;
        }
    }

    /// <summary>The colour <paramref name="role"/> names; "text@0.3" is "text" at 30%.</summary>
    private static Color ColourOf(UiLook look, string role)
    {
        string[] parts = role.Split('@');
        Color colour = look.Colour(parts[0]);
        return parts.Length > 1 ? new Color(colour, float.Parse(parts[1], CultureInfo.InvariantCulture)) : colour;
    }
}
