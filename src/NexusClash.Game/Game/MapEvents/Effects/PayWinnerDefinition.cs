using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Pays whoever gave the answer. <see cref="PayWinner"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class PayWinnerDefinition : EventEffectDefinition
{
    [Export] public int Credits { get; set; }

    public override EventEffect ToRecord() => new PayWinner(Credits);
}
