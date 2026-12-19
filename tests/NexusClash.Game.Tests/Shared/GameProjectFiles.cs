using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Godot;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Disk paths of game files. gdUnit4 mounts the game into this test project's <c>res://</c> from a
/// resource pack, so <see cref="ProjectSettings.GlobalizePath"/> points into the test project; tests
/// that read a game file from disk (a raw image, a C# source) resolve it in the game project instead.
/// </summary>
internal static class GameProjectFiles
{
    private const string ReferenceMetadataKey = "GdUnit4.GodotProjectReference";

    private static readonly Lazy<string> _projectDir = new(FindProjectDir);

    /// <summary>The absolute path of <paramref name="resPath"/> (a <c>res://</c> path) in the game project.</summary>
    public static string GlobalizePath(string resPath)
    {
        if (!resPath.StartsWith("res://", StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{resPath}' is not a res:// path.", nameof(resPath));
        }

        return Path.GetFullPath(Path.Combine(_projectDir.Value, resPath["res://".Length..]));
    }

    private static string FindProjectDir()
    {
        // gdUnit4's build writes each referenced Godot project as assembly metadata, relative to this project.
        string relative = typeof(GameProjectFiles).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == ReferenceMetadataKey).Value!;
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), relative));
    }
}
