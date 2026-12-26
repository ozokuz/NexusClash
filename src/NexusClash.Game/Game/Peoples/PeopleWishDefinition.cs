using Godot;
using NexusClash.Simulation.Peoples;

namespace NexusClash.Peoples;

/// <summary>Editor-authored wish of a people. <see cref="PeopleWish"/> has the rules in full.</summary>
public abstract partial class PeopleWishDefinition : Resource
{
    /// <summary>What they want, as a short line. The people's numbers go in, as in "{Wishes.0.Amount}".</summary>
    [Export] public string Text { get; set; } = string.Empty;

    /// <summary>Why they bear a grudge when it was this; empty for a wish they only miss.</summary>
    [Export] public string GrudgeText { get; set; } = string.Empty;

    public abstract PeopleWish ToRecord();
}
