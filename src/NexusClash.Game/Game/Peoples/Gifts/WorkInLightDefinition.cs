using Godot;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;

namespace NexusClash.Peoples.Gifts;

/// <summary>Work in a Storm where a lamp burns. <see cref="WorkInLight"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class WorkInLightDefinition : PeopleGiftDefinition
{
    /// <summary>From which liking on a Side sees what moves in the light of every lamp.</summary>
    [Export] public int SeesFrom { get; set; }

    public override PeopleGift ToRecord() => new WorkInLight(SeesFrom);
}
