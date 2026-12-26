using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The contract board and the Traders on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteContracts(PacketWriter writer, ValueList<Contract> contracts)
    {
        writer.WriteCount(contracts.Count);
        foreach (Contract contract in contracts)
        {
            writer.Write(contract.Id);
            writer.Write(contract.Good);
            writer.Write(contract.Amount);
            writer.Write(contract.Each.Hundredths);
            writer.Write(contract.Penalty.Hundredths);
            writer.Write(contract.DueAt);
            writer.Write(contract.Side);
        }
    }

    private static ValueList<Contract> ReadContracts(PacketReader reader)
    {
        var contracts = new Contract[reader.ReadCount()];
        for (int i = 0; i < contracts.Length; i++)
        {
            contracts[i] = new Contract(
                reader.ReadEntityId(),
                reader.ReadDefinitionId(),
                reader.ReadInt32(),
                new Credits(reader.ReadInt64()),
                new Credits(reader.ReadInt64()),
                reader.ReadInt64(),
                reader.ReadOptionalSide());
        }

        return [.. contracts];
    }

    private static void WriteComingContracts(PacketWriter writer, ValueList<ComingContract> contracts)
    {
        writer.WriteCount(contracts.Count);
        foreach (ComingContract contract in contracts)
        {
            writer.Write(contract.Good);
            writer.Write(contract.Amount);
            writer.Write(contract.Each.Hundredths);
            writer.Write(contract.Penalty.Hundredths);
            writer.Write(contract.TermTicks);
            writer.Write(contract.ComesAt);
        }
    }

    private static ValueList<ComingContract> ReadComingContracts(PacketReader reader)
    {
        var contracts = new ComingContract[reader.ReadCount()];
        for (int i = 0; i < contracts.Length; i++)
        {
            contracts[i] = new ComingContract(
                reader.ReadDefinitionId(), reader.ReadInt32(), new Credits(reader.ReadInt64()), new Credits(reader.ReadInt64()), reader.ReadInt64(), reader.ReadInt64());
        }

        return [.. contracts];
    }

    private static void WriteTraders(PacketWriter writer, MarketView market)
    {
        writer.WriteCount(market.Landings.Count);
        foreach (Landing landing in market.Landings)
        {
            writer.Write(landing.Position);
            writer.Write(landing.Footprint);
        }

        writer.Write(market.Trader != null);
        if (market.Trader is TraderVisit trader)
        {
            writer.Write(trader.Id);
            writer.Write(trader.Landing);
            writer.Write(trader.Wants);
            writer.Write(trader.Good);
            writer.Write(trader.Left);
            writer.Write(trader.Each.Hundredths);
            writer.Write(trader.LandsAt);
            writer.Write(trader.LeavesAt);
        }
    }

    private static void WriteRace(PacketWriter writer, ValueList<RaceCount> race)
    {
        writer.WriteCount(race.Count);
        foreach (RaceCount count in race)
        {
            writer.Write(count.Side);
            writer.Write(count.Sent);
        }
    }

    private static ValueList<RaceCount> ReadRace(PacketReader reader)
    {
        var race = new RaceCount[reader.ReadCount()];
        for (int i = 0; i < race.Length; i++)
        {
            race[i] = new RaceCount(reader.ReadSide(), reader.ReadInt32());
        }

        return [.. race];
    }

    private static ValueList<Landing> ReadLandings(PacketReader reader)
    {
        var landings = new Landing[reader.ReadCount()];
        for (int i = 0; i < landings.Length; i++)
        {
            landings[i] = new Landing(reader.ReadVector3(), reader.ReadVector2());
        }

        return [.. landings];
    }

    private static TraderVisit? ReadTrader(PacketReader reader) => reader.ReadBool()
        ? new TraderVisit(
            reader.ReadEntityId(),
            reader.ReadInt32(),
            reader.ReadBool(),
            reader.ReadDefinitionId(),
            reader.ReadInt32(),
            new Credits(reader.ReadInt64()),
            reader.ReadInt64(),
            reader.ReadInt64())
        : null;
}
