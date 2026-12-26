using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Editor-authored automatic factory production recipe. A building with several runs the first one listed that it can, until it is switched.</summary>
[GlobalClass]
public sealed partial class FactoryRecipeDefinition : Resource
{
    /// <summary>The stable id orders and Replays name it by. Leave it empty for a building's only recipe, which goes by the building's id.</summary>
    [Export] public string Id { get; set; } = string.Empty;

    /// <summary>The definition id of the building that runs this recipe.</summary>
    [Export] public string Factory { get; set; } = string.Empty;
    /// <summary>The id of the Good the recipe is for; empty for the fire of a Generator, which makes power.</summary>
    [Export] public string OutputGood { get; set; } = string.Empty;
    [Export] public int OutputAmount { get; set; }
    /// <summary>What a cycle makes besides, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> ByProducts { get; set; } = new();
    /// <summary>The amount of each Good a cycle takes, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Inputs { get; set; } = new();
    [Export] public float CycleSeconds { get; set; }

    /// <summary>The Good of the Deposit the building has to stand on for this recipe; empty when it runs anywhere. It lets the building stand there; list the recipe before the others, so that the building starts with it.</summary>
    [Export] public string OnDeposit { get; set; } = string.Empty;

    /// <summary>The ids of the Match modes that have this recipe; empty for all of them.</summary>
    [Export] public string[] Modes { get; set; } = [];

    public FactoryRecipeRecord ToRecord() => new()
    {
        Id = new DefinitionId(string.IsNullOrEmpty(Id) ? Factory : Id),
        Factory = new DefinitionId(Factory),
        Outputs = AuthoredGoods.ToOptionalId(OutputGood) is DefinitionId good ? [new GoodAmount(good, OutputAmount), .. AuthoredGoods.ToAmounts(ByProducts)] : [],
        Inputs = AuthoredGoods.ToAmounts(Inputs),
        CycleSeconds = CycleSeconds,
        OnDeposit = AuthoredGoods.ToOptionalId(OnDeposit),
        Modes = AuthoredIds.ToIds(Modes),
    };
}
