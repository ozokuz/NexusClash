using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Match;

/// <summary>A named set of Map settings. Built-in Map presets come with the game and can't be changed.</summary>
public sealed record MapPreset(string Name, MapSettings Map, bool IsBuiltIn);
