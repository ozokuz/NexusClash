using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored places a building has for people in a Storm.</summary>
[GlobalClass]
public sealed partial class ShelterDefinition : Resource
{
    [Export] public int Places { get; set; }

    /// <summary>How many it has once it is Bigger; 0 when it can't be.</summary>
    [Export] public int BiggerPlaces { get; set; }

    /// <summary>What that costs, by Good id, and how long it takes in seconds.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> BiggerCost { get; set; } = new();
    [Export] public int BiggerSeconds { get; set; }

    public ShelterRecord ToRecord() => new() { Places = Places, BiggerPlaces = BiggerPlaces, BiggerCost = AuthoredGoods.ToAmounts(BiggerCost), BiggerSeconds = BiggerSeconds };
}
