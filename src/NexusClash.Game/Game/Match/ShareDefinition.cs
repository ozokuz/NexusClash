using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>What the ten Shares of a Side cost and pay in a Match mode that has them. <see cref="ShareRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ShareDefinition : Resource
{
    /// <summary>How many of its own Shares a Side holds at the start; the rest are open.</summary>
    [Export(PropertyHint.Range, "0,10,1")] public int OpeningOwn { get; set; }

    /// <summary>The share of a Side's Worth that one of its Shares costs, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000,1")] public int WorthPerMille { get; set; }

    /// <summary>How much more it costs for each Share sold besides the first ones, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000,1")] public int StepPerMille { get; set; }

    /// <summary>The least the plain price can be, in Credits.</summary>
    [Export] public int LeastPrice { get; set; }

    /// <summary>What a Share that somebody holds costs, as a share of the plain price, in thousandths.</summary>
    [Export(PropertyHint.Range, "1000,10000,1")] public int HeldPricePerMille { get; set; }

    /// <summary>What it costs instead late in the match, earliest first.</summary>
    [Export] public LateSharePriceDefinition[] LatePrices { get; set; } = [];

    /// <summary>How much of that its holder gets, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000,1")] public int HolderPerMille { get; set; }

    /// <summary>How long a buyer waits before the next Share of the same Side, in seconds.</summary>
    [Export] public int WaitSeconds { get; set; }

    /// <summary>What each Share pays a rival who holds it at a settlement, as a share of the Side's sales since the last one, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int DividendPerMille { get; set; }

    public ShareRecord ToRecord() => new()
    {
        OpeningOwn = OpeningOwn,
        WorthPerMille = WorthPerMille,
        StepPerMille = StepPerMille,
        LeastPrice = LeastPrice,
        HeldPricePerMille = HeldPricePerMille,
        LatePrices = [.. LatePrices.Select(late => late.ToRecord())],
        HolderPerMille = HolderPerMille,
        WaitSeconds = WaitSeconds,
        DividendPerMille = DividendPerMille,
    };
}
