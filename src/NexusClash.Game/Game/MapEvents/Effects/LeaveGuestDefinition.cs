using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Lets somebody complain on the steps of the winner's HQ until it builds a home. <see cref="LeaveGuest"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LeaveGuestDefinition : EventEffectDefinition
{
    /// <summary>The id of the Guest.</summary>
    [Export] public string Guest { get; set; } = string.Empty;

    /// <summary>What the guest is called, for the player.</summary>
    [Export] public string GuestName { get; set; } = string.Empty;

    /// <summary>What sits on the steps.</summary>
    [Export] public PackedScene? Look { get; set; }

    /// <summary>By how many steps that lowers the mood.</summary>
    [Export] public int MoodSteps { get; set; } = 1;

    public override EventEffect ToRecord() => new LeaveGuest(new DefinitionId(Guest), MoodSteps);
}
