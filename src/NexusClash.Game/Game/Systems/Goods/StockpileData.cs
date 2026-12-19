using System;

namespace NexusClash.Systems.Goods;

[Serializable]
/// <summary>Immutable value bundle of quantities for all five Goods.</summary>
public struct GoodAmounts
{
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

/// <summary>Mutable per-side Goods inventory raising <see cref="Changed"/> whenever quantities change.</summary>
public sealed class Stockpile
{
    private readonly int[] counts = new int[5];

    public event Action<Stockpile>? Changed;

    public Stockpile(GoodAmounts initial)
    {
        Reset(initial);
    }

    public int Wood => counts[(int)GoodType.Wood];
    public int Ore => counts[(int)GoodType.Ore];
    public int Crystal => counts[(int)GoodType.Crystal];
    public int Metal => counts[(int)GoodType.Metal];
    public int Ammo => counts[(int)GoodType.Ammo];

    public GoodAmounts Amounts => new(Wood, Ore, Crystal, Metal, Ammo);

    public int Get(GoodType good)
    {
        return counts[(int)good];
    }

    public void Reset(GoodAmounts amounts)
    {
        counts[(int)GoodType.Wood] = Math.Max(0, amounts.Wood);
        counts[(int)GoodType.Ore] = Math.Max(0, amounts.Ore);
        counts[(int)GoodType.Crystal] = Math.Max(0, amounts.Crystal);
        counts[(int)GoodType.Metal] = Math.Max(0, amounts.Metal);
        counts[(int)GoodType.Ammo] = Math.Max(0, amounts.Ammo);
        Changed?.Invoke(this);
    }

    public void Add(GoodType good, int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        counts[(int)good] += amount;
        Changed?.Invoke(this);
    }

    public bool CanAfford(GoodAmounts cost)
    {
        return Wood >= cost.Wood
            && Ore >= cost.Ore
            && Crystal >= cost.Crystal
            && Metal >= cost.Metal
            && Ammo >= cost.Ammo;
    }

    public bool TrySpend(GoodAmounts cost)
    {
        if (!CanAfford(cost))
        {
            return false;
        }

        counts[(int)GoodType.Wood] -= cost.Wood;
        counts[(int)GoodType.Ore] -= cost.Ore;
        counts[(int)GoodType.Crystal] -= cost.Crystal;
        counts[(int)GoodType.Metal] -= cost.Metal;
        counts[(int)GoodType.Ammo] -= cost.Ammo;
        Changed?.Invoke(this);
        return true;
    }
}
