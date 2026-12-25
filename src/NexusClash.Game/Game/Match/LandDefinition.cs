using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored rules for Claims in a Match mode: how many a Side has, what more cost, and how long stakes and taking down last. <see cref="LandRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LandDefinition : Resource
{
    /// <summary>The Claims each Side starts with.</summary>
    [Export] public int OpeningClaims { get; set; }

    /// <summary>How many Claims each Charter brings.</summary>
    [Export] public int ClaimsPerCharter { get; set; }

    /// <summary>What each Charter costs, the first one first.</summary>
    [Export] public CharterDefinition[] Charters { get; set; } = [];

    /// <summary>How long a stake is its Side's alone, in seconds.</summary>
    [Export] public int StakeSeconds { get; set; }

    /// <summary>How long taking a finished building down lasts, in seconds, until its Claim is free again.</summary>
    [Export] public int TakeDownSeconds { get; set; }

    public LandRecord ToRecord() => new()
    {
        OpeningClaims = OpeningClaims,
        ClaimsPerCharter = ClaimsPerCharter,
        Charters = [.. System.Array.ConvertAll(Charters, charter => charter.ToRecord())],
        StakeSeconds = StakeSeconds,
        TakeDownSeconds = TakeDownSeconds,
    };
}
