using System.IO;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Past prices, the ticker and the automatic lines on the wire. A ticker entry carries only the names its <see cref="Observer"/> left in.</summary>
public static partial class MatchViewCodec
{
    /// <summary>
    /// Writes the past prices of <paramref name="good"/>, newest first, each as its step from the one after it. Steps are small, so most
    /// take one byte or two where a price takes eight, and a snapshot goes out every tick.
    /// </summary>
    private static void WriteHistory(PacketWriter writer, MarketGoodView good)
    {
        writer.WriteCount(good.History.Count);
        long next = good.Price.Hundredths;
        for (int i = good.History.Count - 1; i >= 0; i--)
        {
            long price = good.History[i].Hundredths;
            writer.WriteCompact(price - next);
            next = price;
        }
    }

    private static ValueList<Credits> ReadHistory(PacketReader reader, MarketGoodView good)
    {
        var prices = new Credits[reader.ReadCount()];
        long next = good.Price.Hundredths;
        for (int i = prices.Length - 1; i >= 0; i--)
        {
            next += reader.ReadCompact();
            prices[i] = new Credits(next);
        }

        return [.. prices];
    }

    private static void WriteTicker(PacketWriter writer, ValueList<TickerEntry> ticker)
    {
        writer.WriteCount(ticker.Count);
        foreach (TickerEntry entry in ticker)
        {
            writer.Write((byte)entry.Kind);
            writer.Write(entry.Tick);
            writer.Write(entry.Side);
            switch (entry)
            {
                case GoodTraded trade:
                    writer.Write(trade.Good);
                    writer.Write(trade.Amount);
                    writer.Write(trade.IsPurchase);
                    break;
                case GoodBorrowed loan:
                    writer.Write(loan.Good);
                    writer.Write(loan.Amount);
                    writer.Write(loan.DueAt);
                    break;
                case TraderAnnounced trader:
                    writer.Write(trader.Good);
                    writer.Write(trader.Amount);
                    writer.Write(trader.Wants);
                    break;
                case SchemeSold sold:
                    writer.Write(sold.Scheme);
                    break;
                case SenderExposed exposed:
                    writer.Write(exposed.Victim);
                    writer.Write(exposed.Scheme);
                    writer.Write(exposed.WasCaught);
                    break;
                case SalesTaxed tax:
                    writer.Write(tax.Amount.Hundredths);
                    break;
                case ContractNews contract:
                    writer.Write(contract.Good);
                    writer.Write(contract.Amount);
                    break;
                case ShareTraded share:
                    writer.Write(share.Of);
                    writer.Write(share.From);
                    writer.Write(share.IsPurchase);
                    break;
                default:
                    throw new System.ArgumentException($"Ticker entry {entry.Kind} can't be sent.", nameof(ticker));
            }
        }
    }

    private static ValueList<TickerEntry> ReadTicker(PacketReader reader)
    {
        var entries = new TickerEntry[reader.ReadCount()];
        for (int i = 0; i < entries.Length; i++)
        {
            TickerEntryKind kind = reader.ReadEnum<TickerEntryKind>();
            long tick = reader.ReadInt64();
            SideId? side = reader.ReadOptionalSide();
            entries[i] = kind switch
            {
                TickerEntryKind.GoodTraded => new GoodTraded(tick, side, reader.ReadDefinitionId(), reader.ReadInt32(), reader.ReadBool()),
                TickerEntryKind.ShareTraded => new ShareTraded(tick, side, reader.ReadSide(), reader.ReadOptionalSide(), reader.ReadBool()),
                TickerEntryKind.GoodBorrowed => new GoodBorrowed(tick, side, reader.ReadDefinitionId(), reader.ReadInt32(), reader.ReadInt64()),
                TickerEntryKind.TraderAnnounced => new TraderAnnounced(tick, reader.ReadDefinitionId(), reader.ReadInt32(), reader.ReadBool()),
                TickerEntryKind.SchemeSold => new SchemeSold(tick, reader.ReadDefinitionId()),
                TickerEntryKind.SenderExposed => new SenderExposed(tick, side, reader.ReadSide(), reader.ReadDefinitionId(), reader.ReadBool()),
                TickerEntryKind.SalesTaxed => new SalesTaxed(tick, side, new Credits(reader.ReadInt64())),
                TickerEntryKind.ContractSigned or TickerEntryKind.ContractKept or TickerEntryKind.ContractFailed =>
                    ContractNews.Of(kind, tick, side, reader.ReadDefinitionId(), reader.ReadInt32())!,
                _ => throw new InvalidDataException($"Unknown ticker entry {kind}."),
            };
        }

        return [.. entries];
    }

    private static void WriteLines(PacketWriter writer, ValueList<GoodLines>? lines)
    {
        writer.Write(lines != null);
        if (lines == null)
        {
            return;
        }

        writer.WriteCount(lines.Count);
        foreach (GoodLines good in lines)
        {
            writer.Write(good.Good);
            WriteLine(writer, good.Sell?.Keep, good.Sell?.Above);
            WriteLine(writer, good.Buy?.UpTo, good.Buy?.Below);
        }
    }

    private static ValueList<GoodLines>? ReadLines(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var lines = new GoodLines[reader.ReadCount()];
        for (int i = 0; i < lines.Length; i++)
        {
            DefinitionId good = reader.ReadDefinitionId();
            SellLine? sell = ReadLine(reader) is (int keep, Credits above) ? new SellLine(keep, above) : null;
            BuyLine? buy = ReadLine(reader) is (int upTo, Credits below) ? new BuyLine(upTo, below) : null;
            lines[i] = new GoodLines(good, sell, buy);
        }

        return [.. lines];
    }

    private static void WriteLine(PacketWriter writer, int? amount, Credits? price)
    {
        WriteOptional(writer, amount);
        if (price is Credits credits)
        {
            writer.Write(credits.Hundredths);
        }
    }

    private static (int Amount, Credits Price)? ReadLine(PacketReader reader) =>
        ReadOptionalInt(reader) is int amount ? (amount, new Credits(reader.ReadInt64())) : null;
}
