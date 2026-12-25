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
        PacketWritingWalker walker = new(writer);
        foreach (TickerEntry entry in ticker)
        {
            MarketTicker.WalkEntry(walker, entry);
        }
    }

    private static ValueList<TickerEntry> ReadTicker(PacketReader reader)
    {
        var entries = new TickerEntry[reader.ReadCount()];
        PacketReadingWalker walker = new(reader);
        for (int i = 0; i < entries.Length; i++)
        {
            try
            {
                entries[i] = MarketTicker.WalkEntry(walker, null);
            }
            catch (System.ArgumentException e)
            {
                throw new InvalidDataException(e.Message, e);
            }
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
