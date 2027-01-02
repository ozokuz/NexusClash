using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: the pieces of a fill that every Storm moves one step with its wind, as <see cref="MovingFillRecord"/> says.</summary>
[GlobalClass]
public sealed partial class MovingFillDefinition : Resource
{
    /// <summary>The fill they are pieces of: one that stands nowhere else and gives nothing.</summary>
    [Export] public FillDefinition? Fill { get; set; }

    [Export] public int ForEachSide { get; set; }

    /// <summary>How far a Storm moves each, in metres.</summary>
    [Export] public float Step { get; set; }

    /// <summary>The least way from any HQ, and how far from its HQ one may lie when the match begins, in metres.</summary>
    [Export] public float ClearOfHq { get; set; }
    [Export] public float FarFromHq { get; set; }

    /// <summary>When the first and the last of them move, in percent of the Storm.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int FirstPercent { get; set; }
    [Export(PropertyHint.Range, "0,100,1")] public int LastPercent { get; set; }

    /// <summary>How long before that people step out of the way by themselves.</summary>
    [Export] public int StepOffSeconds { get; set; }

    /// <summary>The ids of the Goods whose Deposits are never buried.</summary>
    [Export] public string[] Spares { get; set; } = [];

    public MovingFillRecord ToRecord() => new()
    {
        Fill = new DefinitionId(Fill?.Id ?? string.Empty),
        ForEachSide = ForEachSide,
        Step = Step,
        ClearOfHq = ClearOfHq,
        FarFromHq = FarFromHq,
        FirstPercent = FirstPercent,
        LastPercent = LastPercent,
        StepOffSeconds = StepOffSeconds,
        Spares = [.. Spares.Select(good => new DefinitionId(good))],
    };
}
