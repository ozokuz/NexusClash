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
    [Export] public BuildingType FactoryType { get; set; }
    [Export] public GoodType OutputGood { get; set; }
    [Export] public int OutputAmount { get; set; }
    [Export] public int InputWood { get; set; }
    [Export] public int InputOre { get; set; }
    [Export] public int InputCrystal { get; set; }
    [Export] public int InputMetal { get; set; }
    [Export] public int InputAmmo { get; set; }
    [Export] public float CycleSeconds { get; set; }

    public FactoryRecipeTuning ToFactoryRecipeTuning()
    {
        return new FactoryRecipeTuning
        {
            OutputGood = OutputGood,
            OutputAmount = OutputAmount,
            InputCost = new GoodAmounts(
                wood: InputWood,
                ore: InputOre,
                crystal: InputCrystal,
                metal: InputMetal,
                ammo: InputAmmo),
            CycleSeconds = CycleSeconds
        };
    }

    public FactoryRecipeRecord ToRecord() => new()
    {
        Factory = DefinitionIds.Of(FactoryType),
        OutputGood = DefinitionIds.Of(OutputGood),
        OutputAmount = OutputAmount,
        Inputs = DefinitionIds.AmountsOf(ToFactoryRecipeTuning().InputCost),
        CycleSeconds = CycleSeconds,
    };
}
