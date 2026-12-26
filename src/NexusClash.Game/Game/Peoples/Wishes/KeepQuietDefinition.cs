using Godot;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Peoples.Wishes;

/// <summary>No fight near them. <see cref="KeepQuiet"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class KeepQuietDefinition : PeopleWishDefinition
{
    /// <summary>How far they see, in metres.</summary>
    [Export] public float Range { get; set; }

    public override PeopleWish ToRecord() => new KeepQuiet(Range);
}
