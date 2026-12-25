using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Factions.Rules;

/// <summary>Editor-authored rule of a Faction whose unspent Goods strengthen its Units. <see cref="HoardRecord"/> has the rule in full; what each Good weighs is on the Good.</summary>
[GlobalClass]
public sealed partial class HoardDefinition : RuleDefinition
{
    /// <summary>How much Hoard one level takes.</summary>
    [Export] public int WeightPerLevel { get; set; } = 1;

    /// <summary>The highest level.</summary>
    [Export] public int MaxLevel { get; set; } = 1;

    /// <summary>The share of its damage a Unit deals on top for each level.</summary>
    [Export] public float DamagePerLevel { get; set; }

    /// <summary>The share of the damage against it a Unit is spared for each level.</summary>
    [Export] public float ProtectionPerLevel { get; set; }

    /// <summary>What a price that costs levels says, with "{from}" and "{to}" for them.</summary>
    [Export] public string LevelDropText { get; set; } = "Hoard drops from level {from} to {to}";

    /// <summary>What a price that costs no level says, with "{from}" for the level.</summary>
    [Export] public string LevelKeptText { get; set; } = "Hoard stays at level {from}";

    public override DefinitionId Rule => HoardRecord.Rule;

    public HoardRecord ToRecord() => new()
    {
        WeightPerLevel = WeightPerLevel,
        MaxLevel = MaxLevel,
        DamagePerLevel = DamagePerLevel,
        ProtectionPerLevel = ProtectionPerLevel,
    };

    public override string? DescribePurchase(GoodAmounts available, GoodAmounts cost, ValueList<GoodRecord> goods)
    {
        HoardRecord rule = ToRecord();
        int stored = HoardRecord.WeightOf(available, goods);
        int from = rule.LevelOf(stored);
        int to = rule.LevelOf(stored - HoardRecord.WeightOf(cost, goods));
        return (to < from ? LevelDropText : LevelKeptText).Replace("{from}", from.ToString()).Replace("{to}", to.ToString());
    }
}
