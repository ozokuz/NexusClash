using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Data;

/// <summary>Display information and Deposit definitions loaded from good_catalog.tres.</summary>
public static class GoodCatalog
{
    public const string DefaultCatalogPath = "res://Game/Data/good_catalog.tres";

    private readonly record struct GoodEntry(
        GoodType Type,
        string DisplayName,
        string Use,
        GoodDefinition Definition,
        Texture2D? Icon,
        PackedScene? DepositScene,
        int DepositYield);

    private static GoodCatalogResource? _cachedCatalog;
    private static GoodType[]? _cachedAll;
    private static Dictionary<GoodType, GoodEntry>? _cachedByType;

    /// <summary>Every Good in display order (strip, cost rows).</summary>
    public static GoodType[] All
    {
        get
        {
            EnsureLoaded();
            return _cachedAll!;
        }
    }

    public static GoodDefinition? GetDefinition(GoodType good)
    {
        EnsureLoaded();
        return _cachedByType!.TryGetValue(good, out GoodEntry entry) ? entry.Definition : null;
    }

    internal static DepositDefinition? GetDepositDefinition(GoodType good)
    {
        EnsureLoaded();
        if (!_cachedByType!.TryGetValue(good, out GoodEntry entry) || entry.DepositScene == null)
        {
            return null;
        }

        return new DepositDefinition(entry.DepositScene, entry.DepositYield);
    }

    public static string GetDisplayName(GoodType good)
    {
        EnsureLoaded();
        return _cachedByType!.TryGetValue(good, out GoodEntry entry) ? entry.DisplayName : string.Empty;
    }

    /// <summary>What the Good is for, in one line.</summary>
    public static string GetUse(GoodType good)
    {
        EnsureLoaded();
        return _cachedByType!.TryGetValue(good, out GoodEntry entry) ? entry.Use : string.Empty;
    }

    public static Texture2D? GetIcon(GoodType good)
    {
        EnsureLoaded();
        return _cachedByType!.TryGetValue(good, out GoodEntry entry) ? entry.Icon : null;
    }

    /// <summary>
    /// The Goods still missing from <paramref name="available"/> to pay
    /// <paramref name="cost"/>, in running text: "3 Metal", "3 Metal and 2 Crystal",
    /// "5 Wood, 3 Metal and 2 Crystal". With <paramref name="qualifier"/> "more ":
    /// "5 more Wood and 12 more Ore". Empty when nothing is missing.
    /// </summary>
    public static string FormatMissing(GoodAmounts cost, GoodAmounts available, string qualifier = "")
    {
        GoodType[] order = All;
        List<string> parts = new(order.Length);
        for (int i = 0; i < order.Length; i++)
        {
            int missing = cost.Get(order[i]) - available.Get(order[i]);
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
        _cachedCatalog = null;
        _cachedAll = null;
        _cachedByType = null;
    }

    private static void EnsureLoaded()
    {
        if (_cachedAll != null && _cachedByType != null)
        {
            return;
        }

        GoodCatalogResource catalog = ResourceLoader.Load<GoodCatalogResource>(DefaultCatalogPath)
            ?? throw new InvalidOperationException($"Failed to load GoodCatalogResource at {DefaultCatalogPath}.");

        List<GoodType> order = new(catalog.Goods.Length);
        Dictionary<GoodType, GoodEntry> byType = new(catalog.Goods.Length);
        for (int i = 0; i < catalog.Goods.Length; i++)
        {
            GoodDefinition? def = catalog.Goods[i];
            if (def == null)
            {
                continue;
            }

            order.Add(def.Type);
            byType[def.Type] = new GoodEntry(
                def.Type,
                def.DisplayName,
                def.Use,
                def,
                def.Icon,
                def.DepositScene,
                def.DepositYield);
        }

        _cachedCatalog = catalog;
        _cachedAll = order.ToArray();
        _cachedByType = byType;
    }
}
