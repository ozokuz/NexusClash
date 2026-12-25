using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Factions.Rules;

/// <summary>Editor-authored Oath: what its Side must do in how long, and what it earns. <see cref="OathRecord"/> has the rule in full.</summary>
[GlobalClass]
public sealed partial class OathDefinition : RuleSubjectDefinition
{
    [Export] public OathTask Task { get; set; }

    /// <summary>How many it takes; unused by an Oath to lose nobody.</summary>
    [Export] public int Count { get; set; } = 1;

    /// <summary>The time it has to be kept in.</summary>
    [Export] public float Seconds { get; set; }

    /// <summary>How long ground must be held without a break.</summary>
    [Export] public float HoldSeconds { get; set; }

    /// <summary>How much of the rule's Good keeping it pays.</summary>
    [Export] public int Reward { get; set; }

    public OathRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Task = Task,
        Count = Count,
        Seconds = Seconds,
        HoldSeconds = HoldSeconds,
        Reward = Reward,
    };
}
