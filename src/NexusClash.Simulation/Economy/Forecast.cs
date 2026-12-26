using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>A shock that is coming or on. <paramref name="IsHard"/> is a secret of the match until it hits.</summary>
/// <param name="ToldAt">The first tick in which everybody gets the forecast.</param>
/// <param name="HitsAt">The first tick in which it is on.</param>
/// <param name="EndsAt">The first tick in which it no longer is.</param>
/// <param name="Readers">The Sides that paid to read how strong it will be, in the order they did.</param>
public sealed record Forecast(DefinitionId Shock, bool IsHard, long ToldAt, long HitsAt, long EndsAt, ValueList<SideId> Readers)
{
    internal static Forecast Walk(IStateWalker walker, Forecast? forecast)
    {
        DefinitionId shock = forecast?.Shock ?? default;
        bool isHard = forecast?.IsHard ?? false;
        long toldAt = forecast?.ToldAt ?? 0;
        long hitsAt = forecast?.HitsAt ?? 0;
        long endsAt = forecast?.EndsAt ?? 0;
        int count = forecast?.Readers.Count ?? 0;
        walker.Walk(ref shock);
        walker.Walk(ref isHard);
        walker.Walk(ref toldAt);
        walker.Walk(ref hitsAt);
        walker.Walk(ref endsAt);
        walker.Walk(ref count);
        List<SideId> readers = [];
        for (int i = 0; i < count; i++)
        {
            int reader = forecast == null ? 0 : (int)forecast.Readers[i];
            walker.Walk(ref reader);
            readers.Add((SideId)reader);
        }

        return forecast ?? new Forecast(shock, isHard, toldAt, hitsAt, endsAt, [.. readers]);
    }
}
