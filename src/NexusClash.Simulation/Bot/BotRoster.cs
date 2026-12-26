using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// What a Bot's Faction can field, by role: the Station for a Raw resource, the Units that gather,
/// build and fight, and the HQ to place. Read from the Faction and its catalogue, so the Bot plays any
/// Faction; a role the Faction lacks is empty or null.
/// </summary>
internal sealed class BotRoster
{
    private readonly MatchDefinitions _definitions;
    private readonly List<DefinitionId> _stationGoods = [];
    private readonly List<DefinitionId> _goodsAroundDeposits = [];
    private readonly List<int> _staffingOrder = [];
    private readonly List<UnitRecord> _fighters = [];

    /// <summary>What each way to a fighter costs: its build cost, or the training that makes a Worker one.</summary>
    private readonly List<GoodAmounts> _fighterCosts = [];

    /// <param name="heroPick">Picks the Hero the Bot plays, of those its Faction has: the same number, the same Hero.</param>
    public BotRoster(MatchDefinitions definitions, FactionRecord faction, uint heroPick)
    {
        _definitions = definitions;
        Faction = faction;

        List<BuildingRecord> heroHomes = [];
        List<UnitRecord> units = [];
        foreach (OpeningUnits opening in faction.OpeningUnits)
        {
            Add(units, opening.Unit);
        }

        AddUnitsOf(units, definitions.GetBuilding(faction.Hq));
        foreach (DefinitionId id in faction.Buildings)
        {
            BuildingRecord building = definitions.GetBuilding(id);
            if (building.StationGood is DefinitionId good && !_stationGoods.Contains(good))
            {
                _stationGoods.Add(good);
                if (building.GathersAroundDeposits)
                {
                    _goodsAroundDeposits.Add(good);
                }
            }

            if (building is { Housing: > 0, IsHq: false })
            {
                HousingToAdd ??= building;
            }

            if (building.HeroHome != null)
            {
                heroHomes.Add(building);
            }

            AddUnitsOf(units, building);
        }

        HeroHome = heroHomes.Count > 0 ? heroHomes[(int)(heroPick % (uint)heroHomes.Count)] : null;

        // Before the Retrained ones join: nobody pays the build cost of those.
        _fighterCosts.AddRange(units.FindAll(IsFighter).ConvertAll(fighter => fighter.BuildCost));
        foreach (DefinitionId id in faction.Buildings)
        {
            foreach (RetrainRecord change in definitions.GetBuilding(id).Retrains)
            {
                Add(units, change.From);
                Add(units, change.To);
                if (IsFighter(definitions.GetUnit(change.To)))
                {
                    _fighterCosts.Add(change.Cost);
                }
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

        _fighters.AddRange(units.FindAll(IsFighter));
        UnitRecord? walker = units.Find(unit => unit.Gathering != null) ?? units.Find(unit => unit.CanBuild);
        WorkerInteractionReach = walker?.InteractionReach ?? 0f;
    }

    public FactionRecord Faction { get; }

    public BotPlanRecord Plan => Faction.BotPlan;

    /// <summary>The Goods the Faction's Stations gather, in the order it lists its Stations.</summary>
    public IReadOnlyList<DefinitionId> StationGoods => _stationGoods;

    /// <summary>The indices of <see cref="StationGoods"/> in the order their Stations get a first Worker.</summary>
    public IReadOnlyList<int> StaffingOrder => _staffingOrder;

    /// <summary>How near its Workers must stand to use something; 0 when it has none.</summary>
    public float WorkerInteractionReach { get; }

    /// <summary>The HQ it may add; null when it may only have its starting one.</summary>
    public BuildingRecord? PlaceableHq => Faction.CanPlace(Faction.Hq) ? _definitions.GetBuilding(Faction.Hq) : null;

    /// <summary>The first building it may add for Housing, apart from an HQ; null when it has none.</summary>
    public BuildingRecord? HousingToAdd { get; }

    /// <summary>The Hero building the Bot builds, one of its Faction's; null when that has none.</summary>
    public BuildingRecord? HeroHome { get; }

    /// <summary>True when this is the roster of <paramref name="side"/> in <paramref name="match"/>.</summary>
    public bool IsFor(Match match, SideId side) =>
        ReferenceEquals(_definitions, match.Definitions) && ReferenceEquals(Faction, match.FactionOf(side));

    /// <summary>
    /// True for a Unit the Bot fights with: a Combat unit, with a weapon or without, that does no other work. A Hero has its own director. One
    /// that also gathers or builds is a Worker to the Bot, and one that steals a thief, so that only one of its directors orders it.
    /// </summary>
    public static bool IsFighter(UnitRecord unit) => unit is { IsCombatUnit: true, Gathering: null, CanBuild: false, Stealing: null or { GoesBack: false } };

    /// <summary>True for a Unit the Bot steals with (<see cref="BotThiefDirector"/>).</summary>
    public static bool IsThief(UnitRecord unit) => unit.Stealing is { GoesBack: true };

    /// <summary>The place of <paramref name="good"/> in <see cref="StationGoods"/>; -1 when none of its Stations gathers it.</summary>
    public int StationIndexOf(DefinitionId? good) => good is DefinitionId raw ? _stationGoods.IndexOf(raw) : -1;

    /// <summary>True when the Faction's Station for <paramref name="good"/> gathers at a Deposit of <paramref name="depositGood"/>.</summary>
    public bool GathersAt(DefinitionId good, DefinitionId depositGood) => good == depositGood || GathersAroundDeposits(good);

    /// <summary>True when the Faction's Station for <paramref name="good"/> gathers around any Deposit and leaves its Yield alone.</summary>
    public bool GathersAroundDeposits(DefinitionId good) => _goodsAroundDeposits.Contains(good);

    /// <summary>What each way to a fighter costs.</summary>
    public IReadOnlyList<GoodAmounts> FighterCosts => _fighterCosts;

    /// <summary>How much of <paramref name="good"/> the dearest of its fighters costs; 0 when none needs any.</summary>
    public int FighterCostIn(DefinitionId good)
    {
        int most = 0;
        foreach (GoodAmounts cost in _fighterCosts)
        {
            most = SimMath.Max(most, cost[good]);
        }

        return most;
    }

    /// <summary>How much of <paramref name="good"/> the largest Magazine among its fighters takes; 0 when none fires it.</summary>
    public int MagazineOf(DefinitionId good)
    {
        int most = 0;
        foreach (UnitRecord fighter in _fighters)
        {
            if (fighter.Weapon?.Magazine is MagazineRecord magazine && magazine.Good == good)
            {
                most = SimMath.Max(most, magazine.Capacity);
            }
        }

        return most;
    }

    /// <summary>Adds the Units <paramref name="building"/> produces and the one it brings.</summary>
    private void AddUnitsOf(List<UnitRecord> units, BuildingRecord building)
    {
        foreach (DefinitionId unit in building.Produces)
        {
            Add(units, unit);
        }

        if (building.Arrivals is ArrivalRecord arrivals)
        {
            Add(units, arrivals.Unit);
        }
    }

    private void Add(List<UnitRecord> units, DefinitionId id)
    {
        if (!units.Exists(unit => unit.Id == id))
        {
            units.Add(_definitions.GetUnit(id));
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
