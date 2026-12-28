using System;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.World.Environments;

namespace NexusClash.Match;

/// <summary>
/// For developers: covers the Mineral Planet with the rocks that are ready but not listed there yet (<see cref="MatchRulesResource.UnlistedFills"/>), in every match of this run of the game. The user
/// argument <c>-- --fills</c> turns it on. Nothing in the menu does, and it is off by default.
/// </summary>
public static class FillSwitch
{
    private const string Argument = "--fills";

    private static bool? _isOn;

    public static bool IsOn
    {
        get => _isOn ??= OS.GetCmdlineUserArgs().Contains(Argument);
        set
        {
            _isOn = value;
            MatchConfig.ReloadDefaults();
        }
    }

    /// <summary>A copy of <paramref name="rules"/> whose worlds have their fills.</summary>
    public static MatchRulesResource List(MatchRulesResource rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var filled = (MatchRulesResource)rules.Duplicate();
        filled.EnvironmentCatalog = new EnvironmentCatalogResource
        {
            Environments = [.. rules.EnvironmentCatalog!.Environments.Select(world => UnlistedFillDefinition.List(rules.UnlistedFills, world))],
        };
        return filled;
    }
}
