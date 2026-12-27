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

/// <summary>Time that runs faster in one Glade (<see cref="HurryBuildings"/>), and the Relic out of it that stops time somewhere (<see cref="StopTime"/>).</summary>
public sealed partial class Match
{
    private readonly List<StoppedTime> _stoppedTimes = [];

    internal IReadOnlyList<StoppedTime> StoppedTimes => _stoppedTimes;

    /// <summary>How many times as fast <paramref name="building"/> works for standing in a Glade where time runs faster and its Side has settled in that; 1 anywhere else.</summary>
    private float HurryFactorOf(BuildingState building)
    {
        foreach (GladeState glade in _glades)
        {
            if (glade is { Danger: GladeDanger.Forbidden, IsOver: false, Answers.Count: > 0 } && HurryIn(glade, building.Side) is int perMille && StandsIn(building, glade))
            {
                return perMille / 1000f;
            }
        }

        return 1f;
    }

    private int? HurryIn(GladeState glade, SideId side)
    {
        foreach (GladeAnswer answer in glade.Answers)
        {
            foreach (EventEffect effect in answer.Side == side ? ContentOf(glade).Find(answer.Choice)!.Effects : [])
            {
                if (effect is HurryBuildings hurry)
                {
                    return hurry.PerMille;
                }
            }
        }

        return null;
    }

    private bool StandsIn(BuildingState building, GladeState glade) => glade.Screen.IsInsideAt(building.Position) && !IsCamp(building.Definition);

    void IEventHost.RetireCrews(ContestResult result)
    {
        foreach (SideId side in result.Winners.ToArray())
        {
            if (result.Glade is not GladeState glade)
            {
                return;
            }

            List<UnitState> old = [.. _buildings.Where(building => building.Side == side && StandsIn(building, glade)).SelectMany(building => UnitsInsideOf(building.Id)).Where(unit => unit.IsAlive && unit.IsOfCrew)];
            if (old.Count > 0)
            {
                TakeOut(old);
                TellEverybody(ForbiddenNewsKind.CrewRetired, side, glade, amount: old.Count);
            }
        }
    }

    /// <summary>The nearest open Glade to <paramref name="from"/> whose clock runs and to which <paramref name="side"/> knows a way in; null when there is none.</summary>
    private GladeState? RunningDanger(SideId side, Vector3 from) => _glades
        .Where(glade => glade is { IsOpen: true, IsOver: false, ClockEndsAt: not null } && KnowsOpen(side, glade))
        .OrderBy(glade => SimMath.DistanceSquared(glade.Position, from)).ThenBy(glade => glade.Id.Value).FirstOrDefault();

    bool IEventHost.HasRunningDanger(SideId side) => RunningDanger(side, default) != null;

    void IEventHost.EndDanger(ContestResult result)
    {
        SideId side = result.Winners.FirstOrDefault(SideId.Neutral);
        if (side == SideId.Neutral || RunningDanger(side, result.Glade?.Position ?? default) is not GladeState danger)
        {
            return;
        }

        danger.ClockEndsAt = null;
        danger.HasClockRun = true;
        TellEverybody(ForbiddenNewsKind.DangerEnded, side, danger, thing: danger.Content);
        if (AnswerHeldToClock(danger))
        {
            return;
        }

        danger.Beats.Clear();
        LetGo(danger);
        foreach (UnitState creature in CreaturesOf(danger).ToArray())
        {
            TakeOffMap(creature);
        }

        if (!ContentOf(danger).Choices.Any(choice => CanStillChoose(danger, choice.Id)))
        {
            EndGlade(danger);
        }

        DropGoneChoices(danger);
    }

    bool IEventHost.HasFreePatent() => _auctionHouse is AuctionHouse house && PatentRules!.Catalogue.Any(card => IsFree(house, card));

    void IEventHost.GiveFreePatent(ContestResult result)
    {
        if (result.Winners.Any() && _auctionHouse is AuctionHouse house && DrawPatent(house) is DefinitionId patent)
        {
            GivePatent(patent, result.Winners.First());
        }
    }

    private OrderOutcome SubmitUseRelic(SideId issuer, MatchOrder order, OrderTag tag)
    {
        int index = _burdens.FindIndex(burden => burden.Id == order.Target);
        OrderRejection rejection = index < 0 || WorkingRelicOf(issuer)?.Id != order.Target ? OrderRejection.InvalidOrder
            : _tick < _burdens[index].ReadyAt ? OrderRejection.StillResting
            : UseRelic(issuer, index, order);
        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private OrderRejection UseRelic(SideId side, int index, MatchOrder order)
    {
        GladeBurden burden = _burdens[index];
        RelicRecord relic = RelicOf(burden)!;
        if (relic.PowerOf<StopTime>() is StopTime stop)
        {
            StopTimeAt(order.Point, stop);
            HoldUpHq(side, stop.Seconds);
            _burdens[index] = burden with { ReadyAt = _tick + CycleTicks };
            _tickEvents.Add(new ForbiddenNews(_tick, side, order.Point, ForbiddenNewsKind.TimeStopped, SideId.Neutral, burden.Kind, stop.Seconds));
            return OrderRejection.None;
        }

        if (relic.PowerOf<PlayOnGood>() is PlayOnGood play && order.Definition is DefinitionId good && _market?.Trades(good) == true)
        {
            PutInPlay(play.Card, new CardTarget(Good: good));
            HoldUpHq(side, (int)play.Card.Seconds);
            _burdens[index] = burden with { ReadyAt = _tick + TicksOf(play.EverySeconds) };
            TellEverybody(ForbiddenNewsKind.PriceFrozen, side, null, thing: good, amount: (int)play.Card.Seconds);
            return OrderRejection.None;
        }

        return OrderRejection.InvalidOrder;
    }

    private void HoldUpHq(SideId side, int seconds)
    {
        if (_buildings.Find(building => building.Side == side && IsHq(building)) is BuildingState hq)
        {
            HoldUp(hq.Id, _tick + TicksOf(seconds));
        }
    }

    private void StopTimeAt(Vector3 place, StopTime stop)
    {
        StoppedTime stopped = new(place, stop.Cells * BuildGrid.CellSize, _tick + TicksOf(stop.Seconds));
        _stoppedTimes.Add(stopped);
        foreach (BuildingState building in _buildings.Where(building => building.Side != SideId.Neutral && DistanceToEdge(building, place) <= stopped.Radius).ToArray())
        {
            HoldUp(building.Id, stopped.Until);
        }

        foreach (GladeState glade in _glades.Where(glade => glade.ClockEndsAt != null && SimMath.DistanceSquared(glade.Position, place) <= stopped.Radius * stopped.Radius))
        {
            glade.ClockEndsAt += TicksOf(stop.Seconds);
        }

        HoldThoseIn(stopped);
    }

    private void TickStoppedTimes()
    {
        if (_stoppedTimes.Count > 0 && _tick % RelicBeat == 0)
        {
            _stoppedTimes.RemoveAll(stopped => stopped.Until <= _tick);
            _stoppedTimes.ForEach(HoldThoseIn);
        }
    }

    /// <summary>Whoever is there, or walks in, stands still until it is over.</summary>
    private void HoldThoseIn(StoppedTime stopped)
    {
        foreach (UnitState unit in _units)
        {
            if (unit.CanBeHit && SimMath.DistanceSquared(unit.Position, stopped.Position) <= stopped.Radius * stopped.Radius)
            {
                unit.Conditions.Give(new UnitCondition(UnitConditionKind.Stunned, TickRate.SecondsOf((int)(stopped.Until - _tick))), unit.Side);
            }
        }
    }

    /// <summary>True for a Unit or building in a place where time stands still.</summary>
    private bool IsStopped(EntityId target)
    {
        foreach (StoppedTime stopped in _stoppedTimes)
        {
            if (stopped.Until > _tick && (_unitsById.TryGetValue(target, out UnitState? unit) ? SimMath.DistanceSquared(unit.Position, stopped.Position) <= stopped.Radius * stopped.Radius
                : _buildingsById.TryGetValue(target, out BuildingState? building) && DistanceToEdge(building, stopped.Position) <= stopped.Radius))
            {
                return true;
            }
        }

        return false;
    }
}
