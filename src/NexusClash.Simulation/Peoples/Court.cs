using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Simulation.Peoples;

/// <summary>What a Side did that somebody may complain of. Sent, saved and part of an Order: append only.</summary>
public enum DeedKind
{
    /// <summary>It took Goods from a Cart or a building.</summary>
    Robbed = 0,

    /// <summary>It promised something at a Map event and didn't do it.</summary>
    BrokePromise = 1,

    /// <summary>It jammed the machine of a Map event.</summary>
    JammedMachine = 2,

    /// <summary>It attacked a neutral people.</summary>
    AttackedPeople = 3,
}

/// <summary>Something that <paramref name="By"/> really did in Weather cycle <paramref name="Cycle"/>.</summary>
/// <param name="Against">Whom it cost something; <see cref="SideId.Neutral"/> for something that was done to everybody.</param>
/// <param name="Good">What it cost, and how many of it.</param>
public readonly record struct Deed(DeedKind Kind, SideId By, SideId Against, DefinitionId Good, int Amount, int Cycle);

/// <summary>A complaint that waits for its verdict. What it is about really happened: with others the court doesn't bother.</summary>
/// <param name="Id">What the answers about it name (<see cref="CourtAnswer"/>).</param>
/// <param name="Cycle">The Weather cycle in which <paramref name="By"/> complained.</param>
public readonly record struct CourtCase(EntityId Id, SideId By, Deed Deed, int Cycle);

/// <summary>What <paramref name="From"/> still has to pay after a verdict. It goes from its stores to those of <paramref name="To"/> as soon as it has any.</summary>
public readonly record struct CourtDebt(SideId From, SideId To, DefinitionId Good, int Amount);

/// <summary>What a Side says to a people that hears complaints, as the number an Order carries (<see cref="MatchOrder.ChooseAtEvent"/>).</summary>
public static class CourtAnswer
{
    private const int Complains = 0;
    private const int Settles = 1;
    private const int Withdraws = 2;
    private const int Acts = 3;
    private const int Kinds = 16;

    /// <summary>"<paramref name="accused"/> did that to me." If it didn't, whoever says so pays.</summary>
    public static int Complain(SideId accused, DeedKind kind) => (((((int)accused) * Kinds) + (int)kind) * Acts) + Complains;

    /// <summary>The accused pays what the deed cost, once and at once, and there is no verdict.</summary>
    public static int Settle(EntityId complaint) => (complaint.Value * Acts) + Settles;

    /// <summary>Whoever complained takes it back.</summary>
    public static int Withdraw(EntityId complaint) => (complaint.Value * Acts) + Withdraws;

    internal static (SideId Accused, DeedKind Kind)? ComplaintIn(int answer) =>
        answer >= 0 && answer % Acts == Complains ? ((SideId)(answer / Acts / Kinds), (DeedKind)(answer / Acts % Kinds)) : null;

    internal static EntityId? SettledIn(int answer) => answer >= 0 && answer % Acts == Settles ? new EntityId(answer / Acts) : null;

    internal static EntityId? WithdrawnIn(int answer) => answer >= 0 && answer % Acts == Withdraws ? new EntityId(answer / Acts) : null;
}

/// <summary>
/// A people that hears complaints (<see cref="BringCase"/>): it remembers for some cycles what every Side really did, takes one complaint for each load of what it asks for, and speaks late and rightly.
/// </summary>
internal sealed class Court(BringCase rules)
{
    /// <summary>What was done lately and nobody complained of yet, the oldest first.</summary>
    public List<Deed> Deeds { get; } = [];

    /// <summary>The oldest first.</summary>
    public List<CourtCase> Cases { get; } = [];

    public List<CourtDebt> Debts { get; } = [];

    /// <summary>Remembers it. What the same Side took from the same one in a cycle is one deed.</summary>
    public void Remember(Deed deed)
    {
        deed = deed.Amount > 0 ? deed : deed with { Good = rules.Good, Amount = rules.Damage };
        int index = deed.Kind == DeedKind.Robbed ? Deeds.FindIndex(each => each with { Amount = deed.Amount } == deed) : -1;
        if (index < 0)
        {
            Deeds.Add(deed);
            return;
        }

        Deeds[index] = deed with { Amount = deed.Amount + Deeds[index].Amount };
    }

    /// <summary>What <paramref name="side"/> could complain of now.</summary>
    public IEnumerable<Deed> OpenTo(IPeopleHost host, SideId side) => Deeds.Where(deed => (deed.Against == side || deed.Against == SideId.Neutral) && host.AreRivals(side, deed.By));

    public OrderRejection MayAnswer(IPeopleHost host, PeopleState people, SideId side, int answer)
    {
        if (CourtAnswer.ComplaintIn(answer) is (SideId accused, _))
        {
            return !host.AreRivals(side, accused) ? OrderRejection.NotAChoiceThere
                : people.Of(side).AngryUntil > 0 ? OrderRejection.PeopleAreAngry
                : !people.IsServedNow(side) ? OrderRejection.PeopleWantGoodsFirst
                : Cases.Exists(each => each.By == side && each.Cycle == host.Cycle) ? OrderRejection.PeopleHeardYou
                : OrderRejection.None;
        }

        if (CourtAnswer.SettledIn(answer) is EntityId settled && Cases.FindIndex(each => each.Id == settled && each.Deed.By == side) is int own and >= 0)
        {
            return host.HasGoods(side, Cases[own].Deed.Good, Cases[own].Deed.Amount) ? OrderRejection.None : OrderRejection.NotEnoughGoods;
        }

        return CourtAnswer.WithdrawnIn(answer) is EntityId withdrawn && Cases.Exists(each => each.Id == withdrawn && each.By == side) ? OrderRejection.None : OrderRejection.NotAChoiceThere;
    }

    /// <summary>Takes the answer, which it said yes to.</summary>
    public void Answer(IPeopleHost host, PeopleState people, SideId side, int answer)
    {
        if (CourtAnswer.ComplaintIn(answer) is (SideId accused, DeedKind kind))
        {
            Complain(host, people, side, accused, kind);
            return;
        }

        EntityId id = CourtAnswer.SettledIn(answer) ?? CourtAnswer.WithdrawnIn(answer)!.Value;
        CourtCase about = Cases.Find(each => each.Id == id);
        Cases.Remove(about);
        if (side == about.By)
        {
            host.Tell(people, about.Deed.By, PeopleNews.Withdrawn);
            return;
        }

        host.Collect(side, about.By, about.Deed.Good, about.Deed.Amount);
        host.Tell(people, about.By, PeopleNews.Settled);
    }

    private void Complain(IPeopleHost host, PeopleState people, SideId side, SideId accused, DeedKind kind)
    {
        Deed[] fitting = [.. OpenTo(host, side).Where(deed => deed.By == accused && deed.Kind == kind).OrderByDescending(deed => deed.Amount)];
        if (fitting.Length == 0)
        {
            // They have woken up for this.
            Debts.Add(new CourtDebt(side, accused, rules.Good, rules.Damage * rules.Times));
            host.TakeOffence(people, side, rules);
            return;
        }

        Deeds.Remove(fitting[0]);
        Cases.Add(new CourtCase(host.NewId(), side, fitting[0], host.Cycle));
        host.Tell(people, accused, PeopleNews.Accused);
    }

    /// <summary>How many cycles after the complaint <paramref name="side"/> hears the verdict.</summary>
    public int WaitOf(PeopleState people, SideId side) => people.Flag == side && people.Gift<HearSooner>() is HearSooner sooner ? sooner.Cycles : rules.Cycles;

    /// <summary>A cycle is over: verdicts are spoken, and what is long past is forgotten.</summary>
    public void EndCycle(IPeopleHost host, PeopleState people)
    {
        foreach (CourtCase each in Cases.ToArray())
        {
            if (!host.AreRivals(each.By, each.Deed.By))
            {
                Cases.Remove(each);
            }
            else if (host.Cycle >= each.Cycle + WaitOf(people, each.By))
            {
                Cases.Remove(each);
                Debts.Add(new CourtDebt(each.Deed.By, each.By, each.Deed.Good, each.Deed.Amount * rules.Times));
                host.GiveRenown(each.Deed.By, -rules.VerdictRenown);
                host.Tell(people, each.By, PeopleNews.CaseWon);
                host.Tell(people, each.Deed.By, PeopleNews.CaseLost);
            }
        }

        Deeds.RemoveAll(deed => host.Cycle >= deed.Cycle + rules.Remembers);
    }

    /// <summary>Whoever owes something pays what it has of it.</summary>
    public void Collect(IPeopleHost host)
    {
        for (int i = Debts.Count - 1; i >= 0; i--)
        {
            CourtDebt debt = Debts[i];
            int left = host.AreRivals(debt.From, debt.To) ? debt.Amount - host.Collect(debt.From, debt.To, debt.Good, debt.Amount) : 0;
            if (left == 0)
            {
                Debts.RemoveAt(i);
            }
            else
            {
                Debts[i] = debt with { Amount = left };
            }
        }
    }

    public void Walk(IStateWalker walker)
    {
        Match.WalkList<Deed>(walker, Deeds, deed => WalkDeed(walker, deed));
        Match.WalkList<CourtCase>(walker, Cases, each =>
        {
            (EntityId id, SideId by, Deed deed, int cycle) = each;
            walker.Walk(ref id);
            walker.Walk(ref by);
            deed = WalkDeed(walker, deed);
            walker.Walk(ref cycle);
            return new CourtCase(id, by, deed, cycle);
        });
        Match.WalkList<CourtDebt>(walker, Debts, debt =>
        {
            (SideId from, SideId to, DefinitionId good, int amount) = debt;
            walker.Walk(ref from);
            walker.Walk(ref to);
            walker.Walk(ref good);
            walker.Walk(ref amount);
            return new CourtDebt(from, to, good, amount);
        });
    }

    private static Deed WalkDeed(IStateWalker walker, Deed deed)
    {
        (DeedKind kind, SideId by, SideId against, DefinitionId good, int amount, int cycle) = deed;
        int what = (int)kind;
        walker.Walk(ref what);
        walker.Walk(ref by);
        walker.Walk(ref against);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref cycle);
        return new Deed((DeedKind)what, by, against, good, amount, cycle);
    }
}
