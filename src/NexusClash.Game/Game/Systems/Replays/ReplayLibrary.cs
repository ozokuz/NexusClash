using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using NexusClash.Simulation.Replays;

namespace NexusClash.Systems.Replays;

/// <summary>A saved Replay: its file and its header.</summary>
public sealed record ReplayEntry(string Path, ReplayHeader Header);

/// <summary>
/// The saved Replays, one file each in <see cref="Directory"/> (<c>user://replays/</c> by default).
/// Lists them by header alone, newest first, and loads, keeps or deletes one by path. Saving keeps
/// the newest <see cref="NewestKeptCount"/> plus every Replay marked Kept and removes the rest.
/// </summary>
public sealed class ReplayLibrary
{
    public const string DefaultDirectory = "user://replays/";
    public const string FileExtension = ".rcreplay";

    /// <summary>How many of the newest Replays are kept automatically; older ones go unless marked Kept.</summary>
    public const int NewestKeptCount = 30;

    /// <summary>Overrides <see cref="DefaultDirectory"/>; the test run points it away from the player's Replays.</summary>
    public const string DirectoryEnvironmentVariable = "NEXUSCLASH_REPLAYS_DIR";

    private static ReplayLibrary? _standard;

    public ReplayLibrary(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        Directory = directory;
    }

    /// <summary>The library matches save to and Guests store received Replays in.</summary>
    public static ReplayLibrary Default => _standard ??= new ReplayLibrary(ResolveDefaultDirectory());

    /// <summary>The folder, as a Godot path such as <c>user://replays/</c> or an absolute path.</summary>
    public string Directory { get; }

    private string GlobalDirectory => ProjectSettings.GlobalizePath(Directory);

    /// <summary>Writes <paramref name="replay"/> to a new file named after its date and returns its path.</summary>
    public string Save(Replay replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        System.IO.Directory.CreateDirectory(GlobalDirectory);
        string stem = "replay-" + replay.Header.RecordedAtUtc().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string path = System.IO.Path.Combine(GlobalDirectory, stem + FileExtension);
        for (int i = 2; File.Exists(path); i++)
        {
            path = System.IO.Path.Combine(GlobalDirectory, $"{stem}-{i}{FileExtension}");
        }

        File.WriteAllBytes(path, ReplayCodec.Encode(replay));
        Prune();
        return path;
    }

    /// <summary>
    /// Deletes every Replay older than the newest <see cref="NewestKeptCount"/> that isn't marked
    /// Kept, and returns how many it deleted. Kept Replays are never removed here.
    /// </summary>
    public int Prune()
    {
        IReadOnlyList<ReplayEntry> entries = List();
        int deleted = 0;
        for (int i = NewestKeptCount; i < entries.Count; i++)
        {
            if (!entries[i].Header.Kept && Delete(entries[i].Path))
            {
                deleted++;
            }
        }

        return deleted;
    }

    /// <summary>Every readable Replay, newest first; files that aren't Replays are left out.</summary>
    public IReadOnlyList<ReplayEntry> List()
    {
        List<ReplayEntry> entries = new();
        if (!System.IO.Directory.Exists(GlobalDirectory))
        {
            return entries;
        }

        foreach (string path in System.IO.Directory.GetFiles(GlobalDirectory, "*" + FileExtension))
        {
            try
            {
                entries.Add(new ReplayEntry(path, ReplayCodec.DecodeHeader(File.ReadAllBytes(path))));
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException)
            {
            }
        }

        entries.Sort((a, b) => b.Header.RecordedAtUtc().CompareTo(a.Header.RecordedAtUtc()));
        return entries;
    }

    /// <summary>Reads the Replay at <paramref name="path"/>; throws <see cref="InvalidDataException"/> when it isn't one.</summary>
    public static Replay Load(string path) => ReplayCodec.Decode(File.ReadAllBytes(ProjectSettings.GlobalizePath(path)));

    /// <summary>Marks the Replay at <paramref name="path"/> Kept, or no longer Kept.</summary>
    public static void SetKept(string path, bool kept)
    {
        Replay replay = Load(path);
        File.WriteAllBytes(ProjectSettings.GlobalizePath(path), ReplayCodec.Encode(replay.WithHeader(replay.Header with { Kept = kept })));
    }

    /// <summary>Deletes the Replay at <paramref name="path"/>; false when there was none.</summary>
    public static bool Delete(string path)
    {
        string global = ProjectSettings.GlobalizePath(path);
        if (!File.Exists(global))
        {
            return false;
        }

        File.Delete(global);
        return true;
    }

    private static string ResolveDefaultDirectory()
    {
        string? overridden = System.Environment.GetEnvironmentVariable(DirectoryEnvironmentVariable);
        return string.IsNullOrEmpty(overridden) ? DefaultDirectory : overridden;
    }
}
