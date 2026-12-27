using Godot;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;

namespace NexusClash.Peoples.Gifts;

/// <summary>A quicker verdict. <see cref="HearSooner"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HearSoonerDefinition : PeopleGiftDefinition
{
    /// <summary>How many Weather cycles after the complaint it comes.</summary>
    [Export] public int Cycles { get; set; }

    public override PeopleGift ToRecord() => new HearSooner(Cycles);
}
