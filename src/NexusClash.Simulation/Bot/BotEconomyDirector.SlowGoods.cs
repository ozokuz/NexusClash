using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Plays around Raw resources that the match's Environment gathers slowly: their Stations get more Workers, and Housing
/// doesn't use up what the opening needs while they come in. With every Raw resource at its usual speed none of this changes anything.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>How many Workers at their usual speed those at Station Good <paramref name="station"/> are worth.</summary>
    private float StaffWorth(BotWorld w, int station) => _staff[station] * w.GatherSpeedOf(w.Roster.StationGoods[station]);

    /// <summary>How many Workers more the Side needs for its slow Stations to bring in what one Worker does at the usual speed.</summary>
    private int CountWorkersForSlowStations(BotWorld w)
    {
        int count = 0;
        for (int i = 0; i < _stations.Count; i++)
        {
            float speed = w.GatherSpeedOf(w.Roster.StationGoods[i]);
            count += _stations[i] != null && speed > 0f ? SimMath.Max(0, (int)SimMath.Ceiling(1f / speed) - 1) : 0;
        }

        return count;
    }

    /// <summary>
    /// True when <paramref name="housing"/> should wait for the opening's next step, <paramref name="next"/>, which needs a
    /// slow Raw resource: it takes that too and the Side has the Workers it wants or room for more, or it takes
    /// what the step needs of a Good the Side can't get more of yet, so that the Bot would wait for ever. Where Goods lie in stores that goes for every step.
    /// </summary>
    private bool WaitsForSlowStep(BotWorld w, BuildingRecord housing, DefinitionId next)
    {
        GoodAmounts stockpile = w.Stockpile;
        bool isSlow = false;
        bool takesSlow = false;
        bool takesLast = false;
        foreach (GoodAmount needed in w.BuildingCost(next))
        {
            int taken = housing.Cost[needed.Good];
            bool isSlowGood = w.GatherSpeedOf(needed.Good) < 1f;
            isSlow |= isSlowGood;
            takesSlow |= isSlowGood && taken > 0;
            takesLast |= taken > 0 && stockpile[needed.Good] - PromisedToSites(w, needed.Good) - taken < needed.Amount && !BringsIn(w, needed.Good);
        }

        return (takesLast && (isSlow || w.Match.Stores != null)) || (takesSlow && !LacksRoomForWorkers(w));
    }

    /// <summary>How much of <paramref name="good"/> the Construction sites still wait for. It lies in store until somebody carries it there.</summary>
    private static int PromisedToSites(BotWorld w, DefinitionId good) =>
        w.Match.Stores is { } stores ? w.Buildings.Where(building => building.IsAlive && building.IsUnderConstruction).Sum(site => stores.SiteLacks(site.Id, good)) : 0;

    private bool LacksRoomForWorkers(BotWorld w) =>
        !w.Match.HasRoomFor(w.Side, halfPlaces: 1) && w.CountLiveUnits(IsWorker) < DesiredWorkers(w, hasFullReserve: false);

    /// <summary>True when the Side gathers <paramref name="good"/> or has a factory that makes it.</summary>
    private static bool BringsIn(BotWorld w, DefinitionId good)
    {
        foreach (BuildingState building in w.Buildings)
        {
            if (building.IsOperational && (w.StationGoodOf(building) == good || w.Match.ActiveRecipeOf(building)?.Outputs[good] > 0))
            {
                return true;
            }
        }

        return false;
    }
}
