using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Peoples;

/// <summary>Editor-authored victory by Renown. <see cref="RenownVictoryRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class RenownVictoryDefinition : Resource
{
    /// <summary>How much of it a Side needs, and it must have more than every rival.</summary>
    [Export] public int Renown { get; set; }

    /// <summary>For how many whole Weather cycles it has to stay so.</summary>
    [Export] public int Cycles { get; set; }

    public RenownVictoryRecord ToRecord() => new(Renown, Cycles);
}
