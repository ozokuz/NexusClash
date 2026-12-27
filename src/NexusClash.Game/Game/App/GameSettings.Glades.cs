using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.App;

/// <summary>Which places were in the Glades of the last matches this machine hosted, so that the next one prefers others. It is written down when a match is left: before that it would tell what is in there.</summary>
public sealed partial class GameSettings
{
    public const string UsedCentresKey = "used_glade_centres";

    /// <summary>How many it remembers.</summary>
    public const int MostUsedCentres = 20;

    private readonly List<string> _usedCentres = [];

    /// <summary>The last ones, the newest at the end.</summary>
    public IReadOnlyList<DefinitionId> UsedCentres
    {
        get
        {
            EnsureLoaded();
            return [.. _usedCentres.Select(centre => new DefinitionId(centre))];
        }
    }

    /// <summary>Remembers those of a match that is over.</summary>
    public void AddUsedCentres(IReadOnlyCollection<DefinitionId> centres)
    {
        ArgumentNullException.ThrowIfNull(centres);
        if (centres.Count == 0)
        {
            return;
        }

        EnsureLoaded();
        string[] all = [.. _usedCentres.Where(used => !centres.Contains(new DefinitionId(used))), .. centres.Select(centre => centre.Value)];
        _usedCentres.Clear();
        _usedCentres.AddRange(all.TakeLast(MostUsedCentres));
        Save();
    }

    private void ReadUsedCentres(ConfigFile cfg)
    {
        _usedCentres.Clear();
        _usedCentres.AddRange(((string[])cfg.GetValue(SectionName, UsedCentresKey, Array.Empty<string>())).Where(centre => centre.Length > 0).TakeLast(MostUsedCentres));
    }

    private void WriteUsedCentres(ConfigFile cfg) => cfg.SetValue(SectionName, UsedCentresKey, _usedCentres.ToArray());
}
