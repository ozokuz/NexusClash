using System;
using System.Linq;
using NexusClash.Data;
using NexusClash.Match;

namespace NexusClash.Tests.Shared;

/// <summary>Short Economy with its first auction and its first shock within seconds of the start, for as long as the returned token lives, so that a test needn't play for minutes to see one.</summary>
internal static class EarlyEvents
{
    private const int FirstSeconds = 5;

    public static IDisposable Install()
    {
        EconomyDefinition economy = MatchConfig.AvailableModes.Single(mode => mode.Id == "short_economy").Economy!;
        LotDefinition lot = economy.Patents!.Lots[0];
        EventTimesDefinition shocks = economy.Shocks!.Times!;
        var restore = new Restore(lot, lot.AtSeconds, shocks, shocks.FirstAtSeconds, shocks.NoticeSeconds);
        lot.AtSeconds = FirstSeconds;
        shocks.NoticeSeconds = 2 * FirstSeconds;
        // Those with a building that hears of it early have to have the time for that.
        shocks.FirstAtSeconds = shocks.NoticeSeconds + FirstSeconds + BuildingCatalog.Default.All.Max(building => building.ForecastSeconds);
        return restore;
    }

    private sealed class Restore(LotDefinition lot, int lotAt, EventTimesDefinition shocks, int shockAt, int notice) : IDisposable
    {
        public void Dispose()
        {
            lot.AtSeconds = lotAt;
            shocks.FirstAtSeconds = shockAt;
            shocks.NoticeSeconds = notice;
        }
    }
}
