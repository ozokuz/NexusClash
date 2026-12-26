using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Cards on a stake, a Construction site or a place on the Map: what they hold up, what they charge for, and who ends them by standing there (<see cref="EndWhenRead"/>). A gate that takes a toll has no footprint. Units
/// and Freight go through it as if it weren't there, so it closes no way, and a building may stand on its place.
/// </summary>
public sealed partial class Match
{
    /// <summary>True while a card holds up all work at stake or Construction site <paramref name="place"/>.</summary>
    internal bool IsHeld(EntityId place) => WorkingCard<HoldPlace>(target => !place.IsNone && (target.Building == place || target.Stake == place)) != null;

    /// <summary>What <paramref name="order"/> names of the stakes and Construction sites of rivals, and whose it is. A site is a <paramref name="building"/> too, which a guard may stand by.</summary>
    private OrderRejection FindRivalPlace(SideId side, EntityId id, out CardTarget target, out SideId? victim, out BuildingState? building)
    {
        building = null;
        target = default;
        victim = null;
        if (TryGetStake(id, out StakeState? stake))
        {
            target = new CardTarget(Stake: id);
            victim = stake.Side;
        }
        else if (Fog.HasDiscovered(side, id) && _buildingsById.TryGetValue(id, out BuildingState? site) && site.IsAlive && site.Side != SideId.Neutral)
        {
            target = new CardTarget(id);
            victim = site.Side;
            building = site;
            if (!site.IsUnderConstruction || site.IsDeconstructing)
            {
                return OrderRejection.NothingToAffect;
            }
        }

        return victim is not SideId owner ? OrderRejection.InvalidTarget
            : AreAllies(owner, side) ? OrderRejection.FriendlyTarget
            : OrderRejection.None;
    }

    /// <summary>Whether something can be put up at <paramref name="point"/>, a place Units can walk that <paramref name="side"/> has explored.</summary>
    private OrderRejection FindGround(SideId side, SchemesRecord rules, CardRecord card, Vector3 point, out CardTarget target)
    {
        Vector3 ground = new(point.X, GroundHeightAt(point), point.Z);
        target = new CardTarget(Ground: ground);
        if (!IsExplored(side, ground) || !new WalkingGround(GroundCorners, AllSolids()).IsOpenAt(ground))
        {
            return OrderRejection.NotOnAWay;
        }

        float apart = 2f * (card.EffectOf<TollFreight>()?.Width ?? 0f);
        return _schemeHits.Exists(hit => hit.Target.Ground is Vector3 other && FlatDistance(other, ground) < apart
                && (_tick < hit.StartsAt + TicksOf(rules.BuildingRestSeconds) || _cards.Exists(played => played.Id == hit.Id)))
            ? OrderRejection.GroundTaken
            : OrderRejection.None;
    }

    /// <summary>Whether what <paramref name="target"/> names is still there.</summary>
    private bool IsThere(CardTarget target) => (target.Building.IsNone || IsStanding(target.Building)) && (target.Stake.IsNone || TryGetStake(target.Stake, out _));

    /// <summary>Where on the ground <paramref name="target"/> is that is no finished building; null for anything else.</summary>
    internal Vector3? GroundOf(CardTarget target) => target.Ground ?? (TryGetStake(target.Stake, out StakeState? stake) ? stake.Position : null);

    /// <summary>A tick of standing at what somebody has to read to be rid of it, and of a stake whose time stands still. True when the card at <paramref name="index"/> ends with it.</summary>
    private bool TickPlace(int index)
    {
        CardInPlay card = _cards[index];
        if (!card.WorksAt(_tick))
        {
            return false;
        }

        CardRecord record = CardRecordOf(card.Card);
        if (record.EffectOf<TollFreight>() != null && _schemeHits.Exists(hit => hit.Id == card.Id && IsOutOfPlay(hit.Sender)))
        {
            // Nobody is left to pay.
            return true;
        }

        if (record.EffectOf<HoldPlace>() != null && TryGetStake(card.Target.Stake, out StakeState? stake) && !IsExpired(stake))
        {
            stake.PutOff();
        }

        if (record.EffectOf<EndWhenRead>() is not EndWhenRead rule)
        {
            return false;
        }

        // In parts of a second that both times go into evenly.
        int gained = 0;
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && !unit.Mover.IsMoving && RaceWeightOf(unit) > 0 && MayRead(unit.Side, card) && IsNear(unit, card.Target, rule.Within))
            {
                gained = SimMath.Max(gained, unit.Hero != null ? rule.WorkerSeconds : rule.HeroSeconds);
            }
        }

        int read = gained == 0 ? 0 : card.Read + gained;
        _cards[index] = card with { Read = read };
        return read >= rule.WorkerSeconds * rule.HeroSeconds * TickRate.TicksPerSecond;
    }

    /// <summary>Whether people of <paramref name="side"/> can end <paramref name="card"/>: those of the Team it hit, or everybody's but the sender's.</summary>
    private bool MayRead(SideId side, CardInPlay card) =>
        side != SideId.Neutral && _schemeHits.Find(hit => hit.Id == card.Id) is SchemeHit hit && (hit.Victim is SideId victim ? AreAllies(side, victim) : !AreAllies(side, hit.Sender));

    private bool IsNear(UnitState unit, CardTarget target, float metres) =>
        target.Ground is Vector3 ground ? FlatDistance(unit.Position, ground) <= metres
        : TryGetStake(target.Stake, out StakeState? stake) ? FlatDistance(unit.Position, ClosestEdgePoint(stake.Position, stake.Footprint, unit.Position)) <= metres
        : _buildingsById.TryGetValue(target.Building, out BuildingState? building) && DistanceToEdge(building, unit.Position) <= metres;

    private static float FlatDistance(Vector3 a, Vector3 b) => Movement.UnitMover.FlatDistance(a, b);

    /// <summary>
    /// The card that takes a toll of what comes in at <paramref name="building"/>, with what it takes for a piece that costs <paramref name="each"/> without it; null when none does. Of several gates on the way only
    /// the dearest takes one, the first of those that cost the same: otherwise a row of them would have no limit.
    /// </summary>
    private (CardInPlay Card, Credits Toll)? TollOf(BuildingState building, Credits each)
    {
        (CardInPlay Card, Credits Toll)? dearest = null;
        foreach (CardInPlay card in _cards)
        {
            if (card.Target.Ground is Vector3 gate && card.WorksAt(_tick) && CardRecordOf(card.Card).EffectOf<TollFreight>() is TollFreight toll
                && new Credits(each.Hundredths * toll.ExtraPerMille / 1000) is Credits asked && (dearest == null || asked > dearest.Value.Toll)
                && WaysOf(building.Side).Pass(building.NavFootprint, gate, toll.Width))
            {
                dearest = (card, asked);
            }
        }

        return dearest;
    }

    /// <summary>Has <paramref name="building"/>'s Side pay the toll for <paramref name="pieces"/> that came in there to whoever put the gate up. Its own goes back into its own purse.</summary>
    private void PayToll(BuildingState building, Credits each, long pieces)
    {
        if (_cards.Count > 0 && BooksOf(building.Side) is SideBooks payer && TollOf(building, each) is (CardInPlay card, Credits toll))
        {
            SideId sender = _schemeHits.Find(hit => hit.Id == card.Id)!.Sender;
            PassCreditsUnseen(payer, BooksOf(sender)!, new Credits(toll.Hundredths * pieces));
        }
    }

    /// <summary><see cref="PassCredits"/> for a Scheme whose sender nobody knows: a Worth that rises by what another falls would name it.</summary>
    private void PassCreditsUnseen(SideBooks from, SideBooks to, Credits amount)
    {
        PassCredits(from, to, amount);
        from.HoldUntilSettlement(amount);
        to.HoldUntilSettlement(new Credits(-amount.Hundredths));
    }

    /// <summary>Has <paramref name="from"/> pay <paramref name="to"/> what a rule says, whether or not it has the Credits. Between partners it is noted as what they give each other, so that it lifts no Share price.</summary>
    private void PassCredits(SideBooks from, SideBooks to, Credits amount)
    {
        from.Owe(amount);
        to.Receive(amount);
        if (PartnerRules != null && from != to && AreAllies(from.Side, to.Side))
        {
            from.NoteFromPartner(new Credits(-amount.Hundredths));
            to.NoteFromPartner(amount);
        }
    }
}
