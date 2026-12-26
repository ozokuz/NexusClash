using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored Storm of an Environment: its name, how it grows and the Hazards it brings.</summary>
[GlobalClass]
public sealed partial class StormDefinition : Resource
{
    /// <summary>What the Omen calls it.</summary>
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>The strength of the first one, what each later one adds, and the most it gets to, in percent.</summary>
    [Export] public int FirstPercent { get; set; }
    [Export] public int StepPercent { get; set; }
    [Export] public int MostPercent { get; set; }

    [Export] public HazardDefinition[] Hazards { get; set; } = [];

    /// <summary>After how many Storms the turns of the Hazards begin again; 1 when all come every time.</summary>
    [Export] public int Round { get; set; } = 1;

    /// <summary>What the light and the air of the Map are like in its Omen, and in the Storm itself at its strongest. They change nothing of how a match plays.</summary>
    [Export] public ShockLook? OmenLook { get; set; }
    [Export] public ShockLook? StormLook { get; set; }

    public StormRecord ToRecord() => new()
    {
        FirstPercent = FirstPercent,
        StepPercent = StepPercent,
        MostPercent = MostPercent,
        Round = Round,
        Hazards = [.. Hazards.Select(hazard => hazard.ToRecord())],
    };
}
