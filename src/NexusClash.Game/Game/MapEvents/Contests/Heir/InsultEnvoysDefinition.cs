using Godot;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Heir;

namespace NexusClash.MapEvents.Contests.Heir;

/// <summary>The envoys come to the keeper of a shop. <see cref="InsultEnvoys"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class InsultEnvoysDefinition : FieldContestDefinition
{
    /// <summary>Who comes.</summary>
    [Export] public UnitDefinition? Envoy { get; set; }

    /// <summary>How many of them.</summary>
    [Export] public int Count { get; set; }

    /// <summary>How near they have to be to say it, in metres.</summary>
    [Export] public float Reach { get; set; }

    /// <summary>For how many Weather cycles nobody comes to trade.</summary>
    [Export] public int Cycles { get; set; }

    public override ContestRules ToRecord() => new InsultEnvoys(new EnvoyParty(new DefinitionId(Envoy?.Id ?? string.Empty), Count, Reach), Cycles);
}
