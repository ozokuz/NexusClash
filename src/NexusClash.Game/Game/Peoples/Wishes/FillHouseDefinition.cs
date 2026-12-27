using Godot;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Peoples.Wishes;

/// <summary>A town to play in, and a crowd. <see cref="FillHouse"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class FillHouseDefinition : PeopleWishDefinition
{
    /// <summary>How much of the town's Workers has to watch, in thousandths.</summary>
    [Export] public int CrowdPerMille { get; set; }

    /// <summary>For how long in each cycle.</summary>
    [Export] public int Seconds { get; set; }

    /// <summary>How near to the stage, in metres.</summary>
    [Export] public float Range { get; set; }

    /// <summary>How near to a building of the Side the stage has to stand, in metres.</summary>
    [Export] public float TownRange { get; set; }

    /// <summary>After how many cycles they leave as friends.</summary>
    [Export] public int StaysCycles { get; set; }

    public override PeopleWish ToRecord() => new FillHouse(CrowdPerMille, Seconds, Range, TownRange, StaysCycles);
}
