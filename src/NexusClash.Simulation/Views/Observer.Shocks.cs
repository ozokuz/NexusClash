using System.Linq;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>Shocks as a viewer knows them.</summary>
public static partial class Observer
{
    /// <summary>
    /// The coming shock for whoever has the forecast, and the one that is on for everybody. How strong the coming one is goes only to a <paramref name="seat"/> that gives Orders for a Side which paid for it, and to
    /// Spectators (null). This is the only place where it could leave the Host early.
    /// </summary>
    private static ShocksView? ShocksOf(Match match, SideId? seat)
    {
        if (!match.HasShocks)
        {
            return null;
        }

        // A Seat that was bought out gives Orders for nobody and still gets the forecast when everybody does.
        bool hasForecast = seat is not SideId player || match.Tick >= match.Forecast?.ToldAt || match.Control.SidesOf(player).Any(match.KnowsForecast);
        return new ShocksView(
            match.Forecast is Forecast forecast && hasForecast
                ? new ForecastView(forecast.Shock, SecondsUntil(match, forecast.HitsAt), seat is not SideId reader || match.KnowsStrength(reader) ? forecast.IsHard : null, forecast.Readers) { IsEarly = match.Tick < forecast.ToldAt }
                : null,
            match.Shock is Forecast shock ? new ShockView(shock.Shock, shock.IsHard, SecondsUntil(match, shock.EndsAt)) : null);
    }
}
