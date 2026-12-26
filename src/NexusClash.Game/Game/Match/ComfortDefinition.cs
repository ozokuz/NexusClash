using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored comfort: a Good people like to have where they live. <see cref="ComfortRecord"/> has the rule in full.</summary>
[GlobalClass]
public sealed partial class ComfortDefinition : Resource
{
    /// <summary>The id of the Good.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>For how many people one of it does for a cycle.</summary>
    [Export] public int PeoplePerGood { get; set; } = 1;

    /// <summary>On when it counts half once people had no other luxury for a whole cycle.</summary>
    [Export] public bool IsLuxury { get; set; }

    /// <summary>On when what is left of it at the end of a cycle is lost.</summary>
    [Export] public bool GoesFlat { get; set; }

    /// <summary>What stands for it on the shelf of a Commons, by the name of the part in its scene; empty for crates.</summary>
    [Export] public string ShelfPart { get; set; } = string.Empty;

    public ComfortRecord ToRecord() => new(new DefinitionId(Good), PeoplePerGood, IsLuxury, GoesFlat);
}
