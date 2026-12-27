using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Relics: things out of Glades (Match.Burdens.cs) that work for whoever has them in a building (<see cref="RelicRecord"/>). A rival's Worker can take one out of a building where people walk about; where only carts do, a Relic
/// is at the HQ at once and changes hands when its owner puts it up for sale.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often a Relic looks round, in ticks.</summary>
    private const int RelicBeat = TickRate.TicksPerSecond / 2;

    /// <summary>How far beyond its circle somebody still counts as leaving it, in metres.</summary>
    private const float LeavingBand = 3f;

    internal RelicRecord? RelicOf(GladeBurden burden) => BurdenRecordOf(burden.Kind).Relic;

    /// <summary>Whose building <paramref name="burden"/> lies at; Neutral for nobody's.</summary>
    private SideId HostOf(GladeBurden burden) => SideOf(burden.To) ?? SideId.Neutral;

    /// <summary>The Relic that works for <paramref name="side"/>: of those in its buildings the one it put down last. Null without one.</summary>
    internal GladeBurden? WorkingRelicOf(SideId side)
    {
        GladeBurden? last = null;
        foreach (GladeBurden burden in _burdens)
        {
            if (burden.IsThere && RelicOf(burden) != null && _buildingsById.TryGetValue(burden.To, out BuildingState? at) && at.Side == side && at.IsOperational && (last == null || burden.Since > last.Value.Since))
            {
                last = burden;
            }
        }

        return last;
    }

    internal bool IsAtWork(GladeBurden burden) => burden.IsThere && RelicOf(burden) != null && WorkingRelicOf(HostOf(burden))?.Id == burden.Id;

    /// <summary>The power of type <typeparamref name="T"/> that works for <paramref name="side"/> now; null without one.</summary>
    internal T? RelicPowerOf<T>(SideId side)
        where T : RelicPower => _burdens.Count == 0 || WorkingRelicOf(side) is not { WrappedBy: SideId.Neutral } relic ? null : RelicOf(relic)!.PowerOf<T>();

    /// <summary>True for a Unit that is taking a Relic out of a building of another Side and hasn't got it yet.</summary>
    private bool IsStealing(UnitState unit, GladeBurden burden) => burden.IsThere && !AreAllies(HostOf(burden), unit.Side);

    /// <summary>True once <paramref name="unit"/>, which stands at <paramref name="burden"/>, may lift it.</summary>
    private bool TryLift(UnitState unit, GladeBurden burden)
    {
        if (!IsStealing(unit, burden))
        {
            return true;
        }

        if (burden.LiftAt == 0)
        {
            SetBurden(burden with { LiftAt = _tick + TicksOf(RelicOf(burden)!.StealSeconds) });
            return false;
        }

        if (_tick < burden.LiftAt)
        {
            return false;
        }

        _tickEvents.Add(new RelicStolen(_tick, HostOf(burden), burden.Position, burden.Kind, unit.Side));
        return true;
    }

    void IEventHost.HandOutRelic(ContestResult result, HandOutRelic given)
    {
        // An extra leaves those alone that another Glade has as what it is about.
        HashSet<DefinitionId> kept = given.IsExtra ? [.. _glades.SelectMany(each => ContentOf(each).AllEffects).OfType<HandOutRelic>().Where(other => !other.IsExtra).SelectMany(other => other.Relics).Select(relic => relic.Id)] : [];
        BurdenRecord[] left = [.. given.Relics.Where(relic => !kept.Contains(relic.Id) && !_burdens.Exists(burden => burden.Kind == relic.Id))];
        if (left.Length > 0)
        {
            ((IEventHost)this).HandOut(result, left[((IEventHost)this).Random.Next(0, left.Length)], 1, Whose.Winner);
        }
        else if (result.Glade is GladeState glade)
        {
            ApplyInGlade(glade, given.Otherwise, result.Winners.Any() ? result.Winners.First() : null);
        }
    }

    private void TickRelics()
    {
        TickStoppedTimes();
        TickStars();
        TickGiants();
        TickCellars();
        if (_burdens.Count == 0 || _tick % RelicBeat != 0)
        {
            return;
        }

        foreach (GladeBurden burden in _burdens.ToArray())
        {
            if (burden.WrappedBy == SideId.Neutral && IsAtWork(burden) && RelicOf(burden)!.PowerOf<RingForRivals>() is RingForRivals bell)
            {
                Ring(burden, bell);
            }
        }
    }

    private void Ring(GladeBurden burden, RingForRivals bell)
    {
        SideId owner = HostOf(burden);
        float reach = bell.Cells * BuildGrid.CellSize;
        bool HasComeNear(UnitState unit) => unit.Side != SideId.Neutral && !AreAllies(unit.Side, owner) && Vector3.Distance(unit.Position, burden.Position) <= reach;
        bool IsLeaving(UnitState unit) => unit.Side == owner && unit is { Weapon: not null, Gathering: null, Mover.IsMoving: true } && Vector3.Distance(unit.Position, burden.Position) is float away && away > reach && away <= reach + LeavingBand;
        if (_tick >= burden.ReadyAt && _units.Find(unit => unit.CanBeHit && HasComeNear(unit)) is UnitState rival)
        {
            burden = burden with { ReadyAt = _tick + TicksOf(bell.EverySeconds) };
            _tickEvents.Add(new RelicRang(_tick, owner, rival.Position, burden.Kind, owner));
        }

        if (_tick >= burden.OtherReadyAt && _units.Find(unit => unit.CanBeHit && IsLeaving(unit)) is UnitState leaving)
        {
            burden = burden with { OtherReadyAt = _tick + TicksOf(bell.EverySeconds) };
            foreach (SideId side in _sides.Where(side => !AreAllies(side, owner)))
            {
                _tickEvents.Add(new RelicRang(_tick, side, leaving.Position, burden.Kind, owner));
            }
        }

        SetBurden(burden);
    }

    /// <summary>A Relic that names whoever plays Schemes knows no difference between its owner and others.</summary>
    private void NameSchemer(SchemeHit hit)
    {
        if (hit.Victim is SideId victim && (RelicPowerOf<NameSchemers>(victim) ?? RelicPowerOf<NameSchemers>(hit.Sender)) != null)
        {
            _ticker!.Add(new SenderExposed(_tick, hit.Sender, victim, hit.Scheme, false));
        }
    }

    /// <summary>Puts a Relic in the issuer's own building up for sale, for Value 1, or takes it back.</summary>
    private OrderOutcome SubmitOfferRelic(SideId issuer, MatchOrder order, OrderTag tag)
    {
        int index = _burdens.FindIndex(burden => burden.Id == order.Target);
        if (index < 0 || GladeRules!.Survey == null || !_burdens[index].IsThere || HostOf(_burdens[index]) != issuer || RelicOf(_burdens[index]) == null || order.Value is not (0 or 1))
        {
            return OrderOutcome.Of(tag, order.Kind, OrderRejection.InvalidOrder);
        }

        if (_burdens[index].IsForSale == (order.Value == 1))
        {
            return OrderOutcome.Of(tag, order.Kind, OrderRejection.AlreadySet);
        }

        _burdens[index] = _burdens[index] with { IsForSale = order.Value == 1 };
        return OrderOutcome.Of(tag, order.Kind, OrderRejection.None);
    }

    private OrderOutcome SubmitBuyRelic(SideId issuer, MatchOrder order, OrderTag tag)
    {
        int index = _burdens.FindIndex(burden => burden.Id == order.Target);
        OrderRejection rejection = index < 0 || GladeRules!.Survey == null || !KnowsOfBurden(issuer, _burdens[index]) || HostOf(_burdens[index]) == issuer ? OrderRejection.InvalidOrder
            : !_burdens[index].IsForSale || HostOf(_burdens[index]) == SideId.Neutral || HomeOf(issuer, _burdens[index].Position) == null ? OrderRejection.NotForSale : OrderRejection.None;
        if (rejection == OrderRejection.None)
        {
            var price = Credits.Of(RelicOf(_burdens[index])!.SalePrice);
            if (Pay(issuer, price) is not OrderRejection.None and var unpaid)
            {
                return OrderOutcome.Of(tag, order.Kind, unpaid);
            }

            BooksOf(HostOf(_burdens[index]))!.Receive(price);
            GladeBurden sold = _burdens[index];
            Arrive(sold with { IsForSale = false }, HomeOf(issuer, sold.Position)!);
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }
}
