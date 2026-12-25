using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The Hoard rule of a Faction: the Goods its Sides leave unspent add up, each by its
/// <see cref="GoodRecord.HoardWeight"/>, and every full <see cref="WeightPerLevel"/> of them is a level that makes
/// all the Side's Units deal more damage and take less.
/// </summary>
public sealed record HoardRecord
{
    /// <summary>What the Rule state of this rule goes by.</summary>
    public static readonly DefinitionId Rule = new("hoard");

    /// <summary>How much Hoard one level takes.</summary>
    public int WeightPerLevel { get; init; }

    /// <summary>The highest level; more Hoard adds nothing.</summary>
    public int MaxLevel { get; init; }

    /// <summary>The share of its damage a Unit deals on top for each level.</summary>
    public float DamagePerLevel { get; init; }

    /// <summary>The share of the damage against it a Unit is spared for each level.</summary>
    public float ProtectionPerLevel { get; init; }

    /// <summary>What <paramref name="stored"/> comes to, by the weights of <paramref name="goods"/>.</summary>
    public static int WeightOf(GoodAmounts stored, ValueList<GoodRecord> goods)
    {
        long weight = 0;
        foreach (GoodRecord good in goods)
        {
            weight += (long)stored[good.Id] * good.HoardWeight;
        }

        return weight > int.MaxValue ? int.MaxValue : (int)weight;
    }

    /// <summary>The level a Hoard of <paramref name="weight"/> gives.</summary>
    public int LevelOf(int weight) => SimMath.Min(weight / WeightPerLevel, MaxLevel);

    public float DamageDealtFactor(int level) => 1f + (DamagePerLevel * level);

    public float DamageTakenFactor(int level) => 1f - (ProtectionPerLevel * level);
}
