using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>How far a Side may go into Debt in a Match mode that allows it, and what that costs.</summary>
[GlobalClass]
public sealed partial class DebtDefinition : Resource
{
    /// <summary>The share of its Debt a Side owes on top at each settlement, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000,1")] public int InterestPerMille { get; set; }

    /// <summary>The most Debt a Side can take on, as a share of what it owns besides Credits, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000,1")] public int LimitPerMille { get; set; }

    /// <summary>At the limit, one of this many pieces that come in is sold at once.</summary>
    [Export] public int SaleOneIn { get; set; }

    public DebtRecord ToRecord() => new() { InterestPerMille = InterestPerMille, LimitPerMille = LimitPerMille, SaleOneIn = SaleOneIn };
}
