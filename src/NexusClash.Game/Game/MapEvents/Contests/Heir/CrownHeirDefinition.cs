using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Heir;

namespace NexusClash.MapEvents.Contests.Heir;

/// <summary>A coronation, at which there is nothing to do but to watch. <see cref="CrownHeir"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CrownHeirDefinition : FieldContestDefinition
{
    /// <summary>What each supporter has of it.</summary>
    [Export] public int Renown { get; set; }

    public override ContestRules ToRecord() => new CrownHeir(Renown);
}
