using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Data;

/// <summary>Stable wire identifiers for Robot types.</summary>
public enum RobotType
{
    Worker = 0,
    CombatRobot = 1
}

/// <summary>The Robot half of the catalogue: lookup over robot_catalog.tres.</summary>
public sealed partial class BuildingCatalog
{
    public const string DefaultRobotCatalogPath = "res://Game/Data/robot_catalog.tres";

    private readonly record struct RobotEntry(
        RobotType Type,
        string DisplayName,
        string Description,
        RobotDefinition Definition,
        Texture2D? Icon);

    private static Dictionary<RobotType, RobotEntry>? _cachedRobotsByType;

    public static RobotDefinition? GetRobotDefinition(RobotType type)
    {
        EnsureRobotsLoaded();
        return _cachedRobotsByType!.TryGetValue(type, out RobotEntry entry) ? entry.Definition : null;
    }

    public static string GetRobotDisplayName(RobotType type)
    {
        EnsureRobotsLoaded();
        return _cachedRobotsByType!.TryGetValue(type, out RobotEntry entry) ? entry.DisplayName : string.Empty;
    }

    public static string GetRobotDescription(RobotType type)
    {
        EnsureRobotsLoaded();
        return _cachedRobotsByType!.TryGetValue(type, out RobotEntry entry) ? entry.Description : string.Empty;
    }

    public static Texture2D? GetRobotIcon(RobotType type)
    {
        EnsureRobotsLoaded();
        return _cachedRobotsByType!.TryGetValue(type, out RobotEntry entry) ? entry.Icon : null;
    }

    private static void ReloadRobots() => _cachedRobotsByType = null;

    private static void EnsureRobotsLoaded()
    {
        if (_cachedRobotsByType != null)
        {
            return;
        }

        RobotCatalogResource catalog = ResourceLoader.Load<RobotCatalogResource>(DefaultRobotCatalogPath)
            ?? throw new InvalidOperationException($"Failed to load RobotCatalogResource at {DefaultRobotCatalogPath}.");

        Dictionary<RobotType, RobotEntry> byType = new(catalog.Robots.Length);
        for (int i = 0; i < catalog.Robots.Length; i++)
        {
            RobotDefinition? def = catalog.Robots[i];
            if (def == null)
            {
                continue;
            }

            byType[def.Type] = new RobotEntry(
                def.Type,
                def.DisplayName,
                def.Description,
                def,
                def.Icon);
        }

        _cachedRobotsByType = byType;
    }
}
