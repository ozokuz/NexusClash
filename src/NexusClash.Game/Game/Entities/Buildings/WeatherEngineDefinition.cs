using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored form of a machine that meddles with the next Storm; <see cref="WeatherEngineRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class WeatherEngineDefinition : Resource
{
    /// <summary>How much later a Storm comes that is held back.</summary>
    [Export] public int DelaySeconds { get; set; }

    /// <summary>How much stronger it is in the half of the Map that somebody chose.</summary>
    [Export] public int WorsePercent { get; set; }

    public WeatherEngineRecord ToRecord() => new(DelaySeconds, WorsePercent);
}
