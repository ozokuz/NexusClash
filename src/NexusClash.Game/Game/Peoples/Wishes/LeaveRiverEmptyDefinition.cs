using Godot;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Peoples.Wishes;

/// <summary>Nothing is built in the dry river. <see cref="LeaveRiverEmpty"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LeaveRiverEmptyDefinition : PeopleWishDefinition
{
    public override PeopleWish ToRecord() => new LeaveRiverEmpty();
}
