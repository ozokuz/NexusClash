using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Power;

/// <summary>
/// The Pylons of one Side with what hangs on them, in islands. It holds only what follows from where the buildings stand and which Pylons
/// work, so it is worked out anew when one of those changes and is no part of the state. Everything in it goes by place and nothing by entity id:
/// two Sides that build the same network in another order have the same. What drives others without wires has an island with them for itself.
/// </summary>
internal sealed class PowerNetwork
{
    private readonly List<(BuildingState Building, bool Works)> _wired = [];
    private readonly List<(BuildingState Building, bool Works)> _drives = [];
    private readonly Func<BuildingState, bool> _makesPower;
    private readonly Dictionary<EntityId, PowerIsland> _byBuilding = [];
    private readonly List<PowerNode> _nodes = [];
    private readonly int[] _islandOf;

    /// <param name="buildings">Every live building of the Side.</param>
    /// <param name="useOf">What a building uses; an amount of 0 for one that uses nothing.</param>
    /// <param name="makesPower">Whether a drive works now.</param>
    /// <param name="relic">What makes power in one of those buildings beside whatever that is; null for nothing.</param>
    public PowerNetwork(IEnumerable<BuildingState> buildings, MatchDefinitions definitions, Func<BuildingState, PowerUseRecord> useOf, Func<BuildingState, bool> makesPower, RelicSource? relic = null)
    {
        Relic = relic;
        _makesPower = makesPower;
        List<(PowerGround Ground, BuildingState Building, BuildingPowerRecord? Power)> placed = [];
        foreach (BuildingState building in buildings)
        {
            BuildingPowerRecord? power = definitions.GetBuilding(building.Definition).Power;
            if (building.Id == relic?.Building)
            {
                int reach = relic.Value.Reach;
                power = (power ?? new BuildingPowerRecord()) with { WireReach = SimMath.Max(power?.WireReach ?? 0, reach), FeedReach = SimMath.Max(power?.FeedReach ?? 0, reach) };
            }

            if (power != null || useOf(building).Amount > 0)
            {
                placed.Add((PowerGround.Of(building.Position, building.Footprint), building, power));
            }
        }

        placed.Sort(static (a, b) => a.Ground.CompareTo(b.Ground));
        foreach ((PowerGround ground, BuildingState building, BuildingPowerRecord? power) in placed)
        {
            if (power is { HasWires: true })
            {
                _wired.Add((building, building.IsStanding));
                if (building.IsStanding)
                {
                    _nodes.Add(new PowerNode(ground, power.WireReach, power.FeedReach));
                }
            }
        }

        _islandOf = PowerWires.IslandsOf(_nodes);
        foreach (int number in _islandOf)
        {
            if (number == Islands.Count)
            {
                Islands.Add(new PowerIsland());
            }
        }

        foreach ((PowerGround ground, BuildingState building, BuildingPowerRecord? power) in placed)
        {
            if (power?.Drive is DriveRecord drive)
            {
                Drive(building, drive, ground, placed, useOf);
            }
        }

        foreach ((PowerGround ground, BuildingState building, BuildingPowerRecord? power) in placed)
        {
            if (_byBuilding.ContainsKey(building.Id))
            {
                continue;
            }

            PowerIsland? island = IslandAt(ground);
            if (island != null)
            {
                _byBuilding.Add(building.Id, island);
            }

            if (island != null && building.Id == relic?.Building)
            {
                island.FromRelic = relic.Value.Makes;
            }

            if (useOf(building) is { Amount: > 0 })
            {
                (island?.Users ?? CutOff).Add(building);
            }

            if (power is { Makes: > 0 })
            {
                island?.Makers.Add((building, power.Makes));
            }

            if (power is { Stores: > 0 })
            {
                island?.Stores.Add((building, power.Stores * TickRate.TicksPerSecond));
            }
        }
    }

    /// <summary>What made power in it when it was worked out.</summary>
    public RelicSource? Relic { get; }

    /// <summary>Gives <paramref name="drive"/> an island of its own with the buildings it drives now: the nearest that use power and that none before it drives.</summary>
    private void Drive(
        BuildingState drive, DriveRecord rule, PowerGround ground, List<(PowerGround Ground, BuildingState Building, BuildingPowerRecord? Power)> placed, Func<BuildingState, PowerUseRecord> useOf)
    {
        PowerIsland island = new() { Drive = drive };
        Islands.Add(island);
        _byBuilding.Add(drive.Id, island);
        bool works = _makesPower(drive);
        _drives.Add((drive, works));
        if (!works)
        {
            return;
        }

        List<(long Gap, BuildingState Building)> near = [];
        foreach ((PowerGround other, BuildingState building, _) in placed)
        {
            if (!_byBuilding.ContainsKey(building.Id) && useOf(building).Amount > 0 && ground.IsWithin(other, rule.ReachCells))
            {
                near.Add((ground.GapTo(other), building));
            }
        }

        // A stable sort: those as far away go by place, as they were.
        foreach ((long _, BuildingState building) in near.OrderBy(static each => each.Gap).Take(rule.MaxDriven > 0 ? rule.MaxDriven : near.Count))
        {
            _byBuilding.Add(building.Id, island);
            island.Users.Add(building);
        }
    }

    /// <summary>The parts that hang together.</summary>
    public List<PowerIsland> Islands { get; } = [];

    /// <summary>What wants power and stands near no working Pylon.</summary>
    public List<BuildingState> CutOff { get; } = [];

    /// <summary>The island <paramref name="building"/> hangs on; null for none.</summary>
    public PowerIsland? IslandOf(EntityId building) => _byBuilding.GetValueOrDefault(building);

    /// <summary>The island that feeds whatever stands on <paramref name="ground"/>; null where no Pylon reaches.</summary>
    public PowerIsland? IslandAt(PowerGround ground) => PowerWires.FeederOf(ground, _nodes) is >= 0 and int feeder ? Islands[_islandOf[feeder]] : null;

    /// <summary>False once a Pylon began or stopped to work, as this no longer says what hangs together.</summary>
    public bool IsCurrent
    {
        get
        {
            foreach ((BuildingState building, bool works) in _wired)
            {
                if (building.IsStanding != works)
                {
                    return false;
                }
            }

            foreach ((BuildingState drive, bool works) in _drives)
            {
                if (_makesPower(drive) != works)
                {
                    return false;
                }
            }

            return true;
        }
    }
}

/// <summary>A part of a network that hangs together: it lives from what it has. Each list goes by place.</summary>
internal sealed class PowerIsland
{
    /// <summary>What drives everything in it without wires; null for a part that hangs on Pylons.</summary>
    public BuildingState? Drive { get; init; }

    /// <summary>What makes power, and how much while it does.</summary>
    public List<(BuildingState Building, int Makes)> Makers { get; } = [];

    /// <summary>The Accumulators, and how much each holds: units of power for one tick.</summary>
    public List<(BuildingState Building, int Room)> Stores { get; } = [];

    public List<BuildingState> Users { get; } = [];

    /// <summary>What a Relic makes for it.</summary>
    public int FromRelic { get; set; }

    /// <summary>What views last showed of it, and at which tick (<see cref="Match.ShownBalanceOf"/>): many buildings show the same island. Nothing in play reads it.</summary>
    public (long At, PowerBalance Balance)? Shown { get; set; }
}

/// <summary>A Relic that makes power in <paramref name="Building"/>, which feeds and carries it as far as <paramref name="Reach"/> cells.</summary>
internal readonly record struct RelicSource(EntityId Building, int Makes, int Reach);

/// <summary>What each circuit gets of what it wants, in thousandths.</summary>
internal readonly record struct PowerShares(int Vital, int Work, int Rest);

/// <summary>What an island, or a whole Side, makes, wants and uses this tick, and how much its Accumulators hold. <see cref="Shares"/> is what each circuit gets of what it wants, in thousandths.</summary>
internal readonly record struct PowerBalance(long Made, long Wanted, long Used, long Stored, long Room, PowerShares Shares)
{
    public int ShareOf(PowerCircuit circuit) => circuit switch
    {
        PowerCircuit.Vital => Shares.Vital,
        PowerCircuit.Work => Shares.Work,
        _ => Shares.Rest,
    };

    /// <summary>
    /// Shares out what there is: Vital first, then Work, then Rest. A circuit that can't have all it wants gets the same share of it everywhere,
    /// and the ones after it get nothing.
    /// </summary>
    public static PowerBalance Of(long made, long stored, long room, long vital, long work, long rest)
    {
        long left = made + stored;
        int vitalShare = Serve(vital, ref left);
        int workShare = Serve(work, ref left);
        int restShare = Serve(rest, ref left);
        return new PowerBalance(made, vital + work + rest, made + stored - left, stored, room, new PowerShares(vitalShare, workShare, restShare));
    }

    private static int Serve(long wanted, ref long left)
    {
        if (left <= 0)
        {
            return 0;
        }

        if (left >= wanted)
        {
            left -= wanted;
            return PowerState.Full;
        }

        int share = (int)(left * PowerState.Full / wanted);
        left = 0;
        return share;
    }
}
