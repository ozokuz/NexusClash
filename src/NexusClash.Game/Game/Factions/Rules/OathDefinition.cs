using System.Globalization;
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

    /// <summary>The description with this Oath's own numbers for "{count}", "{seconds}", "{hold}" and "{reward}".</summary>
    public override string Describe() => Description
        .Replace("{count}", Count.ToString(CultureInfo.InvariantCulture))
        .Replace("{seconds}", Seconds.ToString("0.#", CultureInfo.InvariantCulture))
        .Replace("{hold}", HoldSeconds.ToString("0.#", CultureInfo.InvariantCulture))
        .Replace("{reward}", Reward.ToString(CultureInfo.InvariantCulture));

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
