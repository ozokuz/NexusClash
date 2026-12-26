using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side chooses how much its people get.</summary>
[GlobalClass]
public sealed partial class SetRationsDefinition : CardEffectDefinition
{
    [Export] public RationStepDefinition[] Steps { get; set; } = [];

    /// <summary>The number of the step it begins with, which changes nothing.</summary>
    [Export] public int Usual { get; set; }

    public override CardEffect ToRecord() => new SetRations([.. Array.ConvertAll(Steps, step => step.ToRecord())], Usual);
}
