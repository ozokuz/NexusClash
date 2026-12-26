using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored form of what makes a building work in a way of its own; <see cref="KnowHowRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class KnowHowDefinition : Resource
{
    /// <summary>For a pit, the id of the Good that holds its roof up; empty for any other building.</summary>
    [Export] public string PitProps { get; set; } = string.Empty;

    /// <summary>How long a pit stands without any.</summary>
    [Export] public int FallsInAfterSeconds { get; set; }

    /// <summary>What a catcher keeps of a Storm; null for any other building.</summary>
    [Export] public CatcherDefinition? Catcher { get; set; }

    /// <summary>How its crew hears what lies under the ground; null for any other building.</summary>
    [Export] public SounderDefinition? Sounder { get; set; }

    /// <summary>On for what gives back all it cost when it is taken apart.</summary>
    [Export] public bool PacksUp { get; set; }

    public KnowHowRecord ToRecord() => new()
    {
        Pit = PitProps.Length > 0 ? new PitRecord(new DefinitionId(PitProps), FallsInAfterSeconds) : null,
        Catcher = Catcher?.ToRecord(),
        Sounder = Sounder?.ToRecord(),
        PacksUp = PacksUp,
    };
}
