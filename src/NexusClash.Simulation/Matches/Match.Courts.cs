using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What Sides say to neutral peoples, and what those remember of what Sides did. Every offence is noted in the one place where it happens, and only while a people that hears complaints (<see cref="Court"/>) lives on the Map.
/// </summary>
public sealed partial class Match
{
    int IPeopleHost.Cycle => WeatherCycle;

    bool IPeopleHost.AreRivals(SideId one, SideId other) => AreRivals(one, other);

    EntityId IPeopleHost.NewId() => AllocateId();

    bool IPeopleHost.HasGoods(SideId side, DefinitionId good, int amount) => Goods.Available(side, GoodsContext.SideWide, good) >= amount;

    int IPeopleHost.Collect(SideId from, SideId to, DefinitionId good, int amount)
    {
        int paid = SimMath.Min(amount, Goods.Available(from, GoodsContext.SideWide, good));
        if (paid > 0)
        {
            Goods.TryCharge(from, GoodsContext.SideWide, good, paid);
            Goods.Deposit(to, GoodsContext.SideWide, good, paid);
        }

        return paid;
    }

    void IPeopleHost.GiveRenown(SideId side, int renown) => AddRenown(side, renown);

    void IPeopleHost.Tell(PeopleState people, SideId side, PeopleNews news) => _tickEvents.Add(new PeopleTurned(_tick, side, PlaceOf(people), people.Event, news));

    void IPeopleHost.TakeOffence(PeopleState people, SideId side, PeopleWish wish)
    {
        // What is left of this cycle doesn't count.
        PeoplesRecord rules = PeopleRules!;
        BearGrudge(rules, people, side, LikingReason.Insult, WeatherCycle + 1 + rules.GrudgeCycles, System.Array.IndexOf([.. people.Record.Wishes], wish));
    }

    void IEventHost.NoteOffence(SideId side, OffenceKind offence) => NoteOffence(offence, side, SideId.Neutral);

    private bool AreRivals(SideId one, SideId other) => _sides.Contains(one) && _sides.Contains(other) && !AreAllies(one, other) && !IsOutOfPlay(one) && !IsOutOfPlay(other);

    private OrderRejection ChooseAtPeople(PeopleState people, SideId side, int answer, System.Numerics.Vector3 point)
    {
        if (people.Gift<StandBetween>() is StandBetween stand)
        {
            return StandUp(people, stand, side, point);
        }

        if (people.Record.WishOf<FillHouse>() is FillHouse house)
        {
            return Invite(people, house, side, point);
        }

        if (people.Court is not Court court)
        {
            return OrderRejection.NotAChoiceThere;
        }

        OrderRejection rejection = court.MayAnswer(this, people, side, answer);
        if (rejection == OrderRejection.None)
        {
            court.Answer(this, people, side, answer);
        }

        return rejection;
    }

    /// <summary>Remembers what <paramref name="by"/> really did, where a people lives that hears complaints.</summary>
    /// <param name="against">Whom it cost something; <see cref="SideId.Neutral"/> for everybody.</param>
    /// <param name="cost">What it cost, where that was Goods.</param>
    private void NoteOffence(OffenceKind kind, SideId by, SideId against, GoodAmount? cost = null)
    {
        if (_peoples.Count == 0 || by == SideId.Neutral || (kind == OffenceKind.Robbed && (against == SideId.Neutral || AreAllies(by, against))))
        {
            return;
        }

        foreach (PeopleState people in _peoples)
        {
            people.Court?.Remember(new Offence(kind, by, against, cost?.Good ?? default, cost?.Amount ?? 0, WeatherCycle));
        }
    }

    private void TickCourts()
    {
        if (_tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        foreach (PeopleState people in _peoples)
        {
            people.Court?.Collect(this);
        }
    }
}
