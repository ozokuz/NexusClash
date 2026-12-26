using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Factions;

/// <summary>Editor-authored way a Faction treats roads, in a Match mode that has them.</summary>
[GlobalClass]
public sealed partial class FactionRoadsDefinition : Resource
{
    /// <summary>How fast its Units go where no road is, as a share of their speed.</summary>
    [Export] public float OffRoadSpeed { get; set; } = 1f;

    /// <summary>On when its Units carry Goods from one building to another only where a road joins the two.</summary>
    [Export] public bool CarriesOnRoadsOnly { get; set; }

    /// <summary>On when its roads are there as soon as they are paid; else Workers lay them.</summary>
    [Export] public bool LaysAtOnce { get; set; }

    /// <summary>What a Dirt road costs it; null when that is what the Match mode says.</summary>
    [Export] public RoadPriceDefinition? DirtPrice { get; set; }

    public FactionRoadsRecord ToRecord() => new()
    {
        OffRoadSpeed = OffRoadSpeed,
        CarriesOnRoadsOnly = CarriesOnRoadsOnly,
        LaysAtOnce = LaysAtOnce,
        DirtPrice = DirtPrice?.ToRecord(),
    };
}
