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
}
