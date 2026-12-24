using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// What a Bot's Faction can field, by role: the Station for a Raw resource, the Robots that gather,
/// build and fight, and the HQ to place. Read from the Faction and its catalogue, so the Bot plays any
/// Faction; a role the Faction lacks is empty or null.
/// </summary>
internal sealed class BotRoster
{
    private readonly MatchDefinitions _definitions;
    private readonly List<DefinitionId> _stationGoods = [];
    private readonly List<int> _staffingOrder = [];
    private readonly List<RobotRecord> _fighters = [];

    public BotRoster(MatchDefinitions definitions, FactionRecord faction)
    {
        _definitions = definitions;
        Faction = faction;

        List<RobotRecord> robots = [];
        foreach (OpeningRobots opening in faction.OpeningRobots)
        {
            Add(robots, opening.Robot);
        }

        foreach (DefinitionId id in faction.Buildings)
        {
            BuildingRecord building = definitions.GetBuilding(id);
            if (building.StationGood is DefinitionId good && !_stationGoods.Contains(good))
            {
                _stationGoods.Add(good);
            }

            foreach (DefinitionId robot in building.Produces)
            {
                Add(robots, robot);
            }
        }

        foreach (DefinitionId good in faction.BotPlan.StaffFirst)
        {
            AddToStaffingOrder(_stationGoods.IndexOf(good));
        }

        for (int i = 0; i < _stationGoods.Count; i++)
        {
            AddToStaffingOrder(i);
        }

        _fighters.AddRange(robots.FindAll(IsFighter));
        RobotRecord? walker = robots.Find(robot => robot.Gathering != null) ?? robots.Find(robot => robot.CanBuild);
        WorkerInteractionReach = walker?.InteractionReach ?? 0f;
    }

    public FactionRecord Faction { get; }

    public BotPlanRecord Plan => Faction.BotPlan;

    /// <summary>The Raw resources the Faction's Stations gather, in the order it lists its Stations.</summary>
    public IReadOnlyList<DefinitionId> StationGoods => _stationGoods;

    /// <summary>The indices of <see cref="StationGoods"/> in the order their Stations get a first Worker.</summary>
    public IReadOnlyList<int> StaffingOrder => _staffingOrder;

    /// <summary>How near its Workers must stand to use something; 0 when it has none.</summary>
    public float WorkerInteractionReach { get; }

    /// <summary>The HQ it may add; null when it may only have its starting one.</summary>
    public BuildingRecord? PlaceableHq => Faction.CanPlace(Faction.Hq) ? _definitions.GetBuilding(Faction.Hq) : null;

    /// <summary>True when this is the roster of <paramref name="side"/> in <paramref name="match"/>.</summary>
    public bool IsFor(Match match, SideId side) =>
        ReferenceEquals(_definitions, match.Definitions) && ReferenceEquals(Faction, match.FactionOf(side));

    /// <summary>
    /// True for a Robot the Bot fights with: it picks targets by itself and does no other work. One
    /// that also gathers or builds is a Worker to the Bot, so that only one of its directors orders it.
    /// </summary>
    public static bool IsFighter(RobotRecord robot) => robot is { Weapon.PicksTargets: true, Gathering: null, CanBuild: false };

    /// <summary>The place of <paramref name="good"/> in <see cref="StationGoods"/>; -1 when none of its Stations gathers it.</summary>
    public int StationIndexOf(DefinitionId? good) => good is DefinitionId raw ? _stationGoods.IndexOf(raw) : -1;

    /// <summary>How much of <paramref name="good"/> the dearest of its fighters costs; 0 when none needs any.</summary>
    public int FighterCostIn(DefinitionId good)
    {
        int most = 0;
        foreach (RobotRecord fighter in _fighters)
        {
            most = SimMath.Max(most, fighter.BuildCost[good]);
        }

        return most;
    }

    /// <summary>How much of <paramref name="good"/> the largest Magazine among its fighters takes; 0 when none fires it.</summary>
    public int MagazineOf(DefinitionId good)
    {
        int most = 0;
        foreach (RobotRecord fighter in _fighters)
        {
            if (fighter.Weapon?.Magazine is MagazineRecord magazine && magazine.Good == good)
            {
                most = SimMath.Max(most, magazine.Capacity);
            }
        }

        return most;
    }

    private void Add(List<RobotRecord> robots, DefinitionId id)
    {
        if (!robots.Exists(robot => robot.Id == id))
        {
            robots.Add(_definitions.GetRobot(id));
        }
    }

    private void AddToStaffingOrder(int station)
    {
        if (station >= 0 && !_staffingOrder.Contains(station))
        {
            _staffingOrder.Add(station);
        }
    }
}
