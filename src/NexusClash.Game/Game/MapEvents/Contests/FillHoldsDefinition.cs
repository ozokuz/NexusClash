using Godot;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events;

namespace NexusClash.MapEvents.Contests;

/// <summary>Workers fill holds with one Good each. <see cref="FillHolds"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class FillHoldsDefinition : ContestDefinition
{
    [Export] public int Holds { get; set; }

    /// <summary>How many crates each hold takes.</summary>
    [Export] public int Room { get; set; }

    /// <summary>The most a Worker carries each time.</summary>
    [Export] public int PerTrip { get; set; }

    /// <summary>The least and most the wanted Goods cost normally, in Credits.</summary>
    [Export] public int LeastPrice { get; set; }

    /// <summary>See <see cref="LeastPrice"/>.</summary>
    [Export] public int MostPrice { get; set; }

    public override ContestRules ToRecord() => new FillHolds(Holds, Room, PerTrip, LeastPrice, MostPrice);
}
