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

    /// <summary>The id of the building each Side with people starts with one of; empty for none.</summary>
    [Export] public string OpeningPost { get; set; } = string.Empty;

    public AirRecord ToRecord() => new()
    {
        Kind = new DefinitionId(Kind),
        TankSeconds = TankSeconds,
        FillSeconds = FillSeconds,
        SpareSeconds = SpareSeconds,
        HarmPerMinute = HarmPerMinute,
        OpeningPost = AuthoredGoods.ToOptionalId(OpeningPost),
    };
}
