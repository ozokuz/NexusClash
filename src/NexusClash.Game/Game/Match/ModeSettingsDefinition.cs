using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored list of the Match settings only this Match mode has, which Match setup shows with it. What the Host picks is an <see cref="EconomySettings"/>.</summary>
[GlobalClass]
public sealed partial class ModeSettingsDefinition : Resource
{
    /// <summary>The match lengths to pick from, in minutes, besides the mode's own.</summary>
    [Export] public int[] LengthMinutes { get; set; } = [];

    /// <summary>The opening Credits to pick from, besides the mode's own.</summary>
    [Export] public int[] OpeningCredits { get; set; } = [];

    /// <summary>On when the Host can play without Claims.</summary>
    [Export] public bool ClaimsCanBeOff { get; set; }

    /// <summary>On when the Host can play without Traders.</summary>
    [Export] public bool TradersCanBeOff { get; set; }

    /// <summary>On when the Host can play without the Back Market and its Schemes.</summary>
    [Export] public bool SchemesCanBeOff { get; set; }

    /// <summary>On when the Host can play without the Auction House, its Patents and spare Claims.</summary>
    [Export] public bool PatentsCanBeOff { get; set; }

    /// <summary>On when the Host can play without shocks to the Market.</summary>
    [Export] public bool ShocksCanBeOff { get; set; }

    /// <summary>On when the Host picks how often Map events come, what they pay and whether there are Rumours.</summary>
    [Export] public bool EventsCanChange { get; set; }
}
