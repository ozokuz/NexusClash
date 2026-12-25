using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>
/// One thing a Faction's rule has going for a whole Side, for the HUD to show: ids and numbers, whose words
/// and icons are authored with the Faction. A rule may have several at once, or none.
/// </summary>
/// <param name="Rule">The rule it belongs to.</param>
/// <param name="Status">Which of the rule's states it is.</param>
/// <param name="Subject">What the state is about, such as the Oath sworn; null when there is only one thing it could be.</param>
public sealed record RuleStateView(DefinitionId Rule, DefinitionId Status, DefinitionId? Subject = null)
{
    /// <summary>How far it is, by each measure that counts.</summary>
    public ValueList<RuleMeasure> Measures { get; init; } = [];

    /// <summary>How long until it ends; null when no time runs.</summary>
    public float? SecondsLeft { get; init; }

    /// <summary>What the Side may take now with a Choose order; empty when it has nothing to choose.</summary>
    public ValueList<DefinitionId> Choices { get; init; } = [];

    /// <summary>False when the Side can see its <see cref="Choices"/> but can't take one now.</summary>
    public bool CanChoose { get; init; }

    /// <summary>The building the Map shows this state around, by how far its first measure is, once the viewer has found it; <see cref="EntityId.None"/> when it knows none.</summary>
    public EntityId ShownAt { get; init; }

    /// <summary>True for what only the Side itself and Spectators know.</summary>
    public bool IsPrivate { get; init; }
}

/// <summary>One number of a Rule state: <paramref name="Amount"/> so far, out of <paramref name="Goal"/>.</summary>
/// <param name="Kind">What is counted.</param>
public sealed record RuleMeasure(DefinitionId Kind, int Amount, int Goal);
