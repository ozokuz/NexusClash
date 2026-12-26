using Godot;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>What a row of crates may hold: <see cref="Amount"/> in each of one Good that normally costs from <see cref="LeastPrice"/> to <see cref="MostPrice"/>.</summary>
[GlobalClass]
public sealed partial class CrateRowDefinition : Resource
{
    [Export] public int LeastPrice { get; set; }
    [Export] public int MostPrice { get; set; }
    [Export] public int Amount { get; set; }

    public CrateRow ToRecord() => new(LeastPrice, MostPrice, Amount);
}
