using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;

namespace NexusClash.Peoples.Gifts;

/// <summary>People who haul over the dry river. <see cref="HaulAcross"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HaulAcrossDefinition : PeopleGiftDefinition
{
    /// <summary>The id of the Unit that hauls.</summary>
    [Export] public string Lighter { get; set; } = string.Empty;
    [Export] public int Count { get; set; }
    [Export] public int Load { get; set; }

    public override PeopleGift ToRecord() => new HaulAcross(new DefinitionId(Lighter), Count, Load);
}
