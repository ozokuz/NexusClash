using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Deposits lie open in the middle of the Glade. <see cref="OpenDeposit"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class OpenDepositDefinition : EventEffectDefinition
{
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public int Yield { get; set; }
    [Export] public int Count { get; set; } = 1;
    [Export] public bool TakesCentre { get; set; }

    public override EventEffect ToRecord() => new OpenDeposit(new DefinitionId(Good), Yield, Count, TakesCentre);
}
