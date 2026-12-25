using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Schemes once they leave a pocket: what they may be played on, the guard that catches them, the Tell each leaves, and how long its target is left alone. What a Scheme does
/// is up to its card (Match.Cards.cs). A sender is a secret of the match until its victim looks into the Tell or a guard catches it.
/// </summary>
public sealed partial class Match
{
    private readonly List<SchemeHit> _schemeHits = new();

    /// <summary>Whom Schemes hit lately and who sent them, in the order they were played. Secret.</summary>
    internal IReadOnlyList<SchemeHit> SchemeHits => _schemeHits;

    /// <summary>
    /// True while <paramref name="hit"/> has a Tell to look into: not exposed yet, in time, its building still there, and victim and sender not on one Team by now, as they are once one bought the other.
    /// </summary>
    internal bool HasTell(SchemeHit hit) =>
        !hit.IsExposed && _tick < hit.TellUntil && !AreAllies(hit.Sender, hit.Victim) && (hit.Target.Building.IsNone || IsStanding(hit.Target.Building));

    /// <summary>True when the Team of <paramref name="side"/> has a Unit or a building within <paramref name="metres"/> of <paramref name="building"/>.</summary>
    internal bool HasSomebodyNear(SideId side, BuildingState building, float metres) =>
        _units.Exists(unit => unit.IsAlive && AreAllies(unit.Side, side) && DistanceToEdge(building, unit.Position) <= metres)
        || _buildings.Exists(other => other.IsAlive && other.Side != SideId.Neutral && AreAllies(other.Side, side) && DistanceToEdge(building, other.Position) <= metres);

    private bool IsStanding(EntityId building) => _buildingsById.TryGetValue(building, out BuildingState? found) && found.IsAlive;

    private OrderRejection PlayScheme(BackMarket market, SchemesRecord rules, SideId side, MatchOrder order)
    {
        List<HeldScheme> pocket = market.PocketOf(side);
        int index = pocket.FindIndex(held => held.Scheme == order.Definition);
        if (index < 0)
        {
            return OrderRejection.SchemeNotHeld;
        }

        HeldScheme held = pocket[index];
        CardRecord card = rules.Find(held.Scheme)!.Card;
        OrderRejection rejection = CheckTarget(side, card, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None || building == null)
        {
            return rejection;
        }

        CardTarget target = new(building.Id);
        if (card.Target == CardTargetKind.OwnBuilding)
        {
            PutInPlay(card, target);
        }
        else if ((rejection = CheckRest(rules, card, building.Side, target)) != OrderRejection.None)
        {
            return rejection;
        }
        else if (GuardOf(building) is CardInPlay guard)
        {
            EndCard(guard.Id);
            Expose(new SchemeHit(guard.Id, card.Id, side, building.Side, target, held.Paid, _tick, _tick), wasCaught: true);
        }
        else
        {
            // The Tell is there from the notice for as long as the card would work, even if that is ended sooner.
            CardInPlay played = PutInPlay(card, target);
            _schemeHits.Add(new SchemeHit(played.Id, card.Id, side, building.Side, target, held.Paid, played.StartsAt, played.EndsAt));
        }

        pocket.RemoveAt(index);
        BooksOf(side)!.ShowSoon(held.Paid, last: pocket.Count == 0);
        return OrderRejection.None;
    }

    /// <summary>Whether <paramref name="side"/> may play <paramref name="card"/> on building <paramref name="id"/>, however lately that was hit.</summary>
    private OrderRejection CheckTarget(SideId side, CardRecord card, EntityId id, out BuildingState? building)
    {
        building = null;
        if (!Fog.HasDiscovered(side, id) || !_buildingsById.TryGetValue(id, out BuildingState? found) || !found.IsAlive || found.Side == SideId.Neutral)
        {
            return OrderRejection.InvalidTarget;
        }

        building = found;
        if (card.Target == CardTargetKind.OwnBuilding ? OwnerOf(found.Side) != side : AreAllies(found.Side, side))
        {
            return card.Target == CardTargetKind.OwnBuilding ? OrderRejection.NotOwned : OrderRejection.FriendlyTarget;
        }

        if (!found.IsOperational)
        {
            return OrderRejection.NotOperational;
        }

        if (card.EffectOf<StopWork>() != null && found.AutomaticFactory == null && found.ProductionBuilding == null)
        {
            return OrderRejection.NothingToAffect;
        }

        return card.EffectOf<GuardBuilding>() != null && CardOn<GuardBuilding>(found) != null ? OrderRejection.AlreadySet : OrderRejection.None;
    }

    /// <summary>Whether <paramref name="target"/> and <paramref name="victim"/> have been left alone for long enough. A Side and its Branches count as one.</summary>
    private OrderRejection CheckRest(SchemesRecord rules, CardRecord card, SideId victim, CardTarget target)
    {
        foreach (SchemeHit hit in _schemeHits)
        {
            if (!target.Building.IsNone && hit.Target.Building == target.Building && _tick < hit.StartsAt + TicksOf(rules.BuildingRestSeconds))
            {
                return OrderRejection.BuildingHitLately;
            }

            if (hit.Scheme == card.Id && OwnerOf(hit.Victim) == OwnerOf(victim) && _tick < hit.StartsAt + TicksOf(rules.SameSchemeRestSeconds))
            {
                return OrderRejection.SideHitLately;
            }
        }

        return OrderRejection.None;
    }

    /// <summary>The guard that catches a Scheme on <paramref name="building"/>: its own, or that of a building of its Team it touches.</summary>
    private CardInPlay? GuardOf(BuildingState building)
    {
        CardInPlay? guard = CardOn<GuardBuilding>(building);
        for (int i = 0; guard == null && i < _buildings.Count; i++)
        {
            BuildingState other = _buildings[i];
            guard = other.IsAlive && other.Side != SideId.Neutral && AreAllies(other.Side, building.Side) && Touch(building, other) ? CardOn<GuardBuilding>(other) : null;
        }

        return guard;
    }

    private OrderRejection ExposeScheme(SideId side, EntityId tell)
    {
        // One answer for all, so that trying numbers tells nobody anything.
        int index = _schemeHits.FindIndex(hit => hit.Id == tell && OwnerOf(hit.Victim) == OwnerOf(side) && HasTell(hit));
        if (index < 0)
        {
            return OrderRejection.TellGone;
        }

        _schemeHits[index] = _schemeHits[index] with { IsExposed = true };
        Expose(_schemeHits[index], wasCaught: false);
        return OrderRejection.None;
    }

    /// <summary>
    /// Tells everybody who sent <paramref name="hit"/> and has the sender pay the victim what the Scheme had cost, whether or not it has the Credits, as with any other penalty.
    /// A sender that was bought is still the one named, and its owner pays; one that is out of the match pays nothing.
    /// </summary>
    private void Expose(SchemeHit hit, bool wasCaught)
    {
        Credits paid = IsOutOfPlay(hit.Sender) ? default : hit.Paid;
        BooksOf(hit.Sender)!.Owe(paid);
        BooksOf(hit.Victim)!.Receive(paid);
        _ticker!.Add(new SenderExposed(_tick, hit.Sender, hit.Victim, hit.Scheme, wasCaught));
        _tickEvents.Add(new SchemeExposed(_tick, hit.Victim, System.Numerics.Vector3.Zero, hit.Sender, hit.Scheme, paid, wasCaught));
    }

    private OrderRejection BuyOffScheme(SchemesRecord rules, SideId side, EntityId id)
    {
        OrderRejection rejection = ValidateOwnBuilding(side, id, out BuildingState? building);
        if (rejection != OrderRejection.None || building == null)
        {
            return rejection;
        }

        foreach (CardInPlay card in _cards)
        {
            if (card.Target.Building == building.Id && card.WorksAt(_tick) && rules.Find(card.Card) is { BuyOffCredits: > 0 } scheme)
            {
                rejection = Pay(side, Credits.Of(scheme.BuyOffCredits));
                if (rejection == OrderRejection.None)
                {
                    EndCard(card.Id);
                }

                return rejection;
            }
        }

        return OrderRejection.NothingToAffect;
    }

    /// <summary>
    /// Gives the Schemes that bought <paramref name="side"/> holds to <paramref name="buyer"/>, as far as that has room for them; the rest are lost. Those already played stay as they are:
    /// a Tell belongs to whoever owns the victim now, and whoever owns the sender now pays for it.
    /// </summary>
    private void PassSchemes(SideId side, SideId buyer)
    {
        if (_backMarket is BackMarket market)
        {
            List<HeldScheme> pocket = market.PocketOf(side);
            List<HeldScheme> buyers = market.PocketOf(buyer);
            int kept = SimMath.Clamp(SchemeRules!.MostHeld - buyers.Count, 0, pocket.Count);
            buyers.AddRange(pocket.GetRange(0, kept));
            foreach (HeldScheme lost in pocket.GetRange(kept, pocket.Count - kept))
            {
                BooksOf(buyer)!.ShowSoon(lost.Paid, last: false);
            }

            pocket.Clear();
        }
    }

    /// <summary>What a Side that is out of the match held is lost.</summary>
    private void EmptyPocketsOfTheGone(BackMarket market)
    {
        foreach (SideId side in _sides)
        {
            if (IsOutOfPlay(side))
            {
                market.PocketOf(side).Clear();
            }
        }
    }

    private void ForgetOldHits(SchemesRecord rules) => _schemeHits.RemoveAll(hit =>
        _tick >= hit.TellUntil && _tick >= hit.StartsAt + TicksOf(SimMath.Max(rules.BuildingRestSeconds, rules.SameSchemeRestSeconds)));
}
