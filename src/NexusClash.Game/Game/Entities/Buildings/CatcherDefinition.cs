using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored form of what a building keeps of a Storm; <see cref="CatcherRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CatcherDefinition : Resource
{
    /// <summary>What it keeps of the rain; empty for one that keeps power.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>How much fits until somebody empties it: pieces of its Good, or power for one second.</summary>
    [Export] public int Room { get; set; }

    /// <summary>What one strike brings, and what a minute of Flares or of rain does, in a full Storm.</summary>
    [Export] public int PerStrike { get; set; }
    [Export] public int PerSurgeMinute { get; set; }
    [Export] public int PerRainMinute { get; set; }

    /// <summary>From how far it draws strikes, in metres.</summary>
    [Export] public float DrawsFrom { get; set; }

    /// <summary>How long somebody takes to empty it.</summary>
    [Export] public int EmptySeconds { get; set; }

    public CatcherRecord ToRecord() => new()
    {
        Good = Good.Length > 0 ? new DefinitionId(Good) : null,
        Room = Room,
        PerStrike = PerStrike,
        PerSurgeMinute = PerSurgeMinute,
        PerRainMinute = PerRainMinute,
        DrawsFrom = DrawsFrom,
        EmptySeconds = EmptySeconds,
    };
}
