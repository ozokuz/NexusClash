using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.App;

/// <summary>The Goods the player starred for the small Market, for each Faction, as another one needs other Goods. Only a choice that the player made is kept.</summary>
public sealed partial class GameSettings
{
    private const string StarsSectionName = "market_stars";

    private readonly SortedDictionary<string, DefinitionId[]> _stars = new(StringComparer.Ordinal);

    /// <summary>The Goods starred for <paramref name="faction"/>, which can be none; null while the player chose nothing.</summary>
    public IReadOnlyList<DefinitionId>? StarsOf(string faction)
    {
        EnsureLoaded();
        return _stars.GetValueOrDefault(faction);
    }

    public void SetStarsOf(string faction, IEnumerable<DefinitionId> goods)
    {
        EnsureLoaded();
        _stars[faction] = [.. goods];
        Save();
    }

    private void ReadStars(ConfigFile cfg)
    {
        _stars.Clear();
        foreach (string faction in cfg.HasSection(StarsSectionName) ? cfg.GetSectionKeys(StarsSectionName) : [])
        {
            if (cfg.GetValue(StarsSectionName, faction) is { VariantType: Variant.Type.PackedStringArray } goods)
            {
                _stars[faction] = [.. goods.AsStringArray().Where(good => good.Length > 0).Select(good => new DefinitionId(good))];
            }
        }
    }

    private void WriteStars(ConfigFile cfg)
    {
        foreach ((string faction, DefinitionId[] goods) in _stars)
        {
            cfg.SetValue(StarsSectionName, faction, goods.Select(good => good.Value).ToArray());
        }
    }
}
