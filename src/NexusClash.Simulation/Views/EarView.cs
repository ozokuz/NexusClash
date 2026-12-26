using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Statecraft;

namespace NexusClash.Simulation.Views;

/// <summary>
/// An ear that the viewer's Side pays for, or one it has found in a building of its own (<see cref="BuyEars"/>). Whoever pays for it gets <see cref="News"/> and never learns that it was
/// found; whoever found it gets <see cref="Story"/>. A Spectator gets both.
/// </summary>
/// <param name="Owner">Who pays for it.</param>
/// <param name="Of">Whose building it was it is.</param>
public sealed record EarView(EntityId Building, SideId Owner, SideId Of)
{
    public EarReportView? News { get; init; }

    /// <summary>What it says by order of the building's owner.</summary>
    public EarStory? Story { get; init; }
}

/// <summary>What an ear says of its building, true or not.</summary>
/// <param name="Stores">What lies there.</param>
/// <param name="Makes">The recipe or the Unit that is made there; null for none.</param>
/// <param name="Queue">The Units that wait to be made.</param>
/// <param name="Studies">The technologies that are studied there.</param>
public sealed record EarReportView(GoodAmounts Stores, DefinitionId? Makes, ValueList<DefinitionId> Queue, ValueList<DefinitionId> Studies);
