using Godot;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;

namespace NexusClash.Peoples.Gifts;

/// <summary>A comfort without Goods after a full house. <see cref="BringJoy"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BringJoyDefinition : PeopleGiftDefinition
{
    /// <summary>How fast those work who know no comforts, as a share of their own speed.</summary>
    [Export] public float WorkSpeed { get; set; } = 1f;

    /// <summary>From which liking on another Side sees the town during a show.</summary>
    [Export] public int GuestLiking { get; set; }

    public override PeopleGift ToRecord() => new BringJoy(WorkSpeed, GuestLiking);
}
