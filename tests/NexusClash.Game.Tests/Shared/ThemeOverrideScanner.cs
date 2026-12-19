using System.Collections.Generic;
using Godot;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Lists the colour, font, font size and StyleBox overrides set on Controls in a subtree.
/// The Theme resource is meant to be the only source of those, so a styled screen lists none.
/// Every item name known to Godot's default theme or the game's project theme is checked, so an
/// override is found even when the Control's own type does not use that item.
/// </summary>
internal static class ThemeOverrideScanner
{
    public static List<string> FindStylingOverrides(Node root)
    {
        var names = ItemNames.Collect();
        List<string> found = new();
        Collect(root, names, found);
        return found;
    }

    private static void Collect(Node node, ItemNames names, List<string> found)
    {
        if (node is Control control)
        {
            Report(control, names.Colors, control.HasThemeColorOverride, "colors", found);
            Report(control, names.Fonts, control.HasThemeFontOverride, "fonts", found);
            Report(control, names.FontSizes, control.HasThemeFontSizeOverride, "font_sizes", found);
            Report(control, names.Styles, control.HasThemeStyleboxOverride, "styles", found);
        }

        foreach (Node child in node.GetChildren())
        {
            Collect(child, names, found);
        }
    }

    private static void Report(Control control, HashSet<string> names, System.Func<StringName, bool> hasOverride, string kind, List<string> found)
    {
        foreach (string name in names)
        {
            if (hasOverride(name))
            {
                found.Add($"{control.GetPath()}: theme_override_{kind}/{name}");
            }
        }
    }

    private sealed class ItemNames
    {
        public readonly HashSet<string> Colors = new();
        public readonly HashSet<string> Fonts = new();
        public readonly HashSet<string> FontSizes = new();
        public readonly HashSet<string> Styles = new();

        public static ItemNames Collect()
        {
            ItemNames names = new();
            names.Add(ThemeDB.GetDefaultTheme());
            names.Add(GameProjectSettings.LoadTheme());
            return names;
        }

        private void Add(Theme? theme)
        {
            if (theme == null)
            {
                return;
            }

            foreach (string type in theme.GetTypeList())
            {
                Colors.UnionWith(theme.GetColorList(type));
                Fonts.UnionWith(theme.GetFontList(type));
                FontSizes.UnionWith(theme.GetFontSizeList(type));
                Styles.UnionWith(theme.GetStyleboxList(type));
            }
        }
    }
}
