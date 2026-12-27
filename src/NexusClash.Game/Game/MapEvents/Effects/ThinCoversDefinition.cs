using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="ThinCovers"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class ThinCoversDefinition : EventEffectDefinition
{
    [Export] public int Cells { get; set; } = 1;
    [Export] public int Within { get; set; }

    public override EventEffect ToRecord() => new ThinCovers(Cells, Within);
}
