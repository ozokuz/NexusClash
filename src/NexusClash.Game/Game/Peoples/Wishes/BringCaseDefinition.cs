using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Peoples.Wishes;

/// <summary>A complaint about what a rival really did. <see cref="BringCase"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BringCaseDefinition : PeopleWishDefinition
{
    /// <summary>How many Weather cycles after the complaint the verdict comes.</summary>
    [Export] public int Cycles { get; set; }

    /// <summary>For how many cycles a deed can be complained of.</summary>
    [Export] public int Remembers { get; set; }

    /// <summary>The id of the Good that pays for a deed that took none.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>How many of it.</summary>
    [Export] public int Damage { get; set; }

    /// <summary>How often the guilty Side pays what the deed cost.</summary>
    [Export] public int Times { get; set; }

    /// <summary>The Renown it loses besides.</summary>
    [Export] public int VerdictRenown { get; set; }

    public override PeopleWish ToRecord() => new BringCase(Cycles, Remembers, new DefinitionId(Good), Damage, Times, VerdictRenown);
}
