using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Heroes;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Data;

/// <summary>
/// The Units a match uses, found by definition id and listed in their authored order: what the
/// production panel, the Idle finder, the views and the HUD read a Unit's name, icon, scene and cost from.
/// </summary>
public sealed class UnitCatalog
{
    public const string DefaultUnitCatalogPath = "res://Game/Data/unit_catalog.tres";

    private static UnitCatalog? _default;
    private static UnitCatalogResource? _defaultResource;

    private readonly Dictionary<DefinitionId, UnitDefinition> _byId;

    private UnitCatalog(IReadOnlyList<UnitDefinition> units, Dictionary<DefinitionId, UnitDefinition> byId)
    {
        All = units;
        _byId = byId;
    }

    /// <summary>The catalogue authored in unit_catalog.tres.</summary>
    public static UnitCatalog Default
    {
        get
        {
            if (_default == null)
            {
                _defaultResource = ResourceLoader.Load<UnitCatalogResource>(DefaultUnitCatalogPath)
                    ?? throw new InvalidOperationException($"Failed to load UnitCatalogResource at {DefaultUnitCatalogPath}.");
                _default = Build(_defaultResource, fallback: null);
            }

            return _default;
        }
    }

    /// <summary>Every Unit, in production panel and hotkey order.</summary>
    public IReadOnlyList<UnitDefinition> All { get; }

    /// <summary>The Unit each Side starts with: the first that gathers.</summary>
    public UnitDefinition Worker
    {
        get
        {
            foreach (UnitDefinition unit in All)
            {
                if (unit.CanGather)
                {
                    return unit;
                }
            }

            throw new InvalidOperationException("The Unit catalogue has no Unit that gathers.");
        }
    }

    /// <summary>
    /// The catalogue of <paramref name="authored"/>, followed by the default Units it does not
    /// author; the default catalogue when null.
    /// </summary>
    public static UnitCatalog For(UnitCatalogResource? authored)
    {
        UnitCatalog standard = Default;
        return authored == null || ReferenceEquals(authored, _defaultResource) ? standard : Build(authored, standard);
    }

    public static void Reload()
    {
        _default = null;
        _defaultResource = null;
    }

    public UnitDefinition? Find(DefinitionId id) => _byId.GetValueOrDefault(id);

    public bool TryFind(DefinitionId id, [NotNullWhen(true)] out UnitDefinition? unit) => _byId.TryGetValue(id, out unit);

    /// <summary>The Hero's ability named <paramref name="id"/>, also when it is what one means without combat; null when no Unit has it.</summary>
    public AbilityDefinition? FindAbility(DefinitionId id)
    {
        foreach (UnitDefinition unit in All)
        {
            foreach (AbilityDefinition ability in unit.Abilities)
            {
                if (ability.Id == id.Value)
                {
                    return ability;
                }

                if (ability.WithoutCombat is { } other && other.Id == id.Value)
                {
                    return other;
                }
            }
        }

        return null;
    }

    /// <summary>The Unit's name for the player, or its id when the catalogue has no such Unit.</summary>
    public string GetDisplayName(DefinitionId id) => Find(id)?.DisplayName ?? id.Value;

    private static UnitCatalog Build(UnitCatalogResource authored, UnitCatalog? fallback)
    {
        (List<UnitDefinition> all, Dictionary<DefinitionId, UnitDefinition> byId) =
            CatalogIds.Index(authored.Units, r => r.Id, r => r.DisplayName, "Unit", authored.ResourcePath);
        foreach (UnitDefinition unit in fallback?.All ?? [])
        {
            if (byId.TryAdd(unit.DefinitionId, unit))
            {
                all.Add(unit);
            }
        }

        return new UnitCatalog(all, byId);
    }
}
