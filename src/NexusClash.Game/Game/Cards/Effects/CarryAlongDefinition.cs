using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side's Workers take a load along on any walk that leads them past it.</summary>
[GlobalClass]
public sealed partial class CarryAlongDefinition : CardEffectDefinition
{
    /// <summary>How much one takes at most.</summary>
    [Export] public int Load { get; set; }

    /// <summary>How much longer its way may get.</summary>
    [Export] public float DetourMetres { get; set; }

    public override CardEffect ToRecord() => new CarryAlong(Load, DetourMetres);
}
