using System;
using System.Collections.Generic;
using System.IO;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Offers;

/// <summary>What one thing on an offer is. Sent over LAN and kept in Replays and Keyframes: append only.</summary>
public enum OfferItemKind
{
    /// <summary>An amount of a Good each time, brought by Cart.</summary>
    Goods = 1,

    /// <summary>Places in a Shelter or HQ until the next Storm is over.</summary>
    Shelter = 2,

    /// <summary>The Choice named instead of a Good, which both answer a Glade with together: half the price and half of what it gives for each. The amount is the entity id of the Glade.</summary>
    SharedChoice = 3,

    /// <summary>Help at a Map event that nobody can answer alone: a promise everybody hears, and that costs Renown when it isn't kept. The amount is the entity id of the event.</summary>
    Help = 4,
}

/// <summary>Who bears it when Goods are lost on their way. Sent over LAN and kept in Replays and Keyframes: append only.</summary>
public enum OfferRisk
{
    /// <summary>What is lost counts as never sent: whoever owes it sends it again.</summary>
    Sender = 0,

    /// <summary>What is lost counts as delivered: whoever should have got it goes without.</summary>
    Receiver = 1,
}

/// <summary>One thing that one side of an offer gives.</summary>
/// <param name="Good">Which Good; null for anything else.</param>
/// <param name="Amount">How many of the Good each time, or how many places.</param>
public readonly record struct OfferItem(OfferItemKind Kind, DefinitionId? Good, int Amount)
{
    public static OfferItem Of(DefinitionId good, int amount) => new(OfferItemKind.Goods, good, amount);

    public static OfferItem Places(int amount) => new(OfferItemKind.Shelter, null, amount);

    public static OfferItem Share(DefinitionId choice, EntityId glade) => new(OfferItemKind.SharedChoice, choice, glade.Value);

    public static OfferItem HelpAt(EntityId mapEvent) => new(OfferItemKind.Help, null, mapEvent.Value);
}

/// <summary>What an offer says: this for that, so many times, and who bears a loss on the way. Whoever reads it knows all there is to the deal.</summary>
/// <param name="To">Who may say yes or no to it.</param>
/// <param name="Gives">What the one who makes it gives each time.</param>
/// <param name="Asks">What that one asks for each time.</param>
public sealed record OfferTerms(SideId To, ValueList<OfferItem> Gives, ValueList<OfferItem> Asks, int Times = 1, OfferRisk Risk = OfferRisk.Sender)
{
    /// <summary>In what an offer keeps of its risk, the bit of a promise.</summary>
    private const int PromiseBit = 16;

    /// <summary>
    /// True when whoever makes it promises what it gives before the next Storm breaks, and gets part of what it asks for at once (<see cref="PromiseGoods"/>).
    /// </summary>
    public bool IsPromise { get; init; }

    /// <summary>In what an offer keeps of its risk, where the Side of its port begins, counted from 1.</summary>
    private const int PortShift = 8;

    /// <summary>At whose free port the two meet for Goods for Goods, where both drive; null to meet where they usually would.</summary>
    public SideId? Port { get; init; }

    /// <summary>The most things on one side of an offer that anybody reads from the wire or a file.</summary>
    private const int MostItems = 8;

    /// <summary>What of <paramref name="items"/> is a Good; null when none is.</summary>
    public static GoodAmount? GoodOf(ValueList<OfferItem> items)
    {
        foreach (OfferItem item in items)
        {
            if (item is { Kind: OfferItemKind.Goods, Good: DefinitionId good })
            {
                return new GoodAmount(good, item.Amount);
            }
        }

        return null;
    }

    /// <summary>
    /// Whose Carts drive for these terms from <paramref name="from"/>; null for terms without Goods, and when they take a Market Post and neither has one. Whoever
    /// has the Market Post waits there for the other; when both do, the one who made the offer drives. A gift is brought by whoever gives it.
    /// </summary>
    /// <param name="hasPost">Whether a Side has a Market Post that is open.</param>
    public SideId? DriverFrom(SideId from, Func<SideId, bool> hasPost) => (GoodOf(Gives) != null, GoodOf(Asks) != null) switch
    {
        (true, true) => hasPost(To) ? from : hasPost(from) ? To : null,
        (true, false) => from,
        (false, true) => To,
        _ => null,
    };

    /// <summary>How many places in a Shelter are among <paramref name="items"/>.</summary>
    public static int PlacesIn(ValueList<OfferItem> items)
    {
        int places = 0;
        foreach (OfferItem item in items)
        {
            places += item.Kind == OfferItemKind.Shelter ? item.Amount : 0;
        }

        return places;
    }

    /// <summary>The Choice to share, on whichever side of the offer it is; null when there is none.</summary>
    public (DefinitionId Choice, EntityId Glade)? SharedChoice
    {
        get
        {
            foreach (ValueList<OfferItem> items in new[] { Gives, Asks })
            {
                foreach (OfferItem item in items)
                {
                    if (item is { Kind: OfferItemKind.SharedChoice, Good: DefinitionId choice })
                    {
                        return (choice, new EntityId(item.Amount));
                    }
                }
            }

            return null;
        }
    }

    /// <summary>The event at which the one who gives <paramref name="items"/> promises to help; null when it doesn't.</summary>
    public static EntityId? HelpIn(ValueList<OfferItem> items)
    {
        foreach (OfferItem item in items)
        {
            if (item.Kind == OfferItemKind.Help)
            {
                return new EntityId(item.Amount);
            }
        }

        return null;
    }

    /// <summary>One form for the state of a match, the wire and Replays.</summary>
    internal static OfferTerms Walk(IStateWalker walker, OfferTerms? terms)
    {
        int to = (int)(terms?.To ?? default);
        int times = terms?.Times ?? 0;
        int risk = (int)(terms?.Risk ?? default) | (terms is { IsPromise: true } ? PromiseBit : 0) | (terms?.Port is SideId port ? ((int)port + 1) << PortShift : 0);
        walker.Walk(ref to);
        ValueList<OfferItem> gives = Walk(walker, terms?.Gives ?? []);
        ValueList<OfferItem> asks = Walk(walker, terms?.Asks ?? []);
        walker.Walk(ref times);
        walker.Walk(ref risk);
        return !walker.IsReading ? terms! : new OfferTerms((SideId)to, gives, asks, times, (OfferRisk)(risk & ((1 << PortShift) - 1) & ~PromiseBit))
        {
            IsPromise = (risk & PromiseBit) != 0,
            Port = risk >> PortShift is not 0 and int host ? (SideId)(host - 1) : null,
        };
    }

    private static ValueList<OfferItem> Walk(IStateWalker walker, ValueList<OfferItem> items)
    {
        int count = items.Count;
        walker.Walk(ref count);
        if (count is < 0 or > MostItems)
        {
            throw new InvalidDataException($"An offer can't have {count} things on one side.");
        }

        List<OfferItem> walked = [];
        for (int i = 0; i < count; i++)
        {
            OfferItem item = walker.IsReading ? default : items[i];
            int kind = (int)item.Kind;
            DefinitionId? good = item.Good;
            int amount = item.Amount;
            walker.Walk(ref kind);
            walker.Walk(ref good);
            walker.Walk(ref amount);
            walked.Add(new OfferItem((OfferItemKind)kind, good, amount));
        }

        return walker.IsReading ? [.. walked] : items;
    }
}
