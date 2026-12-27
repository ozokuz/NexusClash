using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>What guards a Glade can be led home and kept, by the Choices that have a <see cref="NexusClash.MapEvents.Effects.KeepGuardianDefinition"/>.</summary>
[GlobalClass]
public sealed partial class KeepGuardiansDefinition : CardEffectDefinition
{
    [Export] public int Most { get; set; }

    /// <summary>For how many Weather cycles it can go hungry before it turns on the nearest thing.</summary>
    [Export] public int HungerCycles { get; set; }

    public override CardEffect ToRecord() => new KeepGuardians(Most, HungerCycles);
}
