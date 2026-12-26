using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored Tiers of a Match mode whose HQs grow.</summary>
[GlobalClass]
public sealed partial class TiersDefinition : Resource
{
    /// <summary>The Tiers, from the one every Side starts at to the last.</summary>
    [Export] public TierDefinition[] Steps { get; set; } = [];

    /// <summary>How long the HQ stays closed once its Bill is paid.</summary>
    [Export] public float UpgradeSeconds { get; set; }

    public TiersRecord ToRecord() => new()
    {
        Steps = [.. Array.ConvertAll(Steps, tier => tier.ToRecord())],
        UpgradeSeconds = UpgradeSeconds,
    };
}
