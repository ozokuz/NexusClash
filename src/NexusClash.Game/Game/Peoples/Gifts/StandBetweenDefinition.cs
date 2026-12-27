using Godot;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;

namespace NexusClash.Peoples.Gifts;

/// <summary>White stones where the Side points, once for each flag. <see cref="StandBetween"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class StandBetweenDefinition : PeopleGiftDefinition
{
    /// <summary>How long they take to come.</summary>
    [Export] public int DelaySeconds { get; set; }

    /// <summary>How long they stay.</summary>
    [Export] public int StaySeconds { get; set; }

    /// <summary>How large the ring is, in metres.</summary>
    [Export] public float Radius { get; set; }

    public override PeopleGift ToRecord() => new StandBetween(DelaySeconds, StaySeconds, Radius);
}
