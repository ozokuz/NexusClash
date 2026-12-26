using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored form of the shelf of a post by the road; <see cref="ShelfRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ShelfDefinition : Resource
{
    /// <summary>How many Goods its player may choose.</summary>
    [Export] public int Goods { get; set; } = 3;

    /// <summary>How much of each fits.</summary>
    [Export] public int RoomPerGood { get; set; } = 16;

    /// <summary>How far away a building may stand that is served from it, in metres.</summary>
    [Export] public float Reach { get; set; } = 7f;

    /// <summary>How far away the HQ, Depot or post may stand that it is filled from, in metres.</summary>
    [Export] public float LinkReach { get; set; } = 16f;

    /// <summary>How long enemy fighters have to stand at it alone until it is theirs; 0 for one that nobody takes that way.</summary>
    [Export] public int TakenAfterSeconds { get; set; } = 8;

    /// <summary>True for one that only what lies on the same Elevation level is filled from and served from.</summary>
    [Export] public bool IsForItsLevel { get; set; }

    public ShelfRecord ToRecord() => new() { Goods = Goods, RoomPerGood = RoomPerGood, Reach = Reach, LinkReach = LinkReach, TakenAfterSeconds = TakenAfterSeconds, IsForItsLevel = IsForItsLevel };
}
