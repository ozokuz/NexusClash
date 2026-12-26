using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Takes one of the Schemes the Side holds, for everybody to see. <see cref="TakeHeldScheme"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TakeHeldSchemeDefinition : CardEffectDefinition
{
    /// <summary>What the sender pays the Side when it holds none.</summary>
    [Export] public int NoneCredits { get; set; }

    public override CardEffect ToRecord() => new TakeHeldScheme(NoneCredits);
}
