using Godot;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;

namespace NexusClash.Peoples.Gifts;

/// <summary>A warning before the river comes back. <see cref="KnowRiver"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class KnowRiverDefinition : PeopleGiftDefinition
{
    /// <summary>How many Weather cycles before.</summary>
    [Export] public int Cycles { get; set; }

    public override PeopleGift ToRecord() => new KnowRiver(Cycles);
}
