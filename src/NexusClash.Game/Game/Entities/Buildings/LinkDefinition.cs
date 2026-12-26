using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored form of an end between which and another Goods move by themselves; <see cref="LinkRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LinkDefinition : Resource
{
    [Export] public LinkKind Kind { get; set; } = LinkKind.Hoist;

    /// <summary>How much goes at a time; through a pipe, in a second.</summary>
    [Export] public int Load { get; set; } = 1;

    /// <summary>How long a way there takes, however short it is.</summary>
    [Export] public float TripSeconds { get; set; }

    /// <summary>How many metres a second it makes besides; 0 when the length of the way makes no difference.</summary>
    [Export] public float Speed { get; set; }

    /// <summary>How far apart the ends may be, in metres.</summary>
    [Export] public float Longest { get; set; }

    /// <summary>What a balloon can take in the air, and how long until the next one flies.</summary>
    [Export] public int MaxHp { get; set; }
    [Export] public int RefitSeconds { get; set; }

    /// <summary>How far from its middle a balloon is hit, in metres.</summary>
    [Export] public float BalloonRadius { get; set; }

    /// <summary>How long the trench of a pipe lies open for each metre.</summary>
    [Export] public float DigSecondsPerMetre { get; set; }

    /// <summary>The ids of the Goods of which one can go through a pipe; empty for what carries anything.</summary>
    [Export] public string[] Goods { get; set; } = [];

    /// <summary>The id of the building at the foot of the Cliff that a hoist comes with; empty for any other end.</summary>
    [Export] public string Foot { get; set; } = string.Empty;

    public LinkRecord ToRecord() => new()
    {
        Kind = Kind,
        Load = Load,
        TripSeconds = TripSeconds,
        Speed = Speed,
        Longest = Longest,
        MaxHp = MaxHp,
        RefitSeconds = RefitSeconds,
        BalloonRadius = BalloonRadius,
        DigSecondsPerMetre = DigSecondsPerMetre,
        Goods = [.. Goods.Select(good => new DefinitionId(good))],
        Foot = Foot.Length > 0 ? new DefinitionId(Foot) : null,
    };
}
