using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The Auction House, which everyone sees alike but for the offers of licences.</summary>
/// <param name="Current">The lot under the hammer; null while there is none.</param>
/// <param name="Upcoming">The next lots, in their order.</param>
/// <param name="Patents">The Patents that have an owner.</param>
public sealed record AuctionHouseView(AuctionView? Current, ValueList<UpcomingLotView> Upcoming, ValueList<PatentView> Patents);

/// <summary>A lot under the hammer.</summary>
/// <param name="Id">What a bid names.</param>
/// <param name="Patent">The Patent; null for a Claim.</param>
/// <param name="SecondsLeft">How long it is still open if nobody bids.</param>
/// <param name="Leader">Who gets it then; null before the first bid.</param>
/// <param name="Bid">What the leader pays then.</param>
/// <param name="NextBid">What the next bid has to be.</param>
public sealed record AuctionView(EntityId Id, LotKind Kind, DefinitionId? Patent, float SecondsLeft, SideId? Leader, Credits Bid, Credits NextBid);

/// <summary>A lot that is still to come.</summary>
/// <param name="Patent">The Patent; null for a Claim, and for a Patent while there is none left to sell.</param>
public readonly record struct UpcomingLotView(LotKind Kind, DefinitionId? Patent, float SecondsToOpen);

/// <summary>A Patent somebody owns.</summary>
/// <param name="Licensee">The rival that has a licence for it; null when none has.</param>
/// <param name="LicencePrice">What the licence costs that one each time.</param>
/// <param name="IsLicenceEnding">True when the licence ends as soon as what was paid for is over.</param>
/// <param name="Offer">A licence it is offered for: only for those who can give Orders for either of the two, and Spectators.</param>
public sealed record PatentView(DefinitionId Patent, SideId Owner, SideId? Licensee, Credits LicencePrice, bool IsLicenceEnding, LicenceOffer? Offer);
