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

    /// <summary>The cards <paramref name="side"/>'s Team or <paramref name="seat"/> may know of. The aftermath of one is left out, unless it says that it matters (<see cref="CardEffect.ShowsAfter"/>).</summary>
    private static ValueList<CardView> CardsOf(Match match, SideId? side, SideId? seat) =>
    [
        .. match.CardsInPlay.Where(card => (match.Tick < card.EndsAt || match.CardRecordOf(card.Card).Effects.Any(effect => effect.ShowsAfter)) && MaySee(match, card, side, seat)).Select(card => new CardView(
            card.Id, card.Card, card.Target, SecondsUntil(match, card.StartsAt), card.EndsAt == long.MaxValue ? null : SecondsUntil(match, match.Tick < card.EndsAt ? card.EndsAt : card.GoneAt))
        {
            UsesLeft = card.UsesLeft,
            IsAfter = card.EndsAt <= match.Tick,
            Hidden = side == null && card.Target.Good is DefinitionId good ? match.Market!.HiddenOf(good) : 0,
            Named = card.Named,
            SecondsToNaming = SecondsUntil(match, card.NextNamingAt),
            Chosen = [.. card.Chosen.Where(building => side is not SideId viewer || match.Fog.HasDiscovered(viewer, building))],
        }),
    ];

    /// <summary>
    /// Whether <paramref name="side"/>'s Team or <paramref name="seat"/>, null for a Spectator, sees <paramref name="card"/>. One on a building shows to who sees that, and a guard of somebody else's needs somebody near.
    /// A Patent works in the open, and so does a Scheme without a Tell: its building shows it to everybody who ever found that. Of any other a Side knows its own, and what is there for everybody to find. A lie in the news is known to nobody else: the card would give it away. The only place that says so.
    /// </summary>
    private static bool MaySee(Match match, CardInPlay card, SideId? side, SideId? seat)
    {
        if (side is not SideId viewer || seat is not SideId player)
        {
            return true;
        }

        if (match.IsPatent(card.Card))
        {
            return true;
        }

        // What a Side did in a Glade is its own business.
        if (match.Mode.Glades?.FindCard(card.Card) != null && card.Target.Side is SideId owner)
        {
            return match.AreAllies(viewer, owner);
        }

        TellPlace? place = match.SchemePlaceOf(card.Card);
        if (match.TryGetBuilding(card.Target.Building, out BuildingState building))
        {
            if (place == TellPlace.None)
            {
                return match.Fog.HasDiscovered(viewer, building.Id);
            }

            return match.AreAllies(viewer, building.Side)
                || (match.Fog.IsVisibleTo(viewer, building.Id)
                    && (match.CardRecordOf(card.Card).EffectOf<GuardBuilding>() is not GuardBuilding guard || match.HasSomebodyNear(viewer, building, guard.SeenWithin)));
        }

        SchemeHit? hit = null;
        foreach (SchemeHit each in match.SchemeHits)
        {
            hit = each.Id == card.Id ? each : hit;
        }

        return hit == null || match.Control.MayOrder(player, hit.Sender) || match.TellPlaceOf(hit) switch
        {
            TellPlace.None or TellPlace.Ground => true,
            TellPlace.Building => !card.Target.Stake.IsNone,
            TellPlace.Exchange => card.Target.Good != null,
            TellPlace.Hq => hit.Victim is SideId victim && match.Control.MayOrder(player, victim),
            _ => false,
        };
    }

    /// <summary>The Tells <paramref name="seat"/> can look into, null for a Spectator, who alone is told the sender. The only place where that name could leave the Host unexposed. That there is one in the news stays there.</summary>
    private static ValueList<TellView> TellsOf(Match match, SideId? seat)
    {
        SideId? finder = TraderOf(match, seat);
        return
        [
            .. match.SchemeHits.Where(hit => finder is not SideId player ? hit.TellUntil > match.Tick : match.TellPlaceOf(hit) != TellPlace.News && VictimAmong(hit, player) is SideId victim && match.MayLookInto(victim, hit))
                .Select(hit => new TellView(
                    hit.Id, hit.Scheme, finder is SideId player ? VictimAmong(hit, player) : hit.Victim, match.TellPlaceOf(hit), match.TellBuildingOf(hit), SecondsUntil(match, hit.TellUntil), finder == null ? hit.Sender : null)
                {
                    Ground = match.GroundOf(hit.Target),
                }),
        ];

        SideId? VictimAmong(SchemeHit hit, SideId player) =>
            (hit.Victim ?? player) is SideId side && match.Control.MayOrder(seat!.Value, side) ? side : null;
    }

    private static float SecondsUntil(Match match, long tick) => SimMath.Max(0L, tick - match.Tick) / (float)TickRate.TicksPerSecond;
}
