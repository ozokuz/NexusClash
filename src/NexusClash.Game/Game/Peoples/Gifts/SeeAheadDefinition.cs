using Godot;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;

namespace NexusClash.Peoples.Gifts;

/// <summary>The next Storms, and the card after the next. <see cref="SeeAhead"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SeeAheadDefinition : PeopleGiftDefinition
{
    /// <summary>How many Storms.</summary>
    [Export] public int Storms { get; set; }

    public override PeopleGift ToRecord() => new SeeAhead(Storms);
}
