using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The stall of the Back Market.</summary>
public sealed record BackMarketView(ValueList<StallSlotView> Slots);

/// <summary>One place on the stall.</summary>
/// <param name="Offer">What an Order to buy it names; none while the place is empty.</param>
/// <param name="Scheme">The Scheme there; null while the place is empty.</param>
/// <param name="SecondsToNext">How long an empty place stays so.</param>
public readonly record struct StallSlotView(EntityId Offer, DefinitionId? Scheme, float SecondsToNext);

/// <summary>What only the Side itself and Spectators know of its dealings at the Back Market.</summary>
/// <param name="Held">The Schemes it holds, in the order it got them.</param>
/// <param name="PricePerMille">What it pays for a Scheme now, in thousandths of the price.</param>
public sealed record PocketView(ValueList<DefinitionId> Held, int PricePerMille);
