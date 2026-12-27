using System;
using Godot;
using NexusClash.Data;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades;

/// <summary>Editor-authored clock of an open Glade. <see cref="GladeClockRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GladeClockDefinition : Resource
{
    /// <summary>How long after it was opened it runs out, in seconds.</summary>
    [Export] public int Seconds { get; set; }

    /// <summary>The same in whole Weather cycles.</summary>
    [Export] public int WeatherCycles { get; set; }

    /// <summary>On when it runs out with the first Storm that begins after that.</summary>
    [Export] public bool AtStorm { get; set; }

    /// <summary>What happens then.</summary>
    [Export] public EventEffectDefinition[] AtEnd { get; set; } = [];

    /// <summary>The ids of the Choices that are left then.</summary>
    [Export] public string[] Leaves { get; set; } = [];

    public GladeClockRecord ToRecord() => new()
    {
        Seconds = Seconds,
        WeatherCycles = WeatherCycles,
        AtStorm = AtStorm,
        AtEnd = [.. Array.ConvertAll(AtEnd, effect => effect.ToRecord())],
        Leaves = AuthoredIds.ToIds(Leaves),
    };
}
