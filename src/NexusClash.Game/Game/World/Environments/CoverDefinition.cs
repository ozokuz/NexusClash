using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored cover that a building or a grown Deposit gives. <see cref="CoverRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CoverDefinition : Resource
{
    /// <summary>The id of the kind of cover, which counts in the Environments that have it.</summary>
    [Export] public string Kind { get; set; } = string.Empty;
    [Export] public CoverShape Shape { get; set; }

    /// <summary>What one gives of what a place needs, in percent.</summary>
    [Export] public int Share { get; set; }

    /// <summary>How far it reaches from its edge, and how much further than its own width to each side, in metres.</summary>
    [Export] public float Reach { get; set; }
    [Export] public float Spread { get; set; }

    /// <summary>On for a building that gives it only while it has its crew and its power.</summary>
    [Export] public bool NeedsWork { get; set; }

    /// <summary>On when it covers only its own Team.</summary>
    [Export] public bool IsForTeam { get; set; }

    public static ValueList<CoverRecord> ToRecords(CoverDefinition[] covers) => [.. Array.ConvertAll(covers, cover => cover.ToRecord())];

    public CoverRecord ToRecord() => new()
    {
        Kind = new DefinitionId(Kind),
        Shape = Shape,
        Share = Share,
        Reach = Reach,
        Spread = Spread,
        NeedsWork = NeedsWork,
        IsForTeam = IsForTeam,
    };
}
