using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Goods;

/// <summary>Immutable value bundle of quantities for all five Goods.</summary>
[Serializable]
public struct GoodAmounts
{
    private static readonly FrozenDictionary<DefinitionId, GoodType> _goodsById = new Dictionary<DefinitionId, GoodType>
    {
        [new DefinitionId("wood")] = GoodType.Wood,
        [new DefinitionId("ore")] = GoodType.Ore,
        [new DefinitionId("crystal")] = GoodType.Crystal,
        [new DefinitionId("metal")] = GoodType.Metal,
        [new DefinitionId("ammo")] = GoodType.Ammo,
    }.ToFrozenDictionary();

    public int Wood;
    public int Ore;
    public int Crystal;
    public int Metal;
    public int Ammo;

    public GoodAmounts(int wood, int ore, int crystal = 0, int metal = 0, int ammo = 0)
    {
        this.Wood = wood;
        this.Ore = ore;
        this.Crystal = crystal;
        this.Metal = metal;
        this.Ammo = ammo;
    }

    /// <summary>The amounts a definition record lists, summed per Good; an unknown Good id throws.</summary>
    public static GoodAmounts From(ValueList<GoodAmount> amounts)
    {
        int[] counts = new int[5];
        foreach (GoodAmount amount in amounts)
        {
            if (!_goodsById.TryGetValue(amount.Good, out GoodType good))
            {
                throw new ArgumentException($"Unknown Good \"{amount.Good}\".", nameof(amounts));
            }

            counts[(int)good] += amount.Amount;
        }

        return new GoodAmounts(counts[0], counts[1], counts[2], counts[3], counts[4]);
    }

    /// <summary>True when these amounts hold at least <paramref name="cost"/> of every Good.</summary>
    public readonly bool Covers(GoodAmounts cost) =>
        Wood >= cost.Wood && Ore >= cost.Ore && Crystal >= cost.Crystal && Metal >= cost.Metal && Ammo >= cost.Ammo;

    public int Get(GoodType good)
    {
        return good switch
        {
            GoodType.Wood => Wood,
            GoodType.Ore => Ore,
            GoodType.Crystal => Crystal,
            GoodType.Metal => Metal,
            GoodType.Ammo => Ammo,
            _ => 0
        };
    }
}
