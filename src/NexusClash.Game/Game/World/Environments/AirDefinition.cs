using Godot;
using NexusClash.Systems.Goods;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored air of a world where people carry their own. <see cref="AirRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class AirDefinition : Resource
{
    /// <summary>The id of the kind of cover that is air to breathe.</summary>
    [Export] public string Kind { get; set; } = string.Empty;

    /// <summary>How long a full tank lasts, how long an empty one takes to fill, and how much is kept in it for the way back, in seconds.</summary>
    [Export] public int TankSeconds { get; set; }
    [Export] public int FillSeconds { get; set; }
    [Export] public int SpareSeconds { get; set; }

    /// <summary>What a minute with an empty tank takes off a Unit, in percent of its full HP.</summary>
    [Export] public int HarmPerMinute { get; set; }

    /// <summary>From what share of its tank on, in percent, the way to a job and back uses it up: such a job is given up, as it would never get anywhere.</summary>
    [Export] public int TooFarPercent { get; set; }

    /// <summary>How near the place it was sent to, in metres, somebody who turned back counts as still there when it is told to go on.</summary>
    [Export] public float ThereMetres { get; set; }

    /// <summary>From how few seconds on its bar is red.</summary>
    [Export] public int LowSeconds { get; set; }

    /// <summary>At how many buildings with air, the nearest first, somebody looks for a way back.</summary>
    [Export] public int SourcesTried { get; set; } = 1;

    /// <summary>The id of the building each Side with people starts with one of; empty for none.</summary>
    [Export] public string OpeningPost { get; set; } = string.Empty;

    /// <summary>How far that stands from what is gathered there, at least and at most, in metres.</summary>
    [Export] public int PostFromMetres { get; set; }
    [Export] public int PostToMetres { get; set; }

    public AirRecord ToRecord() => new()
    {
        Kind = new DefinitionId(Kind),
        TankSeconds = TankSeconds,
        FillSeconds = FillSeconds,
        SpareSeconds = SpareSeconds,
        HarmPerMinute = HarmPerMinute,
        TooFarPercent = TooFarPercent,
        ThereMetres = ThereMetres,
        SourcesTried = SourcesTried,
        OpeningPost = AuthoredGoods.ToOptionalId(OpeningPost),
        PostFromMetres = PostFromMetres,
        PostToMetres = PostToMetres,
    };
}
