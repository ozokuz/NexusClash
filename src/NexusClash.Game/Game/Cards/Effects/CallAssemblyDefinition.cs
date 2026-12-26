using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side can call all Sides to a vote on a law, once in each Weather cycle.</summary>
[GlobalClass]
public sealed partial class CallAssemblyDefinition : CardEffectDefinition
{
    [Export] public LawDefinition[] Laws { get; set; } = [];

    /// <summary>How long everybody has to vote.</summary>
    [Export] public int VoteSeconds { get; set; }

    /// <summary>How long a cycle counts, and a law holds, where there is no Weather.</summary>
    [Export] public int CycleSeconds { get; set; }

    /// <summary>For how long after a Side broke the law it isn't told of again.</summary>
    [Export] public int BreachSeconds { get; set; }

    public override CardEffect ToRecord() => new CallAssembly([.. Array.ConvertAll(Laws, law => law.ToRecord())], VoteSeconds, CycleSeconds, BreachSeconds);
}
