using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>Schemes as a viewer knows them.</summary>
public static partial class Observer
{
    private static BackMarketView? BackMarketOf(Match match) => match.BackMarket is BackMarket market
        ? new BackMarketView([.. market.Slots.Select(slot => new StallSlotView(slot.Offer, slot.Scheme, slot.Scheme == null ? SecondsUntil(match, slot.FillsAt) : 0f))])
        : null;

    private static PocketView? PocketViewOf(Match match, SideId side) =>
        match.BackMarket is BackMarket market && !match.IsBranch(side) ? new PocketView([.. market.PocketOf(side).Select(held => held.Scheme)], match.SchemePricePerMilleOf(side)) : null;

    private static ValueList<CardView> CardsOf(Match match, SideId? side) =>
    [
        .. match.CardsInPlay.Where(card => MaySee(match, card, side)).Select(card => new CardView(
            card.Id, card.Card, card.Target, SecondsUntil(match, card.StartsAt), card.EndsAt == long.MaxValue ? null : SecondsUntil(match, card.EndsAt))),
    ];

    /// <summary>
    /// Whether <paramref name="side"/>'s Team, null for a Spectator, sees <paramref name="card"/>: a Patent works in the open; of any other it has to see the building it is on, and for a guard of somebody else's it needs to be near.
    /// The only place that says so.
    /// </summary>
    private static bool MaySee(Match match, CardInPlay card, SideId? side) =>
        side is not SideId viewer
        || match.IsPatent(card.Card)
        || (match.TryGetBuilding(card.Target.Building, out BuildingState building)
            && (match.AreAllies(viewer, building.Side)
                || (match.Fog.IsVisibleTo(viewer, building.Id)
                    && (match.CardRecordOf(card.Card).EffectOf<GuardBuilding>() is not GuardBuilding guard || match.HasSomebodyNear(viewer, building, guard.SeenWithin)))));

    /// <summary>The Tells <paramref name="seat"/> can look into, null for a Spectator, who alone is told the sender. The only place where that name could leave the Host unexposed.</summary>
    private static ValueList<TellView> TellsOf(Match match, SideId? seat) =>
    [
        .. match.SchemeHits.Where(hit => seat is SideId player ? match.HasTell(hit) && match.Control.MayOrder(player, hit.Victim) : hit.TellUntil > match.Tick)
            .Select(hit => new TellView(hit.Id, hit.Scheme, hit.Victim, hit.Target.Building, SecondsUntil(match, hit.TellUntil), seat == null ? hit.Sender : null)),
    ];

    private static float SecondsUntil(Match match, long tick) => SimMath.Max(0L, tick - match.Tick) / (float)TickRate.TicksPerSecond;
}
