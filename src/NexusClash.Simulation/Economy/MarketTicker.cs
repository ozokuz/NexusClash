using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// One piece of news on the ticker. Each kind of news is a record of its own, with a number in <see cref="TickerEntryKind"/>, a walk in
/// <see cref="MarketTicker"/> and a line in the codec.
/// </summary>
/// <param name="Tick">When it happened.</param>
/// <param name="Side">Who did it; null in a view whose viewer may not know.</param>
public abstract record TickerEntry(long Tick, SideId? Side)
{
    /// <summary>True when everyone may know who did it. Otherwise only the Side itself and Spectators do.</summary>
    public abstract bool IsNamePublic { get; }

    public abstract TickerEntryKind Kind { get; }
}

/// <summary>The kinds of <see cref="TickerEntry"/>. The numbers are in Keyframes and on the wire: append only.</summary>
public enum TickerEntryKind : byte
{
    GoodTraded = 0,
    ShareTraded = 1,
}

/// <summary>Somebody bought or sold <paramref name="Amount"/> of <paramref name="Good"/> at once. Nobody is told who.</summary>
public sealed record GoodTraded(long Tick, SideId? Side, DefinitionId Good, int Amount, bool IsPurchase) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => false;

    public override TickerEntryKind Kind => TickerEntryKind.GoodTraded;
}

/// <summary>
/// Somebody bought a Share of <paramref name="Of"/>, from <paramref name="From"/> or from the open pile when that is null, or put one back on that pile. Everybody is told who.
/// </summary>
public sealed record ShareTraded(long Tick, SideId? Side, SideId Of, SideId? From, bool IsPurchase) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => true;

    public override TickerEntryKind Kind => TickerEntryKind.ShareTraded;
}

/// <summary>The newest <see cref="EconomyRecord.TickerLength"/> pieces of news of a match, with every name.</summary>
public sealed class MarketTicker
{
    private readonly int _most;
    private readonly List<TickerEntry> _entries = [];

    internal MarketTicker(EconomyRecord economy)
    {
        _most = economy.TickerLength;
    }

    /// <summary>The news, oldest first.</summary>
    public IReadOnlyList<TickerEntry> Entries => _entries;

    internal void Add(TickerEntry entry)
    {
        if (_entries.Count == _most)
        {
            _entries.RemoveAt(0);
        }

        _entries.Add(entry);
    }

    internal void Walk(IStateWalker walker)
    {
        int count = _entries.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _entries.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            TickerEntry? entry = WalkEntry(walker, walker.IsReading ? null : _entries[i]);
            if (walker.IsReading)
            {
                _entries.Add(entry);
            }
        }
    }

    private static TickerEntry WalkEntry(IStateWalker walker, TickerEntry? entry)
    {
        const int NoSide = -1;
        int kind = (int)(entry?.Kind ?? 0);
        long tick = entry?.Tick ?? 0;
        int side = (int?)entry?.Side ?? NoSide;
        walker.Walk(ref kind);
        walker.Walk(ref tick);
        walker.Walk(ref side);
        SideId? who = side == NoSide ? null : (SideId)side;
        switch ((TickerEntryKind)kind)
        {
            case TickerEntryKind.GoodTraded:
                var trade = entry as GoodTraded;
                string good = trade?.Good.Value ?? string.Empty;
                int amount = trade?.Amount ?? 0;
                bool isPurchase = trade?.IsPurchase ?? false;
                walker.Walk(ref good);
                walker.Walk(ref amount);
                walker.Walk(ref isPurchase);
                return entry ?? new GoodTraded(tick, who, new DefinitionId(good), amount, isPurchase);
            case TickerEntryKind.ShareTraded:
                var share = entry as ShareTraded;
                int of = (int)(share?.Of ?? default);
                int from = (int?)share?.From ?? NoSide;
                bool isBought = share?.IsPurchase ?? false;
                walker.Walk(ref of);
                walker.Walk(ref from);
                walker.Walk(ref isBought);
                return entry ?? new ShareTraded(tick, who, (SideId)of, from == NoSide ? null : (SideId)from, isBought);
            default:
                throw new InvalidOperationException($"Unknown ticker entry {kind}.");
        }
    }
}
