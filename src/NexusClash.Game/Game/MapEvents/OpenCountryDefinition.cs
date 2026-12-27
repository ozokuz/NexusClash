using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.MapEvents;

/// <summary>Editor-authored rules that Map events share where Goods lie somewhere and people fight. <see cref="OpenCountryRecord"/> has them in full.</summary>
[GlobalClass]
public sealed partial class OpenCountryDefinition : Resource
{
    /// <summary>How long what an event gives lies on the ground, in seconds.</summary>
    [Export] public float PrizeSeconds { get; set; }

    /// <summary>For how long the white stones don't protect one who attacked, in seconds.</summary>
    [Export] public float TruceSeconds { get; set; }

    /// <summary>How long the stones stay after their event, in seconds.</summary>
    [Export] public float StonesSeconds { get; set; }

    /// <summary>How many Carts a Side may send to one event.</summary>
    [Export] public int MostCarts { get; set; }

    /// <summary>What a promise of help that wasn't kept costs, in Renown.</summary>
    [Export] public int BrokenPledgeRenown { get; set; }

    /// <summary>How many other events come before one that nobody answered comes again.</summary>
    [Export] public int EventsBetweenReturns { get; set; }

    public OpenCountryRecord ToRecord() => new()
    {
        PrizeSeconds = PrizeSeconds,
        TruceSeconds = TruceSeconds,
        StonesSeconds = StonesSeconds,
        MostCarts = MostCarts,
        BrokenPledgeRenown = BrokenPledgeRenown,
        EventsBetweenReturns = EventsBetweenReturns,
    };
}
