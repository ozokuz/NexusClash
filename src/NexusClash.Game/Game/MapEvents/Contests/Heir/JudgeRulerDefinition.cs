using Godot;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Heir;

namespace NexusClash.MapEvents.Contests.Heir;

/// <summary>The envoys come to a ruler. <see cref="JudgeRuler"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class JudgeRulerDefinition : FieldContestDefinition
{
    /// <summary>Who comes.</summary>
    [Export] public UnitDefinition? Envoy { get; set; }

    /// <summary>How many of them.</summary>
    [Export] public int Count { get; set; }

    /// <summary>How near they have to be to say it, in metres.</summary>
    [Export] public float Reach { get; set; }

    /// <summary>What each supporter of a real one has of it.</summary>
    [Export] public int Renown { get; set; }

    /// <summary>How many times what they got supporters of a fraud pay back.</summary>
    [Export] public int PayBackTimes { get; set; }

    public override ContestRules ToRecord() => new JudgeRuler(new EnvoyParty(new DefinitionId(Envoy?.Id ?? string.Empty), Count, Reach), Renown, PayBackTimes);
}
