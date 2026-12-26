using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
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

/// <summary>A card at work, or about to be, where the viewer sees it.</summary>
/// <param name="StartsInSeconds">How long until it begins to work; 0 while it does.</param>
/// <param name="SecondsLeft">How long it still works, counted from now, or its aftermath still lasts; null for one that something has to end.</param>
public sealed record CardView(EntityId Id, DefinitionId Card, CardTarget Target, float StartsInSeconds, float? SecondsLeft)
{
    /// <summary>How often it still does something before that ends it; 0 for a card that doesn't count.</summary>
    public int UsesLeft { get; init; }

    /// <summary>How many of its Good it keeps from sale: only for Spectators, never for a player.</summary>
    public int Hidden { get; init; }

    /// <summary>The Good its owner named for it; null before that and for a card that asks for none.</summary>
    public DefinitionId? Named { get; init; }

    /// <summary>How long until its owner may name another; 0 when it may, or never may again.</summary>
    public float SecondsToNaming { get; init; }

    /// <summary>The buildings its owner chose for it, as far as the viewer knows of them.</summary>
    public ValueList<EntityId> Chosen { get; init; } = [];

    /// <summary>True in its aftermath, when that does something of its own.</summary>
    public bool IsAfter { get; init; }

    public bool IsWorking => StartsInSeconds <= 0f && !IsAfter;
}

/// <summary>What a Scheme left behind that gives its sender away.</summary>
/// <param name="Id">What an Order to look into it names.</param>
/// <param name="Victim">The Side it hit, which gives that Order; for one that anybody may look into the viewer's own, or null for a Spectator.</param>
/// <param name="Building">The building at which it is to be found; none for one that isn't at any.</param>
/// <param name="SecondsLeft">How long it is still there.</param>
/// <param name="Sender">Who it gives away: only for Spectators, never for a player.</param>
public sealed record TellView(EntityId Id, DefinitionId Scheme, SideId? Victim, TellPlace Place, EntityId Building, float SecondsLeft, SideId? Sender)
{
    /// <summary>Where on the ground it is, for one at a stake or at a place on the Map.</summary>
    public Vector3? Ground { get; init; }
}
