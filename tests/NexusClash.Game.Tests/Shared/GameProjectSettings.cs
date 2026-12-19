using System;
using Godot;

namespace NexusClash.Tests.Shared;

/// <summary>
/// The game's authored project settings, read from its <c>project.godot</c>. gdUnit4 keeps this test
/// project's startup-only settings (application, autoload, <c>gui/theme/custom</c>), so tests that
/// check how the game is configured read the authored file instead of <see cref="ProjectSettings"/>.
/// </summary>
internal static class GameProjectSettings
{
    private static readonly Lazy<ConfigFile> _settings = new(LoadSettings);

    /// <summary>The authored value of <paramref name="setting"/>, such as <c>gui/theme/custom</c>.</summary>
    public static Variant Get(string setting)
    {
        int split = setting.IndexOf('/', StringComparison.Ordinal);
        return _settings.Value.GetValue(setting[..split], setting[(split + 1)..]);
    }

    /// <summary>The project Theme the game sets in <c>gui/theme/custom</c>.</summary>
    public static Theme LoadTheme()
    {
        string path = Get("gui/theme/custom").AsString();
        return GD.Load<Theme>(path)
            ?? throw new InvalidOperationException($"The game's project theme '{path}' does not load.");
    }

    private static ConfigFile LoadSettings()
    {
        ConfigFile file = new();
        string path = GameProjectFiles.GlobalizePath("res://project.godot");
        Error error = file.Load(path);
        if (error != Error.Ok)
        {
            throw new InvalidOperationException($"Could not read the game's project settings '{path}': {error}.");
        }

        return file;
    }
}
