using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Business;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Contests.Company;
using NexusClash.Simulation.Events.Contests.Egg;
using NexusClash.Simulation.Events.Contests.Heir;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>
/// What a Bot does at Map events in a mode without a Market. It goes by the kind of contest, by its numbers and by how it stands on its screen, never by which event it is, and only where the prize beats the Goods and the time of
/// its people. There are few things to do at any of them: bring something, stand somewhere, fetch something or say something.
/// </summary>
internal sealed partial class FieldEventDirector(MatchRandom random)
{
    private readonly Delays<(EntityId Event, int What)> _delays = new(random);

    /// <summary>What it made up its mind about for the length of an event.</summary>
    private readonly Dictionary<(EntityId Event, int What), int> _picks = [];

    /// <summary>How much of a Good it wants to bring in all to an event it gave its word to or found worth it.</summary>
    private readonly Dictionary<(EntityId Event, DefinitionId Good), int> _loads = [];

    /// <summary>Those it holds at a place itself, as the event has no spot for them.</summary>
    private readonly List<EntityId> _held = [];
    private EntityId _heldFor;

    /// <summary>What it asks <see cref="_delays"/> and <see cref="_picks"/> about.</summary>
    private const int Heeds = 0;
    private const int Betrays = 1;
    private const int Trusts = 2;
    private const int Clue = 3;

    /// <summary>Lets those go that it holds for an event that is over, or while a Storm is near that is not what they are there for.</summary>
    public void Watch(FieldDesk desk)
    {
        _held.RemoveAll(unit => desk.Unit(unit) is not { IsAlive: true });
        if (_heldFor.IsNone)
        {
            return;
        }

        bool isOn = false;
        foreach (MapEventView now in EventsOf(desk))
        {
            isOn |= now.Id == _heldFor && now.Contest is FieldView view && Holds(desk, now, view);
        }

        if (!isOn)
        {
            LetGo(desk);
        }
    }

    public void Tick(FieldDesk desk, BotCombatDirector combat)
    {
        foreach (MapEventView now in EventsOf(desk))
        {
            if (now.Contest is FieldView view && _delays.IsDue((now.Id, Heeds), desk.Seconds, desk.Daring.LeastSeconds, desk.Daring.MostSeconds, desk.Daring.HeedPerMille))
            {
                Answer(new Call(desk, desk.Mode.Events!.Get(now.Event), now, view, NearestGround(desk, now)), combat);
            }

            if (desk.HasActed)
            {
                return;
            }
        }
    }

    private static List<MapEventView> EventsOf(FieldDesk desk)
    {
        List<MapEventView> events = [];
        if (desk.Events?.Current is { Contest: not null } current)
        {
            events.Add(current);
        }

        if (desk.Events?.LeftOpen is { Contest: not null } left)
        {
            events.Add(left);
        }

        return events;
    }

    private void Answer(Call call, BotCombatDirector combat)
    {
        switch (call.Record.Contest)
        {
            case EscortWagons wagons:
                Escort(call, wagons);
                break;
            case TurnKeys keys:
                Turn(call, keys);
                break;
            case DriveHulk hulk:
                Drive(call, hulk);
                break;
            case MendDam dam:
                Mend(call, dam);
                break;
            case EatRoads eater:
                Drum(call, eater);
                break;
            case HoldKeep keep:
                Hold(call, keep, combat);
                break;
            case LastInRing ring:
                Fight(call, ring, combat);
                break;
            case TakeInPeople people:
                Shelter(call, people);
                break;
            case FeedMachine machine:
                Learn(call, machine);
                break;
            case HoldFair fair:
                Trade(call, fair);
                break;
            case TendWalker walker:
                Tend(call, walker);
                break;
            case TurnHerd herd:
                Herd(call, herd);
                break;
            case CutSeam seam:
                Cut(call, seam);
                break;
            case LieInCrater egg:
                Haul(call, egg);
                break;
            case LureChild child:
                Lure(call, child);
                break;
            case VisitOwners visit:
                Apologize(call, visit);
                break;
            case BuyBack back:
                Bring(call, back.Price.Good, SimMath.Max(0, call.View.Parts[0].Most - call.Own.Score), back.PerTrip, call.Worth);
                break;
            case AskSupport asks:
                Support(call, asks);
                break;
            case SellTitles titles:
                Bring(call, titles.Price.Good, titles.Price.Amount * (titles.Most - call.Own.Score), titles.Price.Amount, call.Worth);
                break;
            case OfferPlots:
                Sign(call);
                break;
            case SellPlots or SellWorkshops:
                Buy(call);
                break;
            case TakeHome or LeaveTable:
                Fetch(call);
                break;
            default:
                // Nothing to do there but to watch, or nothing it knows how to do.
                break;
        }
    }

    // --- What there is to do at any of them ----------------------------------------------------

    /// <summary>
    /// Brings <paramref name="amount"/> more of <paramref name="good"/> when it can spare that and it <paramref name="gain"/>s more than it costs. Whoever brings goes on until the event has enough or it brought what it set out to
    /// bring, so that nobody empties the stores for one event.
    /// </summary>
    private bool Bring(Call call, DefinitionId good, int amount, int perTrip, double gain, bool isPromised = false)
    {
        FieldDesk desk = call.Desk;
        List<EntityId> bringers = desk.UnitsBringing(call.Now.Id, good);
        if (amount <= 0 || desk.IsStormNear)
        {
            desk.SendHome(bringers);
            return false;
        }

        int trips = (amount + perTrip - 1) / perTrip;
        int hands = SimMath.Min(trips, SimMath.Max(1, call.Record.RoughWorkers));
        bool goes = isPromised || _loads.ContainsKey((call.Now.Id, good));
        if (bringers.Count >= hands || desk.StockOf(good) < SimMath.Min(perTrip, amount))
        {
            return false;
        }

        double time = call.Way * 2d * trips;
        if (!goes && (!desk.CanSpare(new GoodAmount(good, amount)) || call.Now.SecondsLeft < call.Way * 2d || time / hands > call.Now.SecondsLeft || !desk.Pays(gain, desk.WorthOf(new GoodAmount(good, amount)) + desk.LabourOf(1, time))))
        {
            return false;
        }

        List<EntityId> able = desk.PickHands(hands - bringers.Count, desk.Home);
        if (able.Count == 0 || !desk.Does(MatchOrder.DeliverToEvent(desk.Side, able, call.Now.Id, good)))
        {
            return false;
        }

        _loads[(call.Now.Id, good)] = amount;
        return true;
    }

    /// <summary>
    /// <paramref name="amount"/> while all it brought to outdo others, <paramref name="brought"/> and that, is still worth the <paramref name="gain"/>; 0 once they made it too dear. Two that outbid each other would else
    /// empty their stores.
    /// </summary>
    private static int UpTo(Call call, DefinitionId good, int amount, int brought, double gain) =>
        call.Desk.Pays(gain, call.Desk.WorthOf(new GoodAmount(good, SimMath.Max(0, brought) + amount))) ? amount : 0;

    /// <summary>Has <paramref name="count"/> Workers stand at <paramref name="spot"/> for <paramref name="time"/> seconds when that <paramref name="gain"/>s more than it costs, all of them or nobody.</summary>
    private static bool Stand(Call call, int spot, Vector3 place, int count, double gain, double time, bool isAllOrNone = true)
    {
        FieldDesk desk = call.Desk;
        int there = desk.HandsAt(call.Now.Id, spot);
        if (there >= count || desk.IsStormNear || call.Now.SecondsLeft < call.Way || (isAllOrNone && there + desk.FreeHands < count) || !desk.Pays(gain, there > 0 ? 0d : desk.LabourOf(count, time + (call.Way * 2d))))
        {
            return false;
        }

        List<EntityId> able = desk.PickHands(count - there, place);
        return able.Count > 0 && desk.Does(MatchOrder.AttendEvent(desk.Side, able, call.Now.Id, spot));
    }

    /// <summary>Sends <paramref name="units"/> to <paramref name="place"/> and keeps them from all other work until the event has no use for them.</summary>
    private void Post(Call call, List<EntityId> units, Vector3 place, bool fights)
    {
        FieldDesk desk = call.Desk;
        if (units.Count > 0 && desk.Does(MatchOrder.GroupMove(fights ? MatchOrderKind.AttackMove : MatchOrderKind.Move, desk.Side, [.. units], place, 0.8f, 0.5f)))
        {
            _heldFor = call.Now.Id;
            foreach (EntityId unit in units)
            {
                if (!_held.Contains(unit))
                {
                    _held.Add(unit);
                }
            }

            desk.Keep(units);
        }
    }

    private void LetGo(FieldDesk desk)
    {
        desk.SendHome(_held);
        foreach (EntityId unit in _held)
        {
            desk.LetGo(unit);
        }

        _held.Clear();
        _heldFor = EntityId.None;
    }

    private static void Leave(Call call) => call.Desk.SendHome(call.Desk.UnitsAt(call.Now.Id));

    private static bool Say(Call call, int choice, Vector3 point = default) => call.Desk.Does(MatchOrder.ChooseAtEvent(call.Desk.Side, call.Now.Id, choice, point));

    /// <summary>Whether it does <paramref name="what"/> at this event, which it draws once.</summary>
    private bool Dares(Call call, int what, int perMille)
    {
        if (!_picks.TryGetValue((call.Now.Id, what), out int pick))
        {
            pick = random.Next(0, 1000);
            _picks[(call.Now.Id, what)] = pick;
        }

        return pick < perMille;
    }

    private static Vector3 NearestGround(FieldDesk desk, MapEventView now)
    {
        Vector3 nearest = desk.Home;
        double least = double.PositiveInfinity;
        foreach (int index in now.Grounds)
        {
            EventGroundView ground = desk.Events!.Grounds[index];
            if (desk.MetersTo(ground.Position) is double meters && meters < least)
            {
                (nearest, least) = (ground.Position, meters);
            }
        }

        return nearest;
    }

    /// <summary>One open event as the Bot looks at it.</summary>
    private sealed record Call(FieldDesk Desk, MapEventRecord Record, MapEventView Now, FieldView View, Vector3 Ground)
    {
        private double Nerve => Desk.Daring.NervePerMille / 1000d;

        /// <summary>How long a Worker walks there, in seconds.</summary>
        public double Way => Desk.WayTo(Ground);

        /// <summary>What it takes winning it to be worth when nothing says it better.</summary>
        public double Worth => Record.RoughWorth * Nerve;

        public double Renown(double renown) => renown * Desk.RenownWorth * Desk.Daring.RenownPerMille / 1000d * Nerve;

        public double Prize(GoodAmounts goods, double times = 1d)
        {
            double worth = 0d;
            foreach (GoodAmount amount in goods)
            {
                worth += Desk.WorthOf(amount);
            }

            return worth * times * Nerve;
        }

        /// <summary>How its own Side stands there.</summary>
        public FieldSide Own
        {
            get
            {
                foreach (FieldSide side in View.Sides)
                {
                    if (side.Side == Desk.Side)
                    {
                        return side;
                    }
                }

                return new FieldSide(Desk.Side);
            }
        }

        /// <summary>The most any rival has there.</summary>
        public int BestRival(bool said = false)
        {
            int most = 0;
            foreach (FieldSide side in View.Sides)
            {
                most = Desk.IsFriend(side.Side) ? most : SimMath.Max(most, said ? side.Said : side.Score);
            }

            return most;
        }

        public bool IsOurs(FieldPart part) => part.Side is SideId side && Desk.IsFriend(side);
    }
}
