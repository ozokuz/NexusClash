using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Has Survey parties go faster for the rest of the match. <see cref="ShortenSurveys"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ShortenSurveysDefinition : EventEffectDefinition
{
    [Export] public int PerMille { get; set; } = 1500;

    /// <summary>What a rival's party pays, in Credits; 0 when the way is closed to them.</summary>
    [Export] public int Toll { get; set; }

    public override EventEffect ToRecord() => new ShortenSurveys(PerMille, Toll);
}
