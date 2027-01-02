using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: the number from 0 to 100 that all Sides share in a world that minds them, as <see cref="PatienceRecord"/> says, and its words.</summary>
[GlobalClass]
public sealed partial class PatienceDefinition : Resource
{
    /// <summary>What the HUD calls the number.</summary>
    [Export] public string DisplayName { get; set; } = "Patience";

    /// <summary>What it is and does, in a sentence or two.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>What everybody is told when it is at 0.</summary>
    [Export] public string ShakeText { get; set; } = string.Empty;

    [Export(PropertyHint.Range, "1,100,1")] public int Start { get; set; } = 100;

    /// <summary>What it starts again at once it was at 0.</summary>
    [Export(PropertyHint.Range, "1,100,1")] public int AfterShake { get; set; } = 50;

    /// <summary>By the id of a Good, what taking a hundred of it out of the land costs, in points.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Takes { get; set; } = [];

    /// <summary>By the id of a Good, how much of it a Side gives at a time, and what that gains, in points.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> CareAmounts { get; set; } = [];
    [Export] public Godot.Collections.Dictionary<string, int> CarePoints { get; set; } = [];

    /// <summary>What planting something that grows gains, in points.</summary>
    [Export] public int PlantPoints { get; set; }

    /// <summary>At which numbers everybody is told how low it is, from high to low.</summary>
    [Export] public int[] Marks { get; set; } = [];

    /// <summary>How much longer a Storm lasts at 0, in percent.</summary>
    [Export] public int LongerPercent { get; set; }

    /// <summary>How long after it reached 0 the Storm breaks, in seconds.</summary>
    [Export] public int ShakeSeconds { get; set; } = 10;

    /// <summary>In a mode without Storms: for how long buildings close at 0, in seconds.</summary>
    [Export] public int ClosedSeconds { get; set; }

    public PatienceRecord ToRecord() => new()
    {
        Start = Start,
        AfterShake = AfterShake,
        Takes = [.. Takes.Select(take => new PatienceTaking(new DefinitionId(take.Key), take.Value))],
        Cares = [.. CareAmounts.Select(care => new PatienceCare(new DefinitionId(care.Key), care.Value, CarePoints.GetValueOrDefault(care.Key)))],
        PlantPoints = PlantPoints,
        Marks = [.. Marks],
        LongerPercent = LongerPercent,
        ShakeSeconds = ShakeSeconds,
        ClosedSeconds = ClosedSeconds,
    };
}
