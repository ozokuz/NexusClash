using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Systems.Goods;

namespace NexusClash.Data;

/// <summary>Stable wire identifiers for building types.</summary>
public enum BuildingType
{
    HQ = 0,
    WoodStation = 1,
    OreStation = 2,
    CrystalStation = 3,
    MetalFactory = 4,
    RobotFactory = 5,
    MunitionsFactory = 6,
    Turret = 7
}

/// <summary>Stable wire identifiers for Robot types.</summary>
public enum RobotType
{
    Worker = 0,
    CombatRobot = 1
}

/// <summary>Lookup facade over building_catalog.tres and robot_catalog.tres.</summary>
public static class BuildingCatalog
{
    public const string DefaultBuildingCatalogPath = "res://Game/Data/building_catalog.tres";
    public const string DefaultRobotCatalogPath = "res://Game/Data/robot_catalog.tres";

    private readonly record struct BuildingEntry(
        BuildingType Type,
        string DisplayName,
        string Description,
        bool Buildable,
        Vector2 FootprintSize,
        bool IsResourceStation,
        RawResourceType StationResourceType,
        bool IsAutomaticFactory,
        bool IsRobotFactory,
        BuildingDefinition Definition,
        Texture2D? PreviewIcon,
        PackedScene? Scene);

    private readonly record struct RobotEntry(
        RobotType Type,
        string DisplayName,
        string Description,
        RobotDefinition Definition,
        Texture2D? Icon);

    private static BuildingCatalogResource? _cachedBuildingCatalog;
    private static RobotCatalogResource? _cachedRobotCatalog;
    private static BuildingType[]? _cachedBuildableTypes;
    private static Dictionary<BuildingType, BuildingEntry>? _cachedBuildingsByType;
    private static Dictionary<RobotType, RobotEntry>? _cachedRobotsByType;

    public static BuildingType[] BuildableTypes
    {
        get
        {
            EnsureBuildingsLoaded();
            return _cachedBuildableTypes!;
        }
    }

    public static BuildingDefinition? GetBuildingDefinition(BuildingType type)
    {
        EnsureBuildingsLoaded();
        return _cachedBuildingsByType!.TryGetValue(type, out BuildingEntry entry) ? entry.Definition : null;
    }

    public static RobotDefinition? GetRobotDefinition(RobotType type)
    {
        EnsureRobotsLoaded();
        return _cachedRobotsByType!.TryGetValue(type, out RobotEntry entry) ? entry.Definition : null;
    }

    /// <summary>How many of <paramref name="type"/> a Side may have at once, Construction sites included; 0 means no limit.</summary>
    public static int GetMaxPerSide(BuildingType type)
    {
        EnsureBuildingsLoaded();
        return _cachedBuildingsByType!.TryGetValue(type, out BuildingEntry entry) ? entry.Definition.MaxPerSide : 0;
    }

    public static string GetDisplayName(BuildingType type)
    {
        EnsureBuildingsLoaded();
        return _cachedBuildingsByType!.TryGetValue(type, out BuildingEntry entry) ? entry.DisplayName : "Building";
    }

    public static string GetDescription(BuildingType type)
    {
        EnsureBuildingsLoaded();
        return _cachedBuildingsByType!.TryGetValue(type, out BuildingEntry entry) ? entry.Description : string.Empty;
    }

    public static Vector2 GetFootprintSize(BuildingType type)
    {
        EnsureBuildingsLoaded();
        return _cachedBuildingsByType!.TryGetValue(type, out BuildingEntry entry) ? entry.FootprintSize : Vector2.Zero;
    }

    public static PackedScene? GetBuildingScene(BuildingType type)
    {
        EnsureBuildingsLoaded();
        return _cachedBuildingsByType!.TryGetValue(type, out BuildingEntry entry) ? entry.Scene : null;
    }

    public static Texture2D? GetPreviewIcon(BuildingType type)
    {
        EnsureBuildingsLoaded();
        return _cachedBuildingsByType!.TryGetValue(type, out BuildingEntry entry) ? entry.PreviewIcon : null;
    }

    public static bool IsResourceStation(BuildingType type)
    {
        EnsureBuildingsLoaded();
        return _cachedBuildingsByType!.TryGetValue(type, out BuildingEntry entry) && entry.IsResourceStation;
    }

    public static bool IsAutomaticFactory(BuildingType type)
    {
        EnsureBuildingsLoaded();
        return _cachedBuildingsByType!.TryGetValue(type, out BuildingEntry entry) && entry.IsAutomaticFactory;
    }

    public static bool IsRobotFactory(BuildingType type)
    {
        EnsureBuildingsLoaded();
        return _cachedBuildingsByType!.TryGetValue(type, out BuildingEntry entry) && entry.IsRobotFactory;
    }

    public static bool IsFactory(BuildingType type)
    {
        return IsAutomaticFactory(type) || IsRobotFactory(type);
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

    public static string FormatShortage(GoodAmounts cost, Stockpile? stockpile)
    {
        if (stockpile == null)
        {
            return "Missing Stockpile";
        }

        GoodType[] order = GoodCatalog.All;
        List<string> missing = new(order.Length);
        for (int i = 0; i < order.Length; i++)
        {
            GoodType good = order[i];
            int required = cost.Get(good);
            int available = stockpile.Get(good);
            if (available < required)
            {
                missing.Add($"{required} {GoodCatalog.GetDisplayName(good)} (have {available})");
            }
        }

        return missing.Count > 0 ? $"Need {string.Join(", ", missing)}" : string.Empty;
    }

    public static bool TryGetStationResourceType(BuildingType type, out RawResourceType resourceType)
    {
        EnsureBuildingsLoaded();
        if (_cachedBuildingsByType!.TryGetValue(type, out BuildingEntry entry) && entry.IsResourceStation)
        {
            resourceType = entry.StationResourceType;
            return true;
        }

        resourceType = RawResourceType.Wood;
        return false;
    }

    public static void Reload()
    {
        _cachedBuildingCatalog = null;
        _cachedRobotCatalog = null;
        _cachedBuildableTypes = null;
        _cachedBuildingsByType = null;
        _cachedRobotsByType = null;
    }

    private static void EnsureBuildingsLoaded()
    {
        if (_cachedBuildableTypes != null && _cachedBuildingsByType != null)
        {
            return;
        }

        BuildingCatalogResource catalog = ResourceLoader.Load<BuildingCatalogResource>(DefaultBuildingCatalogPath)
            ?? throw new InvalidOperationException($"Failed to load BuildingCatalogResource at {DefaultBuildingCatalogPath}.");

        List<BuildingType> buildable = new(catalog.Buildings.Length);
        Dictionary<BuildingType, BuildingEntry> byType = new(catalog.Buildings.Length);
        for (int i = 0; i < catalog.Buildings.Length; i++)
        {
            BuildingDefinition? def = catalog.Buildings[i];
            if (def == null)
            {
                continue;
            }

            byType[def.Type] = new BuildingEntry(
                def.Type,
                def.DisplayName,
                def.Description,
                def.Buildable,
                def.FootprintSize,
                def.IsResourceStation,
                def.StationResourceType,
                def.IsAutomaticFactory,
                def.IsRobotFactory,
                def,
                def.PreviewIcon,
                def.Scene);

            if (def.Buildable)
            {
                buildable.Add(def.Type);
            }
        }

        _cachedBuildingCatalog = catalog;
        _cachedBuildableTypes = buildable.ToArray();
        _cachedBuildingsByType = byType;
    }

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

        _cachedRobotCatalog = catalog;
        _cachedRobotsByType = byType;
    }
}
