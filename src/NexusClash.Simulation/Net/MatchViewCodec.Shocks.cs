using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Forecasts and shocks on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteShocks(PacketWriter writer, ShocksView? shocks)
    {
        writer.Write(shocks != null);
        if (shocks == null)
        {
            return;
        }

        writer.Write(shocks.Forecast != null);
        if (shocks.Forecast is ForecastView forecast)
        {
            writer.Write(forecast.Shock);
            writer.Write(forecast.HitsInSeconds);
            writer.Write(forecast.IsEarly);
            writer.Write(forecast.IsHard != null);
            if (forecast.IsHard is bool isHard)
            {
                writer.Write(isHard);
            }

            writer.WriteCount(forecast.Readers.Count);
            foreach (SideId reader in forecast.Readers)
            {
                writer.Write(reader);
            }
        }

        writer.Write(shocks.Current != null);
        if (shocks.Current is ShockView shock)
        {
            writer.Write(shock.Shock);
            writer.Write(shock.IsHard);
            writer.Write(shock.SecondsLeft);
        }
    }

    private static ShocksView? ReadShocks(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        ForecastView? forecast = reader.ReadBool() ? ReadForecast(reader) : null;
        return new ShocksView(forecast, reader.ReadBool() ? new ShockView(reader.ReadDefinitionId(), reader.ReadBool(), reader.ReadSingle()) : null);
    }

    private static ForecastView ReadForecast(PacketReader reader)
    {
        DefinitionId shock = reader.ReadDefinitionId();
        float hitsIn = reader.ReadSingle();
        bool isEarly = reader.ReadBool();
        bool? isHard = reader.ReadBool() ? reader.ReadBool() : null;
        var readers = new SideId[reader.ReadCount()];
        for (int i = 0; i < readers.Length; i++)
        {
            readers[i] = reader.ReadSide();
        }

        return new ForecastView(shock, hitsIn, isHard, [.. readers]) { IsEarly = isEarly };
    }
}
