using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: the cold of a world where only warm buildings work. <see cref="WarmthRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class WarmthDefinition : Resource
{
    /// <summary>The id of the kind of cover that is warmth.</summary>
    [Export] public string Kind { get; set; } = string.Empty;

    /// <summary>How fast a building in the cold works until it is frozen shut, in percent.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int ColdPercent { get; set; }

    /// <summary>How long a building takes in the cold until it is frozen shut, and in the warmth until it is thawed again, in seconds.</summary>
    [Export] public int FreezeSeconds { get; set; }
    [Export] public int ThawSeconds { get; set; }

    /// <summary>How wide the gap between two buildings may be for one to warm the other, in metres.</summary>
    [Export] public float TouchMetres { get; set; }

    /// <summary>The id of the building with a fire that each Side which minds the cold starts with; empty for none.</summary>
    [Export] public string OpeningHearth { get; set; } = string.Empty;

    /// <summary>How far that stands from the edge of the HQ, at least and at most, in metres.</summary>
    [Export] public int HearthFromMetres { get; set; }
    [Export] public int HearthToMetres { get; set; }

    /// <summary>How much more fuel lies in the HQ of such a Side at the start.</summary>
    [Export] public int OpeningFuel { get; set; }

    /// <summary>What warm ground looks like to a Side that minds the cold; null draws nothing (<see cref="Cover.WarmGroundView"/>).</summary>
    [Export] public Material? Ground { get; set; }

    public WarmthRecord ToRecord() => new()
    {
        Kind = new DefinitionId(Kind),
        ColdPercent = ColdPercent,
        FreezeSeconds = FreezeSeconds,
        ThawSeconds = ThawSeconds,
        TouchMetres = TouchMetres,
        OpeningHearth = AuthoredGoods.ToOptionalId(OpeningHearth),
        HearthFromMetres = HearthFromMetres,
        HearthToMetres = HearthToMetres,
        OpeningFuel = OpeningFuel,
    };
}
