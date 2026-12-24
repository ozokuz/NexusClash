using Godot;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored automatic factory production recipe.</summary>
[GlobalClass]
public sealed partial class FactoryRecipeDefinition : Resource
{
    /// <summary>The definition id of the building that runs this recipe.</summary>
    [Export] public string Factory { get; set; } = string.Empty;
    /// <summary>The id of the Good each cycle makes.</summary>
    [Export] public string OutputGood { get; set; } = string.Empty;
    [Export] public int OutputAmount { get; set; }
    /// <summary>The amount of each Good a cycle takes, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Inputs { get; set; } = new();
    [Export] public float CycleSeconds { get; set; }

    public FactoryRecipeTuning ToFactoryRecipeTuning()
    {
        return new FactoryRecipeTuning
        {
            OutputGood = new DefinitionId(OutputGood),
            OutputAmount = OutputAmount,
            InputCost = AuthoredGoods.ToAmounts(Inputs),
            CycleSeconds = CycleSeconds
        };
    }

    public FactoryRecipeRecord ToRecord() => new()
    {
        Factory = new DefinitionId(Factory),
        OutputGood = new DefinitionId(OutputGood),
        OutputAmount = OutputAmount,
        Inputs = AuthoredGoods.ToAmounts(Inputs),
        CycleSeconds = CycleSeconds,
    };
}
