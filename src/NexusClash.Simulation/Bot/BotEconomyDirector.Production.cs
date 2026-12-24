using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Bot;

/// <summary>Keeps the Bot's Robot Factories busy: Workers first, up to what its Stations need, then fighters.</summary>
internal sealed partial class BotEconomyDirector
{
    public void TickRobotProduction(BotWorld w, bool hasFullReserve)
    {
        BotTuningRecord tuning = w.Tuning;
        if (w.Match.RobotCountOf(w.Side) >= w.Roster.Faction.RobotCap)
        {
            return;
        }

        int activeStationTypes = CountStations();
        int desiredWorkers = IsOpeningComplete && hasFullReserve
            ? SimMath.Max(tuning.PostOpeningDesiredWorkersMin, activeStationTypes * 2)
            : SimMath.Max(tuning.OpeningDesiredWorkersMin, activeStationTypes);
        desiredWorkers = SimMath.Min(desiredWorkers, tuning.MaxDesiredWorkers);

        foreach (BuildingState b in w.Buildings)
        {
            if (!b.IsOperational || b.RobotFactory is not RobotFactoryState factory)
            {
                continue;
            }

            if (factory.HasActiveBuild || factory.Waiting.Count > 0)
            {
                continue;
            }

            if (PickRobotToBuild(w, w.Match.Definitions.GetBuilding(b.Definition), desiredWorkers) is RobotRecord next)
            {
                w.EnqueueRobot(b, next.Id);
            }
        }
    }

    /// <summary>
    /// What <paramref name="factory"/> should make next, of what it can: a builder when the Side has
    /// none, a gatherer while it has fewer than <paramref name="desiredWorkers"/>, else a fighter. Null
    /// when it makes none of those.
    /// </summary>
    private RobotRecord? PickRobotToBuild(BotWorld w, BuildingRecord factory, int desiredWorkers)
    {
        if (desiredWorkers > 0 && FirstProduced(w, factory, robot => robot.CanBuild) is RobotRecord builder
            && w.CountRobotsAndQueued(robot => robot.CanBuild) == 0)
        {
            return builder;
        }

        if (PickGatherer(w, factory) is RobotRecord gatherer && w.CountRobotsAndQueued(robot => robot.Gathering != null) < desiredWorkers)
        {
            return gatherer;
        }

        return PickFighter(w, factory);
    }

    /// <summary>
    /// A gatherer for the Raw resource with the fewest Workers of those <paramref name="factory"/>'s
    /// Robots gather, where the Side has a Station; else the first gatherer it makes.
    /// </summary>
    private RobotRecord? PickGatherer(BotWorld w, BuildingRecord factory)
    {
        RobotRecord? best = null;
        int fewest = int.MaxValue;
        foreach (int station in w.Roster.StaffingOrder)
        {
            if (_stations[station] != null && _staff[station] < fewest
                && FirstProduced(w, factory, robot => Gathers(w, robot, station)) is RobotRecord gatherer)
            {
                best = gatherer;
                fewest = _staff[station];
            }
        }

        return best ?? FirstProduced(w, factory, robot => robot.Gathering != null);
    }

    /// <summary>The fighter <paramref name="factory"/> makes that the Side has fewest of, the first of equals.</summary>
    private static RobotRecord? PickFighter(BotWorld w, BuildingRecord factory)
    {
        RobotRecord? best = null;
        int fewest = int.MaxValue;
        foreach (DefinitionId id in factory.Produces)
        {
            RobotRecord robot = w.Match.Definitions.GetRobot(id);
            if (BotRoster.IsFighter(robot) && w.CountRobotsAndQueued(other => other.Id == id) is int count && count < fewest)
            {
                best = robot;
                fewest = count;
            }
        }

        return best;
    }

    private static RobotRecord? FirstProduced(BotWorld w, BuildingRecord factory, System.Func<RobotRecord, bool> fits)
    {
        foreach (DefinitionId id in factory.Produces)
        {
            RobotRecord robot = w.Match.Definitions.GetRobot(id);
            if (fits(robot))
            {
                return robot;
            }
        }

        return null;
    }

    private static bool IsWorker(RobotRecord robot) => robot.Gathering != null || robot.CanBuild;
}
