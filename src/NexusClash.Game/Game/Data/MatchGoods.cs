using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Data;

/// <summary>
/// The Goods of one match, in display order: those its rules bring, then the shipped ones they don't
/// replace. The HUD reads its cost rows, Stockpile bar and shortages from here.
/// </summary>
public sealed class MatchGoods
{
    private readonly Dictionary<DefinitionId, GoodDefinition> _own = new();

    /// <summary>The Goods of a match whose rules bring <paramref name="authored"/>; the shipped ones when null.</summary>
    public MatchGoods(GoodCatalogResource? authored)
    {
        List<DefinitionId> all = [];
        foreach (GoodDefinition? good in authored?.Goods ?? [])
        {
            if (good != null)
            {
                _own.Add(good.GoodId, good);
                all.Add(good.GoodId);
            }
        }

        All = [.. all, .. GoodCatalog.All.Except(all)];
    }

    /// <summary>The Goods of good_catalog.tres, for what shows outside a match.</summary>
    public static MatchGoods Shipped => new(null);

    /// <summary>Every Good in display order (strip, cost rows).</summary>
    public IReadOnlyList<DefinitionId> All { get; }

    public GoodDefinition? Find(DefinitionId good) => _own.TryGetValue(good, out GoodDefinition? own) ? own : GoodCatalog.GetDefinition(good);

    public string GetDisplayName(DefinitionId good) => Find(good)?.DisplayName ?? string.Empty;

    /// <summary>What the Good is for, in one line.</summary>
    public string GetUse(DefinitionId good) => Find(good)?.Use ?? string.Empty;

    public Texture2D? GetIcon(DefinitionId good) => Find(good)?.Icon;

    /// <summary><paramref name="amounts"/> in the order they are listed: "3 Metal + 2 Crystal".</summary>
    public string Format(GoodAmounts amounts) =>
        string.Join(" + ", ((IEnumerable<GoodAmount>)amounts).Select(amount => $"{amount.Amount} {GetDisplayName(amount.Good)}"));

    /// <summary>
    /// The Goods still missing from <paramref name="available"/> to pay
    /// <paramref name="cost"/>, in running text: "3 Metal", "3 Metal and 2 Crystal",
    /// "5 Wood, 3 Metal and 2 Crystal". With <paramref name="qualifier"/> "more ":
    /// "5 more Wood and 12 more Ore". Empty when nothing is missing.
    /// </summary>
    public string FormatMissing(GoodAmounts cost, GoodAmounts available, string qualifier = "")
    {
        List<string> parts = [];
        foreach (DefinitionId good in All)
        {
            int missing = cost[good] - available[good];
            if (missing > 0)
            {
                parts.Add($"{missing} {qualifier}{GetDisplayName(good)}");
            }
        }

        return parts.Count <= 1
            ? string.Concat(parts)
            : string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[^1];
    }
}
