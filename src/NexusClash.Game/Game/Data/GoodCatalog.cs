using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Data;

/// <summary>Display information and Deposit definitions loaded from good_catalog.tres.</summary>
public static class GoodCatalog
{
    public const string DefaultCatalogPath = "res://Game/Data/good_catalog.tres";

    private readonly record struct GoodEntry(
        DefinitionId Id,
        string DisplayName,
        string Use,
        GoodDefinition Definition,
        Texture2D? Icon,
        PackedScene? DepositScene,
        int DepositYield);

    private static DefinitionId[]? _cachedAll;
    private static Dictionary<DefinitionId, GoodEntry>? _cachedById;

    /// <summary>Every Good in display order (strip, cost rows).</summary>
    public static DefinitionId[] All
    {
        get
        {
            EnsureLoaded();
            return _cachedAll!;
        }
    }

    public static GoodDefinition? GetDefinition(DefinitionId good)
    {
        EnsureLoaded();
        return _cachedById!.TryGetValue(good, out GoodEntry entry) ? entry.Definition : null;
    }

    internal static DepositDefinition? GetDepositDefinition(DefinitionId good)
    {
        EnsureLoaded();
        if (!_cachedById!.TryGetValue(good, out GoodEntry entry) || entry.DepositScene == null)
        {
            return null;
        }

        return new DepositDefinition(entry.DepositScene, entry.DepositYield);
    }

    public static string GetDisplayName(DefinitionId good)
    {
        EnsureLoaded();
        return _cachedById!.TryGetValue(good, out GoodEntry entry) ? entry.DisplayName : string.Empty;
    }

    /// <summary>What the Good is for, in one line.</summary>
    public static string GetUse(DefinitionId good)
    {
        EnsureLoaded();
        return _cachedById!.TryGetValue(good, out GoodEntry entry) ? entry.Use : string.Empty;
    }

    public static Texture2D? GetIcon(DefinitionId good)
    {
        EnsureLoaded();
        return _cachedById!.TryGetValue(good, out GoodEntry entry) ? entry.Icon : null;
    }

    /// <summary>The colour of the Good's Deposits on the Minimap and the Map preview.</summary>
    public static Color GetMapColor(DefinitionId good) => GetDefinition(good)?.MapColor ?? Colors.White;

    /// <summary>The fill of a cargo bar holding the Good; white for none.</summary>
    public static Color GetBarColor(DefinitionId? good) => good is { } held ? GetDefinition(held)?.BarColor ?? Colors.White : Colors.White;

    /// <summary>
    /// The Goods still missing from <paramref name="available"/> to pay
    /// <paramref name="cost"/>, in running text: "3 Metal", "3 Metal and 2 Crystal",
    /// "5 Wood, 3 Metal and 2 Crystal". With <paramref name="qualifier"/> "more ":
    /// "5 more Wood and 12 more Ore". Empty when nothing is missing.
    /// </summary>
    public static string FormatMissing(GoodAmounts cost, GoodAmounts available, string qualifier = "")
    {
        DefinitionId[] order = All;
        List<string> parts = new(order.Length);
        for (int i = 0; i < order.Length; i++)
        {
            int missing = cost[order[i]] - available[order[i]];
            if (missing > 0)
            {
                parts.Add($"{missing} {qualifier}{GetDisplayName(order[i])}");
            }
        }

        if (parts.Count == 0)
        {
            return string.Empty;
        }

        if (parts.Count == 1)
        {
            return parts[0];
        }

        return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[^1];
    }

    public static void Reload()
    {
        _cachedAll = null;
        _cachedById = null;
    }

    private static void EnsureLoaded()
    {
        if (_cachedAll != null && _cachedById != null)
        {
            return;
        }

        GoodCatalogResource catalog = ResourceLoader.Load<GoodCatalogResource>(DefaultCatalogPath)
            ?? throw new InvalidOperationException($"Failed to load GoodCatalogResource at {DefaultCatalogPath}.");

        List<DefinitionId> order = new(catalog.Goods.Length);
        Dictionary<DefinitionId, GoodEntry> byId = new(catalog.Goods.Length);
        for (int i = 0; i < catalog.Goods.Length; i++)
        {
            GoodDefinition? def = catalog.Goods[i];
            if (def == null)
            {
                continue;
            }

            DefinitionId id = def.GoodId;
            order.Add(id);
            GoodEntry entry = new(
                id,
                def.DisplayName,
                def.Use,
                def,
                def.Icon,
                def.DepositScene,
                def.DepositYield);
            if (!byId.TryAdd(id, entry))
            {
                throw new InvalidOperationException($"More than one Good \"{id}\" in {DefaultCatalogPath}.");
            }
        }

        _cachedAll = order.ToArray();
        _cachedById = byId;
    }
}
