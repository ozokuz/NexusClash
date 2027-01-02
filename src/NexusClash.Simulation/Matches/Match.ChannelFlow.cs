using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What fills ground that burns doesn't come everywhere at once: from the moment the ground closes it runs along its channel for <see cref="BurnRecord.FlowSeconds"/>, and only what it has reached is lost. Nobody finds a way through the channel any more by then,
/// but whoever is in it can still walk out ahead of it.
/// </summary>
public sealed partial class Match
{
    /// <summary>For how long each mark that is closed has been filling, in ticks; 0 while it is open. It stops once all of it is full.</summary>
    private readonly int[] _flowTicks = new int[MapTerrain.MostMarks + 1];

    /// <summary>How many cells of its road ahead of it a Cart looks for a channel.</summary>
    private const int BankCells = 3;

    private ChannelFlow? _channelFlow;

    private ChannelFlow Flow => _channelFlow ??= new ChannelFlow(Map!.Terrain);

    private int TicksToFill => SimMath.Max(1, (GroundBurn?.FlowSeconds ?? 0) * TickRate.TicksPerSecond);

    /// <summary>The channels that are filling now, each with the share of it that is full.</summary>
    internal ValueList<GroundFlowView> GroundFlows
    {
        get
        {
            List<GroundFlowView> flows = [];
            for (int mark = 1; mark < _flowTicks.Length && GroundBurn != null; mark++)
            {
                if (_flowTicks[mark] is > 0 and int ticks && ticks < TicksToFill)
                {
                    flows.Add(new GroundFlowView(mark, ticks / (float)TicksToFill));
                }
            }

            return [.. flows];
        }
    }

    /// <summary>One tick further for every channel that fills. Returns the marks of those that weren't full before.</summary>
    private int RunFlows()
    {
        int running = 0;
        for (int mark = 1; mark < _flowTicks.Length && GroundBurn != null; mark++)
        {
            if ((_closedGround & (1 << (mark - 1))) == 0)
            {
                _flowTicks[mark] = 0;
            }
            else if (_flowTicks[mark] < TicksToFill)
            {
                _flowTicks[mark]++;
                running |= 1 << (mark - 1);
            }
        }

        return running;
    }

    /// <summary>True for a place in a channel that fills and isn't full there yet.</summary>
    internal bool IsAheadOfFlow(Vector3 place) => _closedGround != 0 && GroundBurn != null && IsGroundClosed(place)
        && Map!.Terrain.TryWorldToCell(place, out int x, out int z) && Map.Terrain.Index(x, z) is var cell && Flow.ShareAt(cell) * TicksToFill > _flowTicks[Map.Terrain.MarkAt(cell)];

    /// <summary>What a path search needs to find the way out from <paramref name="place"/> ahead of the lava; 0 anywhere else.</summary>
    private ushort WayOutOfFlow(Vector3 place) => IsAheadOfFlow(place) ? DotRecastPathfinder.OpenTo(Map!.Terrain.MarkAt(place)) : (ushort)0;

    /// <summary>True when what runs in the channels with the marks in <paramref name="running"/> has reached any of a footprint round <paramref name="center"/>.</summary>
    private bool IsFlowedOver(Vector3 center, float halfX, float halfZ, int running)
    {
        MapTerrain terrain = Map!.Terrain;
        for (float z = center.Z - halfZ + (MapTerrain.CellSize * 0.5f); z < center.Z + halfZ; z += MapTerrain.CellSize)
        {
            for (float x = center.X - halfX + (MapTerrain.CellSize * 0.5f); x < center.X + halfX; x += MapTerrain.CellSize)
            {
                if (IsFlowedOver(new Vector3(x, center.Y, z), running))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsFlowedOver(Vector3 place, int running) => Map!.Terrain.IsClosedAt(place, running) && !IsAheadOfFlow(place);

    /// <summary>Tells each Side of its people in a channel that fills soon or begins to, and who won't leave it by themselves.</summary>
    private void WarnThoseInTheWay(GroundForecast ahead, int closes)
    {
        if (GroundBurn is not BurnRecord burn)
        {
            return;
        }

        int soon = 0;
        for (int mark = 1; mark <= MapTerrain.MostMarks; mark++)
        {
            soon |= ahead.ClosesIn(mark) == burn.AlarmSeconds * TickRate.TicksPerSecond ? 1 << (mark - 1) : 0;
        }

        foreach ((int marks, int seconds) in (ReadOnlySpan<(int, int)>)[(soon, burn.AlarmSeconds), (closes, 0)])
        {
            foreach (SideId side in _sides)
            {
                List<UnitState> there = marks == 0 ? [] : _units.FindAll(unit => unit.IsAlive && unit.Side == side && !unit.IsAloft && unit.Inside.IsNone && !MindsGround(unit) && Map!.Terrain.IsClosedAt(unit.Position, marks));
                if (there.Count > 0)
                {
                    _tickEvents.Add(new UnitsInTheWay(_tick, side, there[0].Position, there.Count, seconds));
                }
            }
        }
    }

    /// <summary>True for a Cart on dry ground whose road leads into a channel that would fill before it is through: it waits on the bank. One that is in there already drives on.</summary>
    private bool WaitsOnBank(CartState cart)
    {
        if (GroundBurn == null || Map?.Terrain is not MapTerrain terrain || _roads is not RoadNetwork roads || cart.Route.Count == 0 || terrain.MarkAt(cart.Position) != 0)
        {
            return false;
        }

        int next = SimMath.Max(0, (cart.Front + 1) / 2);
        int first = next;
        while (first < cart.Route.Count && first < next + BankCells && terrain.MarkAt(roads.CenterOf(cart.Route[first])) == 0)
        {
            first++;
        }

        if (first == cart.Route.Count || terrain.MarkAt(roads.CenterOf(cart.Route[first])) is not (> 0 and int mark) || GroundAhead.ClosesIn(mark) is not (> 0 and < GroundForecast.Never and int left))
        {
            return false;
        }

        int last = first;
        while (last < cart.Route.Count && terrain.MarkAt(roads.CenterOf(cart.Route[last])) == mark)
        {
            last++;
        }

        float metres = ((last - next) * BuildGrid.CellSize) + CartState.Length;
        return TickRate.SecondsOf(left) <= (metres / (_fleet!.Rules.Speed * roads.Rules.Of(roads.At(cart.Route[first]).Kind).CartSpeed)) + Environment.TimedGround!.SpareSeconds;
    }

    private void WalkFlows(IStateWalker walker)
    {
        for (int mark = 1; mark < _flowTicks.Length && GroundBurn != null; mark++)
        {
            walker.Walk(ref _flowTicks[mark]);
        }
    }
}
