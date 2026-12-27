using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace NexusClash.App;

/// <summary>Which of the hints for a first match this player has seen, so that each comes once.</summary>
public sealed partial class GameSettings
{
    public const string SeenHintsKey = "seen_hints";

    private readonly SortedSet<string> _seenHints = new(StringComparer.Ordinal);

    public bool HasSeenAnyHint
    {
        get { EnsureLoaded(); return _seenHints.Count > 0; }
    }

    public bool HasSeenHint(string hint)
    {
        EnsureLoaded();
        return _seenHints.Contains(hint);
    }

    public void SetHintSeen(string hint)
    {
        EnsureLoaded();
        if (_seenHints.Add(hint))
        {
            Save();
        }
    }

    /// <summary>Shows every hint again.</summary>
    public void ForgetHints()
    {
        EnsureLoaded();
        _seenHints.Clear();
        Save();
        Changed?.Invoke();
    }

    private void ReadHints(ConfigFile cfg)
    {
        _seenHints.Clear();
        _seenHints.UnionWith((string[])cfg.GetValue(SectionName, SeenHintsKey, Array.Empty<string>()));
    }

    private void WriteHints(ConfigFile cfg) => cfg.SetValue(SectionName, SeenHintsKey, _seenHints.ToArray());
}
