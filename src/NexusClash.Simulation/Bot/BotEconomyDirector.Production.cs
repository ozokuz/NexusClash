using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Bot;

/// <summary>Keeps the Bot's Production buildings busy: Workers first, up to what its Stations need, then fighters.</summary>
internal sealed partial class BotEconomyDirector
{
    public void TickUnitProduction(BotWorld w, bool hasFullReserve)
    {
        if (!w.Match.HasRoomFor(w.Side, halfPlaces: 1))
        {
            return;
        }

        int desiredWorkers = DesiredWorkers(w, hasFullReserve);
        foreach (BuildingState b in w.Buildings)
        {
            if (!b.IsOperational || b.ProductionBuilding is not ProductionBuildingState factory)
            {
                continue;
            }

            if (factory.HasActiveBuild || factory.Waiting.Count > 0)
            {
                continue;
            }

            if (PickUnitToBuild(w, w.Match.Definitions.GetBuilding(b.Definition), desiredWorkers) is UnitRecord next
                && w.Match.HasRoomFor(w.Side, next.HalfPlaces)
                && w.SparesHoard(next.BuildCost)
                && !(_isSavingForHero && hasFullReserve && BotRoster.IsFighter(next)))
            {
                w.EnqueueUnit(b, next.Id);
            }
        }
    }

    /// <summary>How many Workers the Bot keeps: for the Stations it has, more once its opening is done and its Reserve full, those in the crews it wants, and haulers.</summary>
    private int DesiredWorkers(BotWorld w, bool hasFullReserve)
    {
        BotTuningRecord tuning = w.Tuning;
        int activeStationTypes = CountStations();
        int desiredWorkers = IsOpeningComplete && hasFullReserve
            ? SimMath.Max(tuning.PostOpeningDesiredWorkersMin, activeStationTypes * 2)
            : SimMath.Max(tuning.OpeningDesiredWorkersMin, activeStationTypes);
        if (_oaths.WantsFighters)
        {
            desiredWorkers = SimMath.Min(desiredWorkers, tuning.OathWorkersMin);
        }

        if (_hoard.WantsFighters)
        {
            desiredWorkers = SimMath.Min(desiredWorkers, tuning.HoardWorkersMin);
        }

        int atWork = SimMath.Min(desiredWorkers, tuning.MaxDesiredWorkers) + CountWorkersForSlowStations(w) + CountCrewWorkers(w);

        // Haulers only as far as at least half of its people can fight.
        return LeavingFighters(w, atWork + SimMath.Max(0, SimMath.Min(HaulersWanted(w), (w.Match.UnitCapOf(w.Side) / 2) - atWork)));
    }

    /// <summary>
    /// What <paramref name="factory"/> should make next, of what it can: a builder when the Side has
    /// none, a gatherer while it has fewer than <paramref name="desiredWorkers"/>, else a fighter. Null
    /// when it makes none of those.
    /// </summary>
    private UnitRecord? PickUnitToBuild(BotWorld w, BuildingRecord factory, int desiredWorkers)
    {
        if (desiredWorkers > 0 && FirstProduced(w, factory, unit => unit.CanBuild) is UnitRecord builder
            && w.CountUnitsAndQueued(unit => unit.CanBuild) == 0)
        {
            return builder;
        }

        if (PickGatherer(w, factory) is UnitRecord gatherer && w.CountUnitsAndQueued(unit => unit.Gathering != null) < desiredWorkers)
        {
            return gatherer;
        }

        return PickFighter(w, factory);
    }

    /// <summary>
    /// A gatherer for the Raw resource with the fewest Workers of those <paramref name="factory"/>'s
    /// Units gather, where the Side has a Station; else the first gatherer it makes.
    /// </summary>
    private UnitRecord? PickGatherer(BotWorld w, BuildingRecord factory)
    {
        UnitRecord? best = null;
        float fewest = float.MaxValue;
        foreach (int station in w.Roster.StaffingOrder)
        {
            if (_stations[station] != null && StaffWorth(w, station) < fewest
                && FirstProduced(w, factory, unit => Gathers(w, unit, station)) is UnitRecord gatherer)
            {
                best = gatherer;
                fewest = StaffWorth(w, station);
            }
        }

        return best ?? FirstProduced(w, factory, unit => unit.Gathering != null);
    }

    /// <summary>The fighter <paramref name="factory"/> makes that the Side has fewest of, the first of equals.</summary>
    private static UnitRecord? PickFighter(BotWorld w, BuildingRecord factory)
    {
        UnitRecord? best = null;
        int fewest = int.MaxValue;
        foreach (DefinitionId id in factory.Produces)
        {
            UnitRecord unit = w.Match.Definitions.GetUnit(id);
            if (BotRoster.IsFighter(unit) && w.CountUnitsAndQueued(other => other.Id == id) is int count && count < fewest)
            {
                best = unit;
                fewest = count;
            }
        }

        return best;
    }

    private static UnitRecord? FirstProduced(BotWorld w, BuildingRecord factory, System.Func<UnitRecord, bool> fits)
    {
        foreach (DefinitionId id in factory.Produces)
        {
            UnitRecord unit = w.Match.Definitions.GetUnit(id);
            if (fits(unit))
            {
                return unit;
            }
        }

        return null;
    }

    private static bool IsWorker(UnitRecord unit) => unit.Gathering != null || unit.CanBuild;
}
