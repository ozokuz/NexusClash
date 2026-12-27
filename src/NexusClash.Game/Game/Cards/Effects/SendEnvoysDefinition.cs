using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side can send Workers with gifts to settlements. <see cref="SendEnvoys"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SendEnvoysDefinition : CardEffectDefinition
{
    /// <summary>How many Goods the gift has at least.</summary>
    [Export] public int Gift { get; set; }

    /// <summary>What can be given.</summary>
    [Export] public string[] Goods { get; set; } = [];

    /// <summary>How many favours each envoy can ask for.</summary>
    [Export] public int Favours { get; set; }

    /// <summary>By how much more they seem to like the Side when it is about their flag.</summary>
    [Export] public int Voice { get; set; }

    /// <summary>How far from the settlement it is dry in the Storm, in metres.</summary>
    [Export] public float ShelterRange { get; set; }

    /// <summary>How far a guide shows who comes and goes at each settlement, in metres.</summary>
    [Export] public float GuideRange { get; set; }

    [Export] public int GuideCycles { get; set; }

    [Export] public int GateCycles { get; set; }

    public override CardEffect ToRecord() =>
        new SendEnvoys(Gift, [.. Array.ConvertAll(Goods, good => new DefinitionId(good))], Favours, Voice, ShelterRange, GuideRange, GuideCycles, GateCycles);
}
