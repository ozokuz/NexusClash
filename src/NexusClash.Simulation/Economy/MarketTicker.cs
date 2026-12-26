using System;
using System.Collections.Generic;
using System.IO;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// One piece of news on the ticker. Each kind of news is a record of its own, with a number in <see cref="TickerEntryKind"/>, a walk in
/// <see cref="MarketTicker.WalkEntry"/>, which Keyframes and the wire share.
/// </summary>
/// <param name="Tick">When it happened.</param>
/// <param name="Side">Who did it; null in a view whose viewer may not know.</param>
public abstract record TickerEntry(long Tick, SideId? Side)
{
    /// <summary>True when everyone may know who did it. Otherwise only the Side itself and Spectators do.</summary>
    public abstract bool IsNamePublic { get; }

    /// <summary>True for a trade by a gentleman nobody knows (<see cref="HideTrades"/>): only the Side itself and Spectators are told who that was.</summary>
    public bool IsDisguised { get; init; }

    /// <summary>What a card that makes up news like this is played on (<see cref="SpreadFalseNews"/>), true or not: with its tick that tells one story from another. Null for news of a kind that no card makes up.</summary>
    public virtual CardTarget? Subject => null;

    public abstract TickerEntryKind Kind { get; }
}

/// <summary>The kinds of <see cref="TickerEntry"/>. The numbers are in Keyframes and on the wire: append only.</summary>
public enum TickerEntryKind : byte
{
    GoodTraded = 0,
    ShareTraded = 1,
    ContractSigned = 20,
    ContractKept = 21,
    ContractFailed = 22,
    TraderAnnounced = 23,
    GoodBorrowed = 24,
    SalesTaxed = 25,
    SchemeSold = 26,
    SenderExposed = 27,
    FalseNews = 28,
    SideInTrouble = 29,
    BooksOpened = 30,
    LotSold = 31,
    PatentLicensed = 32,
    ShockAnnounced = 33,
    ForecastRead = 34,
    PocketSearched = 35,
}

/// <summary>Somebody bought or sold <paramref name="Amount"/> of <paramref name="Good"/> at once. Nobody is told who.</summary>
public sealed record GoodTraded(long Tick, SideId? Side, DefinitionId Good, int Amount, bool IsPurchase) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => false;

    public override TickerEntryKind Kind => TickerEntryKind.GoodTraded;
}

/// <summary>A Side signed a contract for <paramref name="Amount"/> of <paramref name="Good"/>. Everyone is told who.</summary>
public sealed record ContractSigned(long Tick, SideId? Side, DefinitionId Good, int Amount) : ContractNews(Tick, Side, Good, Amount)
{
    public override TickerEntryKind Kind => TickerEntryKind.ContractSigned;
}

/// <summary>A Side handed over what its contract asked for.</summary>
public sealed record ContractKept(long Tick, SideId? Side, DefinitionId Good, int Amount) : ContractNews(Tick, Side, Good, Amount)
{
    public override TickerEntryKind Kind => TickerEntryKind.ContractKept;
}

/// <summary>A Side lacked the Goods when its contract was due.</summary>
public sealed record ContractFailed(long Tick, SideId? Side, DefinitionId Good, int Amount) : ContractNews(Tick, Side, Good, Amount)
{
    public override TickerEntryKind Kind => TickerEntryKind.ContractFailed;
}

/// <summary>News about a contract for <paramref name="Amount"/> of <paramref name="Good"/>, which always carries a name.</summary>
public abstract record ContractNews(long Tick, SideId? Side, DefinitionId Good, int Amount) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => true;

    /// <summary>The news of <paramref name="kind"/>; null when that is about no contract.</summary>
    internal static ContractNews? Of(TickerEntryKind kind, long tick, SideId? side, DefinitionId good, int amount) => kind switch
    {
        TickerEntryKind.ContractSigned => new ContractSigned(tick, side, good, amount),
        TickerEntryKind.ContractKept => new ContractKept(tick, side, good, amount),
        TickerEntryKind.ContractFailed => new ContractFailed(tick, side, good, amount),
        _ => null,
    };
}

/// <summary>A Trader is on its way that <paramref name="Wants"/> <paramref name="Amount"/> of <paramref name="Good"/>, or brings them. It is nobody's doing.</summary>
public sealed record TraderAnnounced(long Tick, DefinitionId Good, int Amount, bool Wants) : TickerEntry(Tick, null)
{
    public override bool IsNamePublic => true;

    public override CardTarget? Subject => new CardTarget(Good: Good);

    public override TickerEntryKind Kind => TickerEntryKind.TraderAnnounced;
}

/// <summary>Somebody borrowed <paramref name="Amount"/> of <paramref name="Good"/> and has to bring them back by tick <paramref name="DueAt"/>. Nobody is told who.</summary>
public sealed record GoodBorrowed(long Tick, SideId? Side, DefinitionId Good, int Amount, long DueAt) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => false;

    public override TickerEntryKind Kind => TickerEntryKind.GoodBorrowed;
}

/// <summary>The Hero of a Side took <paramref name="Amount"/> in all from its rivals, a share of what they sold. Everyone is told whose.</summary>
public sealed record SalesTaxed(long Tick, SideId? Side, Credits Amount) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => true;

    public override TickerEntryKind Kind => TickerEntryKind.SalesTaxed;
}

/// <summary>
/// Somebody bought a Share of <paramref name="Of"/>, from <paramref name="From"/> or from the open pile when that is null, or put one back on that pile. Everybody is told who.
/// </summary>
public sealed record ShareTraded(long Tick, SideId? Side, SideId Of, SideId? From, bool IsPurchase) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => true;

    public override TickerEntryKind Kind => TickerEntryKind.ShareTraded;

    /// <summary>True when the Share came from a gentleman, whose name <see cref="From"/> has only for those who may know it.</summary>
    public bool IsFromDisguised { get; init; }
}

/// <summary>Somebody bought <paramref name="Scheme"/> at the Back Market. It carries no name even on the Host: not a Broker's Office may know, and Spectators see every pocket.</summary>
public sealed record SchemeSold(long Tick, DefinitionId Scheme) : TickerEntry(Tick, null)
{
    public override bool IsNamePublic => true;

    public override TickerEntryKind Kind => TickerEntryKind.SchemeSold;
}

/// <summary>
/// A Side was exposed as the sender of <paramref name="Scheme"/> against <paramref name="Victim"/>. Everybody is told who.
/// </summary>
/// <param name="WasCaught">True when a guard caught it and it did nothing.</param>
public sealed record SenderExposed(long Tick, SideId? Side, SideId Victim, DefinitionId Scheme, bool WasCaught) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => true;

    public override TickerEntryKind Kind => TickerEntryKind.SenderExposed;
}

/// <summary>
/// News that <paramref name="Side"/> made up. Only Spectators ever get this: whoever it is for gets <paramref name="Shown"/> in its place, and no hint that there is more to it.
/// </summary>
public sealed record FalseNews(long Tick, SideId? Side, TickerEntry Shown) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => false;

    public override TickerEntryKind Kind => TickerEntryKind.FalseNews;
}

/// <summary>A newspaper writes that <paramref name="Of"/> is in trouble. Nobody says who told it so.</summary>
public sealed record SideInTrouble(long Tick, SideId Of) : TickerEntry(Tick, null)
{
    public override bool IsNamePublic => true;

    public override CardTarget? Subject => new CardTarget(Side: Of);

    public override TickerEntryKind Kind => TickerEntryKind.SideInTrouble;
}

/// <summary>A Side lets everybody read its Stockpile for a while.</summary>
public sealed record BooksOpened(long Tick, SideId? Side) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => true;

    public override TickerEntryKind Kind => TickerEntryKind.BooksOpened;
}

/// <summary>A Side won an auction and paid <paramref name="Paid"/> for a Claim, or for <paramref name="Patent"/>. Everybody saw it bid.</summary>
public sealed record LotSold(long Tick, SideId? Side, LotKind Lot, DefinitionId? Patent, Credits Paid) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => true;

    public override TickerEntryKind Kind => TickerEntryKind.LotSold;
}

/// <summary>A Side lets <paramref name="Licensee"/> use its <paramref name="Patent"/> for <paramref name="Each"/> every time. Everybody is told.</summary>
public sealed record PatentLicensed(long Tick, SideId? Side, SideId Licensee, DefinitionId Patent, Credits Each) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => true;

    public override TickerEntryKind Kind => TickerEntryKind.PatentLicensed;
}

/// <summary>The board shows the forecast of <paramref name="Shock"/>. How strong it will be isn't known here, not even on the Host.</summary>
public sealed record ShockAnnounced(long Tick, DefinitionId Shock) : TickerEntry(Tick, null)
{
    public override bool IsNamePublic => true;

    public override TickerEntryKind Kind => TickerEntryKind.ShockAnnounced;
}

/// <summary>A Side paid to read how strong <paramref name="Shock"/> will be. Everybody is told that it did, and nobody what it read.</summary>
public sealed record ForecastRead(long Tick, SideId? Side, DefinitionId Shock) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => true;

    public override TickerEntryKind Kind => TickerEntryKind.ForecastRead;
}

/// <summary>Somebody had the pocket of a Side searched, which lost <paramref name="Found"/>, null for nothing. Everybody is told, and nobody who sent for that.</summary>
public sealed record PocketSearched(long Tick, SideId? Side, DefinitionId? Found) : TickerEntry(Tick, Side)
{
    public override bool IsNamePublic => true;

    public override TickerEntryKind Kind => TickerEntryKind.PocketSearched;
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

    /// <summary>Walks one entry: the one place that knows what each kind is made of. What <see cref="FalseNews"/> shows is never false news itself.</summary>
    internal static TickerEntry WalkEntry(IStateWalker walker, TickerEntry? entry, bool isShown = false)
    {
        int kind = (int)(entry?.Kind ?? 0);
        long tick = entry?.Tick ?? 0;
        walker.Walk(ref kind);
        walker.Walk(ref tick);
        SideId? who = WalkSide(walker, entry?.Side);
        switch ((TickerEntryKind)kind)
        {
            case TickerEntryKind.ContractSigned or TickerEntryKind.ContractKept or TickerEntryKind.ContractFailed:
                var contract = entry as ContractNews;
                string asked = contract?.Good.Value ?? string.Empty;
                int pieces = contract?.Amount ?? 0;
                walker.Walk(ref asked);
                walker.Walk(ref pieces);
                return entry ?? ContractNews.Of((TickerEntryKind)kind, tick, who, new DefinitionId(asked), pieces)!;
            case TickerEntryKind.GoodBorrowed:
                var borrowed = entry as GoodBorrowed;
                string lent = borrowed?.Good.Value ?? string.Empty;
                int number = borrowed?.Amount ?? 0;
                long dueAt = borrowed?.DueAt ?? 0;
                walker.Walk(ref lent);
                walker.Walk(ref number);
                walker.Walk(ref dueAt);
                return entry ?? new GoodBorrowed(tick, who, new DefinitionId(lent), number, dueAt);
            case TickerEntryKind.TraderAnnounced:
                var trader = entry as TraderAnnounced;
                string dealt = trader?.Good.Value ?? string.Empty;
                int load = trader?.Amount ?? 0;
                bool wants = trader?.Wants ?? false;
                walker.Walk(ref dealt);
                walker.Walk(ref load);
                walker.Walk(ref wants);
                return entry ?? new TraderAnnounced(tick, new DefinitionId(dealt), load, wants);
            case TickerEntryKind.SchemeSold:
                string sold = (entry as SchemeSold)?.Scheme.Value ?? string.Empty;
                walker.Walk(ref sold);
                return entry ?? new SchemeSold(tick, new DefinitionId(sold));
            case TickerEntryKind.SenderExposed:
                var exposed = entry as SenderExposed;
                int victim = (int)(exposed?.Victim ?? default);
                string played = exposed?.Scheme.Value ?? string.Empty;
                bool wasCaught = exposed?.WasCaught ?? false;
                walker.Walk(ref victim);
                walker.Walk(ref played);
                walker.Walk(ref wasCaught);
                return entry ?? new SenderExposed(tick, who, (SideId)victim, new DefinitionId(played), wasCaught);
            case TickerEntryKind.LotSold:
                var lot = entry as LotSold;
                int lotKind = (int)(lot?.Lot ?? default);
                DefinitionId? won = lot?.Patent;
                long paid = lot?.Paid.Hundredths ?? 0;
                walker.Walk(ref lotKind);
                walker.Walk(ref won);
                walker.Walk(ref paid);
                return entry ?? new LotSold(tick, who, (LotKind)lotKind, won, new Credits(paid));
            case TickerEntryKind.PatentLicensed:
                var licensed = entry as PatentLicensed;
                SideId? licensee = WalkSide(walker, licensed?.Licensee);
                string used = licensed?.Patent.Value ?? string.Empty;
                long each = licensed?.Each.Hundredths ?? 0;
                walker.Walk(ref used);
                walker.Walk(ref each);
                return entry ?? new PatentLicensed(tick, who, licensee ?? throw new InvalidDataException("A licence is for no Side."), new DefinitionId(used), new Credits(each));
            case TickerEntryKind.SalesTaxed:
                long taken = (entry as SalesTaxed)?.Amount.Hundredths ?? 0;
                walker.Walk(ref taken);
                return entry ?? new SalesTaxed(tick, who, new Credits(taken));
            case TickerEntryKind.GoodTraded:
                var trade = entry as GoodTraded;
                string good = trade?.Good.Value ?? string.Empty;
                int amount = trade?.Amount ?? 0;
                bool isPurchase = trade?.IsPurchase ?? false;
                walker.Walk(ref good);
                walker.Walk(ref amount);
                walker.Walk(ref isPurchase);
                bool isDisguised = entry?.IsDisguised ?? false;
                walker.Walk(ref isDisguised);
                return entry ?? new GoodTraded(tick, who, new DefinitionId(good), amount, isPurchase) { IsDisguised = isDisguised };
            case TickerEntryKind.ShareTraded:
                var share = entry as ShareTraded;
                bool isBought = share?.IsPurchase ?? false;
                SideId? of = WalkSide(walker, share?.Of);
                SideId? from = WalkSide(walker, share?.From);
                walker.Walk(ref isBought);
                bool isHidden = entry?.IsDisguised ?? false;
                bool isFromHidden = share?.IsFromDisguised ?? false;
                walker.Walk(ref isHidden);
                walker.Walk(ref isFromHidden);
                return entry ?? new ShareTraded(tick, who, of ?? throw new InvalidDataException("A Share is of no Side."), from, isBought) { IsDisguised = isHidden, IsFromDisguised = isFromHidden };
            case TickerEntryKind.SideInTrouble:
                SideId? troubled = WalkSide(walker, (entry as SideInTrouble)?.Of);
                return entry ?? new SideInTrouble(tick, troubled ?? throw new InvalidDataException("No Side is in trouble."));
            case TickerEntryKind.BooksOpened:
                return entry ?? new BooksOpened(tick, who);
            case TickerEntryKind.ShockAnnounced:
                string coming = (entry as ShockAnnounced)?.Shock.Value ?? string.Empty;
                walker.Walk(ref coming);
                return entry ?? new ShockAnnounced(tick, new DefinitionId(coming));
            case TickerEntryKind.ForecastRead:
                string read = (entry as ForecastRead)?.Shock.Value ?? string.Empty;
                walker.Walk(ref read);
                return entry ?? new ForecastRead(tick, who, new DefinitionId(read));
            case TickerEntryKind.PocketSearched:
                DefinitionId? found = (entry as PocketSearched)?.Found;
                walker.Walk(ref found);
                return entry ?? new PocketSearched(tick, who, found);
            case TickerEntryKind.FalseNews when !isShown:
                TickerEntry shown = WalkEntry(walker, (entry as FalseNews)?.Shown, isShown: true);
                return entry ?? new FalseNews(tick, who, shown);
            default:
                throw new InvalidDataException($"Unknown ticker entry {kind}.");
        }
    }

    private static SideId? WalkSide(IStateWalker walker, SideId? side)
    {
        const int NoSide = -1;
        int value = (int?)side ?? NoSide;
        walker.Walk(ref value);
        return value == NoSide ? null
            : !walker.IsReading || (Enum.IsDefined((SideId)value) && (SideId)value != SideId.Neutral) ? (SideId)value
            : throw new InvalidDataException($"There is no Side {value}.");
    }
}
