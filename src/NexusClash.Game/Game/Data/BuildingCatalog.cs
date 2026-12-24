using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Data;

/// <summary>
/// The buildings a match uses, found by definition id and listed in their authored order: what the
/// Build bar, placement, the views and the HUD read a building's name, icon, scene and cost from.
/// </summary>
public sealed class BuildingCatalog
{
    public const string DefaultBuildingCatalogPath = "res://Game/Data/building_catalog.tres";

    private static BuildingCatalog? _default;
    private static BuildingCatalogResource? _defaultResource;

    private readonly Dictionary<DefinitionId, BuildingDefinition> _byId;

    private BuildingCatalog(IReadOnlyList<BuildingDefinition> buildings, Dictionary<DefinitionId, BuildingDefinition> byId)
    {
        All = buildings;
        _byId = byId;
        List<DefinitionId> buildable = [];
        foreach (BuildingDefinition building in buildings)
        {
            if (building.Buildable)
            {
                buildable.Add(building.DefinitionId);
            }
        }

        Buildable = buildable.ToArray();
    }

    /// <summary>The catalogue authored in building_catalog.tres.</summary>
    public static BuildingCatalog Default
    {
        get
        {
            if (_default == null)
            {
                _defaultResource = ResourceLoader.Load<BuildingCatalogResource>(DefaultBuildingCatalogPath)
                    ?? throw new InvalidOperationException($"Failed to load BuildingCatalogResource at {DefaultBuildingCatalogPath}.");
                _default = Build(_defaultResource, fallback: null);
            }

            return _default;
        }
    }

    public IReadOnlyList<BuildingDefinition> All { get; }

    /// <summary>The ids a player can place, in Build bar and hotkey order.</summary>
    public DefinitionId[] Buildable { get; }

    /// <summary>The first HQ listed, for what every HQ shares, such as its footprint; a Side starts with its Faction's.</summary>
    public BuildingDefinition Hq
    {
        get
        {
            foreach (BuildingDefinition building in All)
            {
                if (building.IsHq)
                {
                    return building;
                }
            }

            throw new InvalidOperationException("The building catalogue has no HQ.");
        }
    }

    /// <summary>
    /// The catalogue of <paramref name="authored"/>, followed by the default buildings it does not
    /// author; the default catalogue when null.
    /// </summary>
    public static BuildingCatalog For(BuildingCatalogResource? authored)
    {
        BuildingCatalog standard = Default;
        return authored == null || ReferenceEquals(authored, _defaultResource) ? standard : Build(authored, standard);
    }

    public static void Reload()
    {
        _default = null;
        _defaultResource = null;
    }

    public BuildingDefinition? Find(DefinitionId id) => _byId.GetValueOrDefault(id);

    public bool TryFind(DefinitionId id, [NotNullWhen(true)] out BuildingDefinition? building) => _byId.TryGetValue(id, out building);

    /// <summary>The building's name for the player, or its id when the catalogue has no such building.</summary>
    public string GetDisplayName(DefinitionId id) => Find(id)?.DisplayName ?? id.Value;

    private static BuildingCatalog Build(BuildingCatalogResource authored, BuildingCatalog? fallback)
    {
        (List<BuildingDefinition> all, Dictionary<DefinitionId, BuildingDefinition> byId) =
            CatalogIds.Index(authored.Buildings, b => b.Id, b => b.DisplayName, "building", authored.ResourcePath);
        foreach (BuildingDefinition building in fallback?.All ?? [])
        {
            if (byId.TryAdd(building.DefinitionId, building))
            {
                all.Add(building);
            }
        }

        return new BuildingCatalog(all, byId);
    }
}
