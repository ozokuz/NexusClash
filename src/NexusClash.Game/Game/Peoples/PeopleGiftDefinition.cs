using Godot;
using NexusClash.Simulation.Peoples;

namespace NexusClash.Peoples;

/// <summary>Editor-authored gift of a people to the Side with its flag. <see cref="PeopleGift"/> has the rules in full.</summary>
public abstract partial class PeopleGiftDefinition : Resource
{
    /// <summary>What the Side has of it, as a short line with the people's numbers.</summary>
    [Export] public string Text { get; set; } = string.Empty;

    public abstract PeopleGift ToRecord();
}
