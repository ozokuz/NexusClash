using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The Market and a Side's books on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteMarket(PacketWriter writer, MarketView? market)
    {
        writer.Write(market != null);
        if (market == null)
        {
            return;
        }

        writer.WriteCount(market.Goods.Count);
        foreach (MarketGoodView good in market.Goods)
        {
            writer.Write(good.Good);
            writer.Write(good.Price.Hundredths);
            writer.Write(good.Shelf);
            writer.Write(good.Lent);
            WriteHistory(writer, good);
        }

        writer.Write(market.SecondsToSettlement);
        writer.Write(market.Exchange != null);
        if (market.Exchange is Exchange exchange)
        {
            writer.Write(exchange.Id);
            writer.Write(exchange.Position);
            writer.Write(exchange.Footprint.X);
            writer.Write(exchange.Footprint.Y);
        }

        WriteTicker(writer, market.Ticker);
        WriteContracts(writer, market.Contracts);
        WriteComingContracts(writer, market.ComingContracts);
        WriteTraders(writer, market);
        WriteRace(writer, market.SentToTrader);
    }

    private static MarketView? ReadMarket(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var goods = new MarketGoodView[reader.ReadCount()];
        for (int i = 0; i < goods.Length; i++)
        {
            MarketGoodView good = new(reader.ReadDefinitionId(), new Credits(reader.ReadInt64()), reader.ReadInt32()) { Lent = reader.ReadInt32() };
            goods[i] = good with { History = ReadHistory(reader, good) };
        }

        float seconds = reader.ReadSingle();
        Exchange? exchange = reader.ReadBool()
            ? new Exchange(reader.ReadEntityId(), reader.ReadVector3(), new Vector2(reader.ReadSingle(), reader.ReadSingle()))
            : null;
        return new MarketView([.. goods], seconds, exchange) { Ticker = ReadTicker(reader), Contracts = ReadContracts(reader), ComingContracts = ReadComingContracts(reader), Landings = ReadLandings(reader), Trader = ReadTrader(reader), SentToTrader = ReadRace(reader) };
    }

    private static void WriteBooks(PacketWriter writer, SideBooksView? books)
    {
        writer.Write(books != null);
        if (books != null)
        {
            writer.Write(books.Credits.Hundredths);
            WriteGoods(writer, books.Upkeep);
            writer.Write(books.DebtLimit.Hundredths);
            writer.Write(books.Bid.Hundredths);
            writer.WriteCount(books.Bought.Count);
            foreach (BoughtSale sale in books.Bought)
            {
                writer.Write(sale.Good);
                writer.Write(sale.Amount);
                writer.WriteCount(sale.Brings.Count);
                foreach (Credits brings in sale.Brings)
                {
                    writer.Write(brings.Hundredths);
                }
            }
        }
    }

    private static ValueList<BoughtSale> ReadBought(PacketReader reader)
    {
        var sales = new BoughtSale[reader.ReadCount()];
        for (int i = 0; i < sales.Length; i++)
        {
            DefinitionId good = reader.ReadDefinitionId();
            int amount = reader.ReadInt32();
            var brings = new Credits[reader.ReadCount()];
            for (int n = 0; n < brings.Length; n++)
            {
                brings[n] = ReadCredits(reader);
            }

            sales[i] = new BoughtSale(good, amount, [.. brings]);
        }

        return [.. sales];
    }

    private static SideBooksView? ReadBooks(PacketReader reader) =>
        reader.ReadBool() ? new SideBooksView(ReadCredits(reader), ReadGoods(reader), ReadCredits(reader)) { Bid = ReadCredits(reader), Bought = ReadBought(reader) } : null;
}
