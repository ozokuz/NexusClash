using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Sounders (<see cref="SounderRecord"/>): a crew strikes the ground, everybody hears it, and only its own Team knows what it found. What lies where comes from the Map seed alone, as
/// Storms do (<see cref="Weather.StormPlan"/>), so nobody has to keep it: only what is dug open already.
/// </summary>
public sealed partial class Match
{
    /// <summary>The squares of the Map whose Deposit is dug open.</summary>
    private readonly List<int> _dugOpen = [];

    /// <summary>What lies under each square that somebody asked about, a view too. No part of the state: it follows from the Map the match began on.</summary>
    private readonly Dictionary<(int Metres, int Cell), BuriedDeposit?> _buried = [];

    internal SounderRecord? SounderOf(BuildingState building) => Definitions.GetBuilding(building.Definition).KnowHow?.Sounder;

    /// <summary>What the crew of <paramref name="building"/> has heard under the ground so far, nearest first.</summary>
    internal IReadOnlyList<BuriedDeposit> HeardFrom(BuildingState building)
    {
        if (SounderOf(building) is not SounderRecord sounder || building.KnowHow.Strikes == 0)
        {
            return [];
        }

        float reach = building.KnowHow.Strikes * sounder.ReachPerStrike;
        Vector2 size = Map?.Size ?? Settings.MapSize;
        int columns = ColumnsOf(sounder, size);
        int rows = (int)SimMath.Ceiling(size.Y / sounder.CellMetres);
        (int left, int right) = CellsWithin(building.Position.X + (size.X * 0.5f), reach, sounder, columns);
        (int top, int bottom) = CellsWithin(building.Position.Z + (size.Y * 0.5f), reach, sounder, rows);
        List<BuriedDeposit> heard = [];
        for (int z = top; z <= bottom; z++)
        {
            for (int x = left; x <= right; x++)
            {
                if (BuriedIn(sounder, (z * columns) + x) is BuriedDeposit buried && UnitMover.FlatDistance(buried.Position, building.Position) <= reach && !_dugOpen.Contains(buried.Cell))
                {
                    heard.Add(buried);
                }
            }
        }

        return [.. heard.OrderBy(buried => UnitMover.FlatDistance(buried.Position, building.Position))];
    }

    private static (int First, int Last) CellsWithin(float at, float reach, SounderRecord sounder, int count) =>
        (SimMath.Max(0, (int)SimMath.Floor((at - reach) / sounder.CellMetres)), SimMath.Min(count - 1, (int)SimMath.Floor((at + reach) / sounder.CellMetres)));

    private static int ColumnsOf(SounderRecord sounder, Vector2 size) => (int)SimMath.Ceiling(size.X / sounder.CellMetres);

    private BuriedDeposit? BuriedIn(SounderRecord sounder, int cell)
    {
        if (!_buried.TryGetValue((sounder.CellMetres, cell), out BuriedDeposit? buried))
        {
            _buried[(sounder.CellMetres, cell)] = buried = RollGround(sounder, cell);
        }

        return buried;
    }

    /// <summary>Rolls what lies under square <paramref name="cell"/>: a Good that runs out in this world, away from what the Map began with. Only what never changes in a match may be asked here, so the Map is the one it began on: nobody finds more under a rock that is gone.</summary>
    private BuriedDeposit? RollGround(SounderRecord sounder, int cell)
    {
        DefinitionId[] goods = [.. Environment.RawResources.Select(raw => raw.Good).Where(good => Definitions.HasGood(good) && DepositKindOf(good) == DepositKind.Finite)];
        var random = MatchRandom.ForGround(Settings.MapSeed, cell);
        if (goods.Length == 0 || random.NextDouble() * 100.0 >= sounder.ChancePercent)
        {
            return null;
        }

        GeneratedMap? map = Settings.Map;
        DefinitionId good = goods[(int)(random.NextDouble() * goods.Length)];
        Vector2 size = map?.Size ?? Settings.MapSize;
        int columns = ColumnsOf(sounder, size);
        Vector2 half = Settings.ClusterDepositFootprint * 0.5f;
        float x = Within(cell % columns, half.X, size.X, random.NextDouble());
        float z = Within(cell / columns, half.Y, size.Y, random.NextDouble());
        Vector3 at = BuildGrid.SnapFootprint(new Vector3(x, 0f, z), Settings.ClusterDepositFootprint);
        at.Y = map?.Terrain.HeightAt(at) ?? 0f;
        bool isTaken = OverlapsObstacleOf(map, at, half.X, half.Y) || !LiesLevel(at, half)
            || (map != null && map.Clusters.Any(cluster => cluster.Deposits.Any(position => Overlaps(new NavFootprint(position, Settings.ClusterDepositFootprint), at, half.X, half.Y))));
        return isTaken ? null : new BuriedDeposit(cell, good, at, SimMath.Max(1, (int)(DepositYieldOf(good) * sounder.YieldShare)));

        float Within(int index, float margin, float length, double roll)
        {
            float from = (index * sounder.CellMetres) + margin;
            float to = SimMath.Min((index + 1) * sounder.CellMetres, length) - margin;
            return from + ((float)roll * SimMath.Max(0f, to - from)) - (length * 0.5f);
        }
    }

    /// <summary>True when the ground at <paramref name="at"/> has one height, so no Cliff and no ramp runs through it.</summary>
    private bool LiesLevel(Vector3 at, Vector2 half)
    {
        return Map == null || (IsAsHigh(half.X, half.Y) && IsAsHigh(-half.X, half.Y) && IsAsHigh(half.X, -half.Y) && IsAsHigh(-half.X, -half.Y));

        bool IsAsHigh(float x, float z) => SimMath.Abs(Map.Terrain.HeightAt(at + new Vector3(x, 0f, z)) - at.Y) < 0.05f;
    }

    /// <summary>One tick of a sounder: its crew digs what it was told to, else it makes the next strike.</summary>
    private void TickSounder(BuildingState building, SounderRecord sounder)
    {
        if (!building.IsOperational)
        {
            return;
        }

        KnowHowState now = building.KnowHow;
        if (now.Digs == null && now.Strikes >= sounder.Strikes)
        {
            return;
        }

        int needed = (now.Digs == null ? sounder.StrikeSeconds : sounder.DigSeconds) * TickRate.TicksPerSecond * 1000;
        now.WorkDone = SimMath.Min(needed, now.WorkDone + (int)(WorkSpeedOf(building) * 1000f));
        if (now.WorkDone < needed)
        {
            return;
        }

        if (now.Digs is int cell)
        {
            DigOpen(building, sounder, cell);
            return;
        }

        (now.WorkDone, now.Strikes) = (0, now.Strikes + 1);
        _tickEvents.Add(new GroundStruck(_tick, building.Side, building.Position, building.Id, now.Strikes, sounder.HeardWithin));
    }

    /// <summary>Digs the Deposit of <paramref name="cell"/> open, which waits for as long as something is in its place.</summary>
    private void DigOpen(BuildingState building, SounderRecord sounder, int cell)
    {
        if (BuriedIn(sounder, cell) is BuriedDeposit buried && !_dugOpen.Contains(cell))
        {
            if (!HasDepositTurn || IsUnderDeposit(buried.Position) || !IsPlaceFree(new NavFootprint(buried.Position, Settings.ClusterDepositFootprint)))
            {
                return;
            }

            _dugOpen.Add(cell);
            Fog.TeamOf(building.Side).NoteDeposit(CreateDeposit(buried.Good, buried.Position, buried.Yield));
        }

        (building.KnowHow.Digs, building.KnowHow.WorkDone) = (null, 0);
    }

    /// <summary>True when a Deposit that came during the match, by a Map event, lies over <paramref name="position"/>.</summary>
    private bool IsUnderDeposit(Vector3 position) => DepositsTouching(position, Settings.ClusterDepositFootprint.X * 0.5f, Settings.ClusterDepositFootprint.Y * 0.5f).Any(deposit => Overlaps(FootprintOf(deposit), position, Settings.ClusterDepositFootprint.X * 0.5f, Settings.ClusterDepositFootprint.Y * 0.5f));

    /// <summary>The share of the next strike or of the digging that <paramref name="building"/>'s crew has done, in percent.</summary>
    internal int SoundingPercentOf(BuildingState building, SounderRecord sounder) =>
        building.KnowHow.WorkDone / ((building.KnowHow.Digs == null ? sounder.StrikeSeconds : sounder.DigSeconds) * TickRate.TicksPerSecond * 10);

    private OrderRejection DigUp(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (HeardFrom(building!).FirstOrDefault(heard => heard.Cell == order.Value) is not BuriedDeposit buried)
        {
            return OrderRejection.NothingBuried;
        }

        if (building!.KnowHow.Digs == order.Value)
        {
            return OrderRejection.AlreadySet;
        }

        Vector2 half = Settings.ClusterDepositFootprint * 0.5f;
        if (OverlapsBuilding(buried.Position, half.X, half.Y, _ => true) || IsUnderDeposit(buried.Position))
        {
            return OrderRejection.BuiltOver;
        }

        (building.KnowHow.Digs, building.KnowHow.WorkDone) = (buried.Cell, 0);
        return OrderRejection.None;
    }
}
