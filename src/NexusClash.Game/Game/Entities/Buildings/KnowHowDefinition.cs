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

    /// <summary>For a charge that blows up rocks; null for any other building.</summary>
    [Export] public RockChargeDefinition? RockCharge { get; set; }

    /// <summary>For a furnace that may never go cold, how long it stays warm without fuel; 0 for any other building.</summary>
    [Export] public int CracksAfterSeconds { get; set; }

    /// <summary>For an end of a hoist, a balloon or a pipe; null for any other building.</summary>
    [Export] public LinkDefinition? Link { get; set; }

    public KnowHowRecord ToRecord() => new()
    {
        RockCharge = RockCharge?.ToRecord(),
        Link = Link?.ToRecord(),
        Furnace = CracksAfterSeconds > 0 ? new FurnaceRecord(CracksAfterSeconds) : null,
        Pit = PitProps.Length > 0 ? new PitRecord(new DefinitionId(PitProps), FallsInAfterSeconds) : null,
    };
}
