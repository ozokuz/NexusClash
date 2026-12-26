using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Editor-authored rules of batteries in a Match mode that has them. <see cref="BatteriesRecord"/> has them in full.</summary>
[GlobalClass]
public sealed partial class BatteriesDefinition : Resource
{
    /// <summary>From how many thousandths of its battery a Unit leaves for a Charging Station by itself.</summary>
    [Export] public int LowPerMille { get; set; }

    /// <summary>From how many it does so even with a load, which it brings in until then.</summary>
    [Export] public int UrgentPerMille { get; set; }

    /// <summary>How many times faster a battery empties while its Unit moves a load.</summary>
    [Export] public int LoadFactor { get; set; } = 1;

    /// <summary>How many thousandths of its own battery a Unit gives another.</summary>
    [Export] public int GiftPerMille { get; set; }

    /// <summary>How long a Unit that found no way to charge waits until it looks again.</summary>
    [Export] public float LookSeconds { get; set; }

    /// <summary>How long it takes to push a flat Unit off the road.</summary>
    [Export] public float PushSeconds { get; set; }

    /// <summary>How fast two carry a flat Unit off, as a share of their own speed.</summary>
    [Export] public float CarrySpeed { get; set; }

    /// <summary>What a Side gets for a flat Unit of an enemy that it carried home, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Prize { get; set; } = [];

    /// <summary>How much longer than the straight line a way counts as, when a player is shown how far a station reaches.</summary>
    [Export] public float DetourFactor { get; set; } = 1f;

    public BatteriesRecord ToRecord() => new()
    {
        LowPerMille = LowPerMille,
        UrgentPerMille = UrgentPerMille,
        LoadFactor = LoadFactor,
        GiftPerMille = GiftPerMille,
        LookSeconds = LookSeconds,
        PushSeconds = PushSeconds,
        CarrySpeed = CarrySpeed,
        Prize = AuthoredGoods.ToAmounts(Prize),
        DetourFactor = DetourFactor,
    };
}
