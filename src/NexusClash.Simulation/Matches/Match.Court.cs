using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The court in a Glade: while there is one on the Map it remembers what Sides steal from each other, destroy and scheme (<see cref="Harm"/>), makes them pay it back, and lets whoever sits in its chair forbid all attacks for a while.
/// </summary>
public sealed partial class Match
{
    private readonly List<Harm> _harms = [];
    private readonly List<CourtSeat> _courtSeats = [];

    /// <summary>Until this tick nobody's attack does anything; 0 when nobody forbade it yet.</summary>
    private long _truceUntil;

    /// <summary>True while all attacks are forbidden: weapons rest, and nothing one Side does hurts another.</summary>
    internal bool IsTruce => _tick < _truceUntil;

    internal float TruceSeconds => IsTruce ? (_truceUntil - _tick) * TickRate.TickSeconds : 0f;

    /// <summary>Until the one in the chair of <paramref name="side"/> may forbid all attacks again, in seconds; null when it has nobody there.</summary>
    internal float? ChairRestOf(SideId side) => _courtSeats.FindIndex(seat => seat.Side == side) is >= 0 and var index && Court() != null ? SimMath.Max(0f, (_courtSeats[index].ReadyAt - _tick) * TickRate.TickSeconds) : null;

    /// <summary>The Glade with a court that still sits; null without one.</summary>
    private GladeState? Court() => _glades.Find(glade => !glade.IsOver && ContentOf(glade).AllEffects.Any(effect => effect is SettleCase));

    private void NoteHarm(SideId? by, SideId victim, DefinitionId? good, int amount)
    {
        if (_glades.Count == 0 || amount <= 0 || by is not (not null and not SideId.Neutral and SideId offender) || victim == SideId.Neutral || AreAllies(offender, victim) || Court() is not GladeState court)
        {
            return;
        }

        int window = ContentOf(court).AllEffects.OfType<SettleCase>().Max(suit => suit.WithinSeconds);
        _harms.RemoveAll(harm => harm.Tick < _tick - TicksOf(window));
        _harms.Add(new Harm(_tick, offender, victim, good, amount));
    }

    /// <summary>As if <paramref name="by"/> had just done <paramref name="victim"/> that harm, for tests.</summary>
    internal void StageHarm(SideId by, SideId victim, DefinitionId? good, int amount) => NoteHarm(by, victim, good, amount);

    private void NoteHarm(SideId? by, BuildingState building)
    {
        if (_glades.Count == 0 || building.IsUnderConstruction)
        {
            return;
        }

        foreach (GoodAmount part in Definitions.GetBuilding(building.Definition).Cost)
        {
            NoteHarm(by, building.Side, part.Good, part.Amount);
        }
    }

    /// <summary>What <paramref name="victim"/> can sue others for at the court now, the worst first; nothing while it knows of no way to a court, or it would learn what is inside a closed Glade.</summary>
    internal IReadOnlyList<(SideId By, int Amount)> CasesOf(SideId victim) => _harms.Count == 0 || Court() is not GladeState court || !KnowsOpen(victim, court) ? [] : CasesOf(victim, ContentOf(court).AllEffects.OfType<SettleCase>().Max(suit => suit.WithinSeconds));

    private List<(SideId By, int Amount)> CasesOf(SideId victim, int withinSeconds) =>
        [.. _harms.Where(harm => harm.Victim == victim && harm.Tick >= _tick - TicksOf(withinSeconds) && !IsOutOfPlay(harm.By) && !AreAllies(harm.By, victim)).GroupBy(harm => harm.By)
            .Select(harms => (harms.Key, harms.Sum(harm => harm.Amount))).OrderByDescending(found => found.Item2).ThenBy(found => found.Key)];

    bool IEventHost.HasCase(SideId side, int withinSeconds) => _harms.Count > 0 && CasesOf(side, withinSeconds).Count > 0;

    void IEventHost.SettleCase(ContestResult result, int withinSeconds, int perMille)
    {
        SideId victim = result.Winners.FirstOrDefault(SideId.Neutral);
        if (victim == SideId.Neutral || CasesOf(victim, withinSeconds) is not [var (offender, _), ..])
        {
            return;
        }

        bool IsOfCase(Harm harm) => harm.Victim == victim && harm.By == offender;
        List<GoodAmount> paid = [];
        int total = 0;
        foreach (IGrouping<DefinitionId?, Harm> lost in _harms.Where(IsOfCase).GroupBy(harm => harm.Good))
        {
            int owed = (int)((long)lost.Sum(harm => harm.Amount) * perMille / 1000);
            if (lost.Key is not DefinitionId good)
            {
                Credits price = new(owed);
                ((IEventHost)this).Charge(offender, price);
                ((IEventHost)this).Pay(victim, price);
                total += (int)price.Whole;
                continue;
            }

            int has = SimMath.Min(owed, Goods.Available(offender, GoodsContext.SideWide, good));
            if (has > 0 && Goods.TryCharge(offender, GoodsContext.SideWide, good, has))
            {
                paid.Add(new GoodAmount(good, has));
                total += has;
            }
        }

        _harms.RemoveAll(IsOfCase);
        if (paid.Count > 0)
        {
            // It is the offender's, not the Glade's: a fire in the Cover took nothing of it.
            ((IEventHost)this).GiveGoods(result with { PerMille = 1000 }, [.. paid]);
        }

        TellEverybody(ForbiddenNewsKind.CasePaid, offender, result.Glade, victim, null, total);
    }

    void IEventHost.ForgiveDeeds(ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            Harm worst = _harms.Where(harm => harm.By == side).OrderByDescending(harm => harm.Amount).FirstOrDefault();
            _harms.RemoveAll(harm => harm.By == side);
            TellEverybody(ForbiddenNewsKind.Confessed, side, result.Glade, worst.Victim, worst.Good, worst.Amount);
        }
    }

    void IEventHost.TakeChair(ContestResult result, int seconds)
    {
        foreach (SideId side in result.Winners)
        {
            _courtSeats.Add(new CourtSeat(side, _tick, seconds));
        }
    }

    void IEventHost.KeepCrew(ContestResult result, int count)
    {
        foreach (SideId side in result.Winners.ToArray())
        {
            if (result.Glade is GladeState glade && CampOf(glade, side) is GladeCamp camp)
            {
                TakeOut([.. UnitsInsideOf(camp.Building).Where(unit => unit.IsAlive && unit.IsOfCrew).Take(count)]);
            }
        }
    }

    private OrderOutcome SubmitCallTruce(SideId issuer, MatchOrder order, OrderTag tag)
    {
        int index = _courtSeats.FindIndex(seat => seat.Side == issuer);
        OrderRejection rejection = index < 0 || Court() == null ? OrderRejection.NobodyInTheChair
            : IsTruce ? OrderRejection.AlreadySet
            : _tick < _courtSeats[index].ReadyAt ? OrderRejection.StillResting
            : OrderRejection.None;
        if (rejection == OrderRejection.None)
        {
            CourtSeat seat = _courtSeats[index];
            _truceUntil = _tick + TicksOf(seat.Seconds);
            _courtSeats[index] = seat with { ReadyAt = _tick + CycleTicks };
            TellEverybody(ForbiddenNewsKind.TruceCalled, issuer, Court(), SideId.Neutral, null, seat.Seconds);
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    /// <summary>Everybody hears what came of a Forbidden Glade.</summary>
    private void TellEverybody(ForbiddenNewsKind kind, SideId side, GladeState? glade, SideId other = SideId.Neutral, DefinitionId? thing = null, int amount = 0) =>
        _tickEvents.Add(new ForbiddenNews(_tick, side, glade?.Position ?? HqPlaceOf(side), kind, other, thing, amount));

    private void WalkCourt(IStateWalker walker)
    {
        WalkList<Harm>(walker, _harms, harm => Harm.Walk(walker, harm));
        WalkList<CourtSeat>(walker, _courtSeats, seat => CourtSeat.Walk(walker, seat));
        walker.Walk(ref _truceUntil);
    }
}
