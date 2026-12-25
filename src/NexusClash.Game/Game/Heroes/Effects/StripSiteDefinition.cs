using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on an enemy Construction site: the Hero takes it apart while it stands beside it and does nothing else, and its Side gets part of what the site cost.</summary>
[GlobalClass]
public sealed partial class StripSiteDefinition : AbilityEffectDefinition
{
    /// <summary>The id of the Good the Side gets.</summary>
    [Export] public string Good { get; set; } = string.Empty;
    /// <summary>The share of its full HP and of its construction the site loses each second.</summary>
    [Export] public float ShareLostPerSecond { get; set; }
    /// <summary>How much of what that share cost the Side gets, as a share.</summary>
    [Export] public float RefundShare { get; set; }

    public override AbilityEffect ToRecord() => new StripSite(new DefinitionId(Good), ShareLostPerSecond, RefundShare);
}
