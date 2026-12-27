using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Peoples.Wishes;

/// <summary>No light near them. <see cref="KeepDark"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class KeepDarkDefinition : PeopleWishDefinition
{
    /// <summary>The ids of the buildings that count as light.</summary>
    [Export] public string[] Lights { get; set; } = [];

    /// <summary>How far they see, in metres.</summary>
    [Export] public float Range { get; set; }

    public override PeopleWish ToRecord() => new KeepDark(AuthoredIds.ToIds(Lights), Range);
}
