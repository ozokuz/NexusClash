using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>What counts towards the Worth of a Side in a Match mode that has it.</summary>
[GlobalClass]
public sealed partial class WorthDefinition : Resource
{
    /// <summary>What each Claim in use is worth, in Credits.</summary>
    [Export] public int ClaimCredits { get; set; }

    /// <summary>The share of what its buildings cost, at normal prices, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000,1")] public int BuildingSharePerMille { get; set; }

    /// <summary>How many times its Debt comes off.</summary>
    [Export] public int DebtFactor { get; set; }

    /// <summary>How long from one update of every Side's Worth to the next, in seconds.</summary>
    [Export] public int UpdateSeconds { get; set; }

    public WorthRecord ToRecord() => new()
    {
        ClaimCredits = ClaimCredits,
        BuildingSharePerMille = BuildingSharePerMille,
        DebtFactor = DebtFactor,
        UpdateSeconds = UpdateSeconds,
    };
}
