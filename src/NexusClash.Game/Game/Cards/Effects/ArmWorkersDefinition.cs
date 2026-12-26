using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side can call its Workers at home to arms once in each Weather cycle.</summary>
[GlobalClass]
public sealed partial class ArmWorkersDefinition : CardEffectDefinition
{
    [Export] public int Seconds { get; set; }

    /// <summary>How long a cycle counts in a world without Storms, in seconds.</summary>
    [Export] public int CycleSeconds { get; set; }

    public override CardEffect ToRecord() => new ArmWorkers(Seconds, CycleSeconds);
}
