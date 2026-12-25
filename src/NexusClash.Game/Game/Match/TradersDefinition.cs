using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored Traders of a Match mode. <see cref="TradersRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TradersDefinition : Resource
{
    /// <summary>When a Trader comes and how long it stays.</summary>
    [Export] public EventTimesDefinition Times { get; set; } = null!;

    /// <summary>What makes a place good enough to land on.</summary>
    [Export] public EventGroundsDefinition Landings { get; set; } = null!;

    /// <summary>How near the landing a Worker has to be to wait its turn, in metres.</summary>
    [Export] public float QueueReach { get; set; }

    /// <summary>For how many Goods the bill is that each Worker carries.</summary>
    [Export] public int GoodsPerBill { get; set; }

    /// <summary>How long the Trader takes over one bill, in seconds.</summary>
    [Export] public float BillSeconds { get; set; }

    /// <summary>How many of a thousand Traders want a Good; the others bring one.</summary>
    [Export] public int WantsPerMille { get; set; }

    /// <summary>The least and most a Trader's Goods are worth at their normal price, in Credits, whatever they are.</summary>
    [Export] public int LeastWorth { get; set; }

    /// <summary>See <see cref="LeastWorth"/>.</summary>
    [Export] public int MostWorth { get; set; }

    /// <summary>The least and most a Trader pays for what it wants, in thousandths of the normal price, or of the price when it is announced if that is higher.</summary>
    [Export] public int LeastPaidPerMille { get; set; }

    /// <summary>See <see cref="LeastPaidPerMille"/>.</summary>
    [Export] public int MostPaidPerMille { get; set; }

    /// <summary>The least and most a Trader asks for what it brings, in thousandths of the normal price, or of the price when it is announced if that is lower.</summary>
    [Export] public int LeastAskedPerMille { get; set; }

    /// <summary>See <see cref="LeastAskedPerMille"/>.</summary>
    [Export] public int MostAskedPerMille { get; set; }

    public TradersRecord ToRecord() => new()
    {
        Times = Times.ToRecord(),
        Landings = Landings.ToRecord(),
        QueueReach = QueueReach,
        GoodsPerBill = GoodsPerBill,
        BillSeconds = BillSeconds,
        WantsPerMille = WantsPerMille,
        LeastWorth = LeastWorth,
        MostWorth = MostWorth,
        LeastPaidPerMille = LeastPaidPerMille,
        MostPaidPerMille = MostPaidPerMille,
        LeastAskedPerMille = LeastAskedPerMille,
        MostAskedPerMille = MostAskedPerMille,
    };
}
