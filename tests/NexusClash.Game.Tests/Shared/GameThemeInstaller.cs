using Godot;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Test-project autoload that gives Controls the game's Theme. Godot applies <c>gui/theme/custom</c>
/// only at engine start, before gdUnit4 mounts the game, so the test runtime has no project theme.
/// gdUnit4 adds this autoload after the mount, and it merges the game's authored theme into the
/// default theme so Controls resolve the same colours, fonts and StyleBoxes as in the game.
/// </summary>
public sealed partial class GameThemeInstaller : Node
{
    public override void _EnterTree()
    {
        Theme gameTheme = GameProjectSettings.LoadTheme();
        Theme defaultTheme = ThemeDB.GetDefaultTheme();
        defaultTheme.MergeWith(gameTheme);
        if (gameTheme.HasDefaultFont())
        {
            defaultTheme.DefaultFont = gameTheme.DefaultFont;
        }

        if (gameTheme.HasDefaultFontSize())
        {
            defaultTheme.DefaultFontSize = gameTheme.DefaultFontSize;
        }

        if (gameTheme.HasDefaultBaseScale())
        {
            defaultTheme.DefaultBaseScale = gameTheme.DefaultBaseScale;
        }
    }
}
