using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Closes one building of every owner for a while, all of about the same worth, and puts more Claims up for auction.</summary>
[GlobalClass]
public sealed partial class CloseClaimsDefinition : CardEffectDefinition
{
    [Export] public int Seconds { get; set; } = 90;

    /// <summary>How many Claims are sold meanwhile.</summary>
    [Export] public int Claims { get; set; }

    public override CardEffect ToRecord() => new CloseClaims(Seconds, Claims);
}
