using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored price a building takes, once in each countdown, to bring its next Unit sooner. <see cref="ArrivalPriceRecord"/> has the rule in full.</summary>
[GlobalClass]
public sealed partial class ArrivalPriceDefinition : Resource
{
    /// <summary>The id of the Good it takes.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>How much of it.</summary>
    [Export] public int Amount { get; set; } = 1;

    /// <summary>The share of the time left that goes.</summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public float TimeCut { get; set; }

    /// <summary>It takes nothing once less than this share of the whole countdown is left.</summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public float LeastTimeLeft { get; set; }

    public ArrivalPriceRecord ToRecord() => new(new GoodAmount(new DefinitionId(Good), Amount), TimeCut, LeastTimeLeft);
}
