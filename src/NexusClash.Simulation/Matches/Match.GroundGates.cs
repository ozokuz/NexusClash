using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>Somebody at the gate of the channel with <paramref name="Mark"/>, or on the way there, with <paramref name="TicksLeft"/> of work to shut or open it.</summary>
internal readonly record struct GateJob(int Mark, EntityId Unit, int TicksLeft);

/// <summary>
/// The gates of channels that burn (<see cref="GroundGatesRecord"/>, ADR 0058). A shut gate turns the next Storm away from its channel and into one that is open. Anybody may shut or open any of them until the Omen, and
/// each lasts for one Storm.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far from its gate an Order may point, in metres.</summary>
    private const float GatePointing = 3f;

    private readonly List<GateJob> _gateJobs = [];

    /// <summary>Where the gate of each mark stands. It follows from the Map, so it isn't walked.</summary>
    private Vector3?[]? _gatePlaces;

    /// <summary>The marks whose gates are shut now.</summary>
    private int _shutGroundGates;

    /// <summary>The last Storm that closed ground with its say in the gates, and what it closed.</summary>
    private int _floodedStorm;
    private int _flooded;

    private GroundGatesRecord? GateRules => Mode.Weather == null ? null : GroundBurn?.Gates;

    /// <summary>The marks whose gates are shut now, as a mask.</summary>
    public int ShutGates => _shutGroundGates;

    /// <summary>Where the gate of the channel with <paramref name="mark"/> stands; null where the Map has no such channel or it has no gate.</summary>
    public Vector3? GateOf(int mark) => GateRules == null ? null : (_gatePlaces ??= FindGates())[mark];

    /// <summary>
    /// The gate of a Side's own channel stands on its bank, as near to the HQ of that Side as it gets, and that of the one in the middle as near to the middle between all HQs.
    /// </summary>
    private Vector3?[] FindGates()
    {
        var gates = new Vector3?[MapTerrain.MostMarks + 1];
        MapTerrain terrain = Map!.Terrain;
        for (int mark = 1; mark <= MapTerrain.MostMarks; mark++)
        {
            int[] away = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, cell => terrain.MarkAt(cell) == mark, borderIsSource: false);
            int own = mark - ChannelsRecord.Middle - 1;
            float best = float.MaxValue;
            for (int cell = 0; cell < terrain.CellCount; cell++)
            {
                if (away[cell] is 0 or > 2 * GroundDistanceField.StraightCost || !terrain.IsWalkable(cell) || terrain.MarkAt(cell) != 0)
                {
                    continue;
                }

                Vector3 place = terrain.CellCenter(cell);
                float far = 0f;
                foreach (SideId side in _sides)
                {
                    far = own < 0 || own == (int)side ? SimMath.Max(far, UnitMover.FlatDistance(place, HqPlaceOf(side))) : far;
                }

                if (far < best)
                {
                    (best, gates[mark]) = (far, place);
                }
            }
        }

        return gates;
    }

    /// <summary>The marks that Storm number <paramref name="number"/> closes, or closed, with <paramref name="flood"/>: what is open in place of what is shut, and everything when nothing is open.</summary>
    private int FloodedIn(int number, FloodRecord flood)
    {
        if (GateRules == null)
        {
            return flood.Closed;
        }

        if (number <= _floodedStorm)
        {
            return number == _floodedStorm ? _flooded : flood.Closed;
        }

        if (_shutGroundGates == 0 || number != _weather!.Number)
        {
            return flood.Closed;
        }

        int every = 0;
        for (int mark = 1; mark <= MapTerrain.MostMarks; mark++)
        {
            every |= GateOf(mark) != null ? 1 << (mark - 1) : 0;
        }

        int open = every & ~_shutGroundGates;
        return open == 0 ? every : (flood.Closed & open) != 0 ? flood.Closed & open : open;
    }

    /// <summary>The Storm takes its channels as the gates stand, and opens all of them.</summary>
    private void TickGroundGates()
    {
        if (GateRules is not GroundGatesRecord rules)
        {
            return;
        }

        if (IsStormOn && _floodedStorm != _weather!.Number)
        {
            _flooded = FloodOf(StormNow) is FloodRecord flood ? FloodedIn(_weather.Number, flood) : 0;
            (_floodedStorm, _shutGroundGates) = (_weather.Number, 0);
        }

        if (!MayMoveGates)
        {
            _gateJobs.Clear();
        }

        for (int i = _gateJobs.Count - 1; i >= 0; i--)
        {
            GateJob job = _gateJobs[i];
            Vector3 gate = GateOf(job.Mark)!.Value;
            if (!_unitsById.TryGetValue(job.Unit, out UnitState? unit) || !unit.IsAlive || UnitMover.FlatDistance(unit.Mover.IsMoving ? unit.Mover.Destination : unit.Position, gate) > rules.Reach)
            {
                _gateJobs.RemoveAt(i);
                continue;
            }

            if (UnitMover.FlatDistance(unit.Position, gate) > rules.Reach)
            {
                continue;
            }

            _gateJobs[i] = job with { TicksLeft = job.TicksLeft - 1 };
            if (job.TicksLeft <= 1)
            {
                _gateJobs.RemoveAll(other => other.Mark == job.Mark);
                MoveGate(rules, unit.Side, job.Mark, gate);
                break;
            }
        }
    }

    /// <summary>False from the Omen on, so that what it shows is what comes.</summary>
    private bool MayMoveGates => Weather is { Phase: WeatherPhase.Calm };

    private void MoveGate(GroundGatesRecord rules, SideId side, int mark, Vector3 gate)
    {
        int bit = 1 << (mark - 1);
        bool shuts = (_shutGroundGates & bit) == 0;
        if (shuts && !Goods.TryCharge(side, GoodsContext.SideWide, rules.Cost))
        {
            return;
        }

        _shutGroundGates ^= bit;
        _tickEvents.Add(new GateMoved(_tick, side, gate, mark, shuts));
    }

    private OrderOutcome SubmitMoveGate(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        int mark = 0;
        for (int each = 1; each <= MapTerrain.MostMarks && mark == 0; each++)
        {
            mark = GateOf(each) is Vector3 place && UnitMover.FlatDistance(place, order.Point) <= GatePointing ? each : 0;
        }

        if (rejection == OrderRejection.None)
        {
            rejection = mark == 0 ? OrderRejection.InvalidOrder : !MayMoveGates ? OrderRejection.TooLateForGate
                : (_shutGroundGates & (1 << (mark - 1))) == 0 && !Goods.Available(issuer, GoodsContext.SideWide).Covers(GateRules!.Cost) ? OrderRejection.NotAffordable
                : OrderRejection.None;
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        Vector3 gate = GateOf(mark)!.Value;
        foreach (UnitState unit in units)
        {
            Vector3[]? path = UnitMover.FlatDistance(unit.Position, gate) <= GateRules!.Reach ? [] : FindPath(unit.Position, gate, ClosedTo(unit));
            if (path == null)
            {
                AcceptReplacing(tally, unit, OrderRejection.DestinationUnreachable);
                continue;
            }

            ClearOrders(unit);
            WalkPlanned(unit, gate, path.Length == 0 ? null : path);
            _gateJobs.RemoveAll(job => job.Unit == unit.Id);
            _gateJobs.Add(new GateJob(mark, unit.Id, GateRules.Seconds * TickRate.TicksPerSecond));
            AcceptReplacing(tally, unit, OrderRejection.None);
        }

        return tally.Outcome();
    }

    private void WalkGates(IStateWalker walker)
    {
        if (GateRules == null)
        {
            return;
        }

        walker.Walk(ref _shutGroundGates);
        walker.Walk(ref _floodedStorm);
        walker.Walk(ref _flooded);
        WalkList(walker, _gateJobs, job =>
        {
            (int mark, EntityId unit, int left) = job;
            walker.Walk(ref mark);
            unit = CartState.WalkId(walker, unit);
            walker.Walk(ref left);
            return new GateJob(mark, unit, left);
        });
    }
}
