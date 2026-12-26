using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Survey parties: how Glades are answered in a mode that calls them one after the other. Everybody hears a while before which one it is and what its sign is, and loads a cart with one Good, bought at today's price. At the call one party of
/// each Side sets off. The first there opens it; then they choose in the order they came, each what its cart can pay, until as many have as the mode lets. What is left on a cart comes home.
/// </summary>
public sealed partial class Match
{
    /// <summary>What Survey party Worker <paramref name="unit"/> is; null when it is none.</summary>
    internal SurveyParty? SurveyOf(EntityId unit)
    {
        int index = _surveys.FindIndex(party => party.Unit == unit);
        return index < 0 ? null : _surveys[index];
    }

    /// <summary>The parties of <paramref name="glade"/> that are there, in the order they came.</summary>
    internal IEnumerable<SurveyParty> QueueAt(GladeState glade) => _surveys.Where(party => party.Glade == glade.Id && party.HasArrived).OrderBy(party => party.ArrivedAt).ThenBy(party => party.Side);

    internal IEnumerable<SurveyParty> PartiesTo(GladeState glade) => _surveys.Where(party => party.Glade == glade.Id);

    /// <summary>
    /// Works out when each Glade is called: one after the other, in an order from the Event seed, each at its usual time or the first after it at which nothing else is loud. Those of a matched set come in a row, all or none, as
    /// each may be nearer to one Side. It follows from the settings, so it is no state.
    /// </summary>
    private void PlanGladeCalls()
    {
        _glades.ForEach(glade => (glade.CallAt, glade.NoticeAt) = (null, null));
        if (GladeRules?.Survey is not GladeSurveyRecord rules || _glades.Count == 0)
        {
            return;
        }

        long quiet = TicksOf(rules.QuietSeconds);
        long notice = TicksOf(rules.NoticeSeconds);
        long last = Mode.Economy?.Buyouts is BuyoutRecord buyouts ? TicksOf(buyouts.ClosingBellSeconds - rules.ClearBeforeBellSeconds - rules.StaySeconds) : long.MaxValue / 2;
        long next = TicksOf(rules.FirstSeconds);
        List<(long From, long To)> loud = [.. LoudTimes(0, SimMath.Min(last, next + (_glades.Count * 2L * TicksOf(rules.EverySeconds))))];
        bool IsQuiet(long tick) => !loud.Exists(each => tick > each.From - quiet && tick < each.To + quiet);
        var random = MatchRandom.ForGlades(~Settings.EventSeed);
        int[][] sets = [.. _glades.Select((glade, index) => (Set: glade.Set ?? -1 - index, index)).GroupBy(each => each.Set).Select(set => set.Select(each => each.index).ToArray())];
        foreach (int set in Shuffled(sets.Length, random))
        {
            next = PlanCallsOf([.. Shuffled(sets[set].Length, random).Select(i => _glades[sets[set][i]])], next);
        }

        long PlanCallsOf(GladeState[] glades, long first)
        {
            long at = first;
            foreach (GladeState glade in glades)
            {
                if (CallTimeFrom(at) is not long callAt)
                {
                    glades.ToList().ForEach(each => (each.CallAt, each.NoticeAt) = (null, null));
                    return first;
                }

                (glade.CallAt, glade.NoticeAt) = (callAt, callAt - notice);
                at = callAt + TicksOf(rules.EverySeconds);
            }

            return at;
        }

        long? CallTimeFrom(long from)
        {
            long callAt = from;
            while (callAt <= last && callAt < from + TicksOf(LongestEventDelaySeconds) && !(IsQuiet(callAt) && IsQuiet(callAt - notice)))
            {
                callAt += TicksOf(1);
            }

            return callAt <= last ? callAt : null;
        }
    }

    private static int[] Shuffled(int count, MatchRandom random)
    {
        int[] order = [.. Enumerable.Range(0, count)];
        for (int i = order.Length - 1; i > 0; i--)
        {
            int other = random.Next(0, i + 1);
            (order[i], order[other]) = (order[other], order[i]);
        }

        return order;
    }

    private OrderOutcome SubmitSurvey(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        GladeState? glade = FindGlade(order.Target);
        if (rejection == OrderRejection.None)
        {
            rejection = GladeRules?.Survey is not GladeSurveyRecord rules || glade == null || units.Count != 1 || order.Definition is not DefinitionId good || !Definitions.HasGood(good) || order.Value < 1 || order.Value > rules.CartLoad ? OrderRejection.InvalidOrder
                : !CanWorkAtGlade(units[0]) ? OrderRejection.CannotWorkAtGlade
                : !IsCalled(glade) || glade.IsOver || _tick >= glade.CallAt + TicksOf(rules.StaySeconds) ? OrderRejection.NotCalled
                : _surveys.Exists(party => party.Side == issuer && party.Glade == glade.Id) ? OrderRejection.SurveySent
                : SendSurvey(units[0], glade, new GoodAmount(good, order.Value));
        }

        return rejection == OrderRejection.None ? new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1) : OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
    }

    private OrderRejection SendSurvey(UnitState unit, GladeState glade, GoodAmount load)
    {
        NavFootprint edge = GroundOf(glade);
        if (!TryFindInteractionPoint(unit, edge.Center, edge.Size, InteractionReachOf(unit), out _, out _))
        {
            return OrderRejection.DestinationUnreachable;
        }

        int missing = load.Amount - Goods.Available(unit.Side, GoodsContext.SideWide, load.Good);
        if (missing > 0)
        {
            OrderRejection rejection = _market is not Market market || !market.Trades(load.Good) ? OrderRejection.NotEnoughGoods : Buy(unit.Side, market, load.Good, missing, isByHand: true);
            if (rejection != OrderRejection.None)
            {
                return rejection;
            }
        }

        NoteUsed(unit.Side, load.Good);
        TryTakeInHand(unit.Side, GoodsContext.SideWide, load);
        ClearOrders(unit);
        unit.Queue.Clear();
        _surveys.Add(new SurveyParty(unit.Id, unit.Side, glade.Id, load.Good, load.Amount, SurveyParty.UnderWay, 0, TakeSurveyWay(unit.Side)));
        _surveys.Sort((a, b) => a.Side != b.Side ? a.Side.CompareTo(b.Side) : a.Unit.CompareTo(b.Unit));
        return OrderRejection.None;
    }

    /// <summary>One tick of the Worker of a Survey party: it waits at the building nearest the Glade until the call, then goes there.</summary>
    private void TickSurveyParty(UnitState unit)
    {
        if (_surveys.Count == 0 || SurveyOf(unit.Id) is not SurveyParty party || FindGlade(party.Glade) is not GladeState glade || party.HasArrived)
        {
            return;
        }

        if (_tick < glade.CallAt)
        {
            if (StoreNearest(unit.Side, glade) is BuildingState store)
            {
                StepTowards(unit, store.NavFootprint);
            }

            return;
        }

        bool? isThere = StepTowards(unit, GroundOf(glade));
        if (isThere == null)
        {
            GoHomeFromSurvey(unit);
        }
        else if (isThere == true)
        {
            SetSurvey(party with { ArrivedAt = _tick });
        }
    }

    private BuildingState? StoreNearest(SideId side, GladeState glade)
    {
        BuildingState? nearest = null;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsOperational && (nearest == null || DistanceToEdge(building, glade.Position) < DistanceToEdge(nearest, glade.Position)))
            {
                nearest = building;
            }
        }

        return nearest;
    }

    /// <summary>One tick of a called Glade: the first party opens it, whoever's turn it is chooses or lets it pass, and once nobody comes any more it is over.</summary>
    private void TickSurveyOf(GladeState glade)
    {
        if (GladeRules!.Survey is not GladeSurveyRecord rules || glade.NoticeAt is not long notice || glade.CallAt is not long callAt || _tick < notice || glade.IsOver)
        {
            return;
        }

        if (_tick == notice)
        {
            _tickEvents.Add(new GladeCalled(_tick, SideId.Neutral, glade.Position, glade.Id));
        }

        bool isLate = _tick >= callAt + TicksOf(rules.StaySeconds);
        foreach (SurveyParty late in isLate ? _surveys.FindAll(party => party.Glade == glade.Id && !party.HasArrived) : [])
        {
            GoHomeFromSurvey(_unitsById[late.Unit]);
        }

        if (QueueAt(glade).Select(party => (SurveyParty?)party).FirstOrDefault() is not SurveyParty first)
        {
            if (isLate)
            {
                if (glade.Answers.Count == 0 && ContentOf(glade).Clock is GladeClockRecord clock)
                {
                    ApplyInGlade(glade, clock.AtEnd, winner: null);
                }

                EndGlade(glade);
            }

            return;
        }

        if (!glade.IsOpen)
        {
            glade.SurveyWork++;
            if (glade.SurveyWork >= TicksOf(rules.OpenSeconds))
            {
                OpenForSurvey(glade, first);
            }

            return;
        }

        if (first.TurnEndsAt == 0 && ContentOf(glade).Choices.Any(choice => CheckChoice(glade, choice, first.Side) == OrderRejection.None && CanPayFromCart(first, choice)))
        {
            SetSurvey(first with { TurnEndsAt = _tick + TicksOf(rules.TurnSeconds) });
        }
        else if (_tick >= first.TurnEndsAt)
        {
            // Nothing its cart pays for, or too long a thought.
            GoHomeFromSurvey(_unitsById[first.Unit]);
        }
    }

    /// <summary>The party of <paramref name="first"/> opens the gate, or a lane where it stands, and everybody hears what was inside.</summary>
    private void OpenForSurvey(GladeState glade, SurveyParty first)
    {
        if (glade.Gate.Count > 0)
        {
            OpenGateOf(glade);
        }
        else
        {
            LaneFrom(glade.Screen, _unitsById[first.Unit].Position, width: 3).ForEach(cell => ((IGladeHost)this).Clear(glade, cell));
        }

        PushCover(_glades.IndexOf(glade));
        OpenGlade(glade, first.Side);
        foreach (SideId side in _sides)
        {
            glade.NoteSeen(side);
            bool[] known = glade.KnownCuts[(int)side] ??= new bool[glade.Screen.Count];
            glade.Cuts.ForEach(cell => known[cell] = true);
        }
    }

    /// <summary>True when the cart of <paramref name="party"/> holds all that <paramref name="choice"/> costs.</summary>
    internal bool CanPayFromCart(SurveyParty party, GladeChoiceRecord choice) => PriceOf(choice).All(price => price.Good == party.Good && price.Amount <= party.Load);

    private OrderRejection ChooseForSurvey(SideId side, GladeState glade, DefinitionId? id)
    {
        if (glade.IsOver || !glade.IsOpen || QueueAt(glade).Select(party => (SurveyParty?)party).FirstOrDefault() is not SurveyParty first || first.Side != side)
        {
            return OrderRejection.NotYourTurn;
        }

        if (ContentOf(glade).Find(id) is not GladeChoiceRecord choice)
        {
            return OrderRejection.InvalidOrder;
        }

        OrderRejection rejection = CheckChoice(glade, choice, side);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (!CanPayFromCart(first, choice))
        {
            return OrderRejection.NotOnCart;
        }

        foreach (GoodAmount price in PriceOf(choice))
        {
            NoteUsedFromHand(price);
        }

        SetSurvey(first with { Load = first.Load - PriceOf(choice).Sum(price => price.Amount) });
        GoHomeFromSurvey(_unitsById[first.Unit]);
        AnswerGlade(glade, choice, side, partner: null);
        return OrderRejection.None;
    }

    private void SetSurvey(SurveyParty party) => _surveys[_surveys.FindIndex(each => each.Unit == party.Unit)] = party;

    /// <summary>Ends the Survey party of <paramref name="unit"/>, as it does something else from now on. What is on the cart is back in the Stockpile.</summary>
    private void DropSurvey(EntityId unit)
    {
        if (_surveys.Count > 0 && SurveyOf(unit) is SurveyParty party)
        {
            _surveys.Remove(party);
            if (party.Load > 0)
            {
                GiveBack(party.Side, new GoodAmount(party.Good, party.Load), _unitsById[unit].Position);
            }
        }
    }

    private void GoHomeFromSurvey(UnitState unit)
    {
        DropSurvey(unit.Id);
        unit.Mover.Stop(this);
        if (unit.Queue.Count == 0)
        {
            SendHome(unit);
        }
    }

    private void EndSurveyOf(GladeState glade)
    {
        foreach (SurveyParty party in _surveys.FindAll(party => party.Glade == glade.Id))
        {
            GoHomeFromSurvey(_unitsById[party.Unit]);
        }
    }
}
