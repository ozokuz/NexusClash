using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Sends somebody along the way of a road that can't be laid yet. Who lays roads at once needs the ground in sight, and half-way to a far building nobody stands: one stretch
/// would be missing for good, and nothing be carried there.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>How long the scout goes on without any new stretch of road: it may never get to where it is sent.</summary>
    private const int RoadScoutSeconds = 60;

    /// <summary>How long nobody looks along a way after that.</summary>
    private const int RoadScoutRestSeconds = 120;

    private EntityId _roadScout;
    private long _roadScoutSince;
    private long _roadScoutUntil;
    private long _roadScoutRests;

    /// <summary>True for the Worker that looks where a road is to lie. It stays one until the next look finds nothing hidden any more.</summary>
    private bool IsRoadScout(BotWorld w, EntityId unit) => unit == _roadScout && w.Match.Tick < _roadScoutUntil && w.Unit(unit) is { IsAlive: true, Hurt: null };

    /// <summary>Sends the scout to the first place along <paramref name="way"/> that is out of sight; to one way at a time.</summary>
    private void LookAlongTheWay(BotWorld w, RoadNetwork roads, IReadOnlyList<(int X, int Z)> way, bool isLonger)
    {
        long untilNextLook = w.Match.Tick + ((RoadLookSeconds + 1) * TickRate.TicksPerSecond);
        if (w.Match.Tick < _roadScoutRests || _roadScoutUntil == untilNextLook || FirstHiddenOn(w, roads, way) is not Vector3 hidden)
        {
            return;
        }

        if (!IsRoadScout(w, _roadScout))
        {
            // One that has nothing to do, or else the nearest that gathers.
            _roadScout = (FreeForRoads(w).FirstOrDefault(unit => unit.CanWork) ?? _gatheringWorkersBuffer.Where(unit => unit is { IsAlive: true, CanWork: true }).OrderBy(unit => unit.Gathering is { HasCargo: true })
                .ThenBy(unit => BotWorld.HorizontalSqrDistance(unit.Position, hidden)).FirstOrDefault())?.Id ?? EntityId.None;
            _roadScoutSince = w.Match.Tick;
        }

        _roadScoutSince = isLonger ? w.Match.Tick : _roadScoutSince;
        if (w.Match.Tick - _roadScoutSince >= RoadScoutSeconds * TickRate.TicksPerSecond)
        {
            _roadScoutRests = w.Match.Tick + (RoadScoutRestSeconds * TickRate.TicksPerSecond);
        }
        else if (!_roadScout.IsNone && w.Move(_roadScout, hidden, 1f).Applied)
        {
            _roadScoutUntil = untilNextLook;
        }
    }

    /// <summary>Those with nothing to do, and then those kept to haul who wait: as long as a road is missing there may be nothing to haul.</summary>
    private IEnumerable<UnitState> FreeForRoads(BotWorld w) => _idleWorkersBuffer.Concat(_haulersBuffer.Where(unit => w.Match.Stores?.HaulOf(unit.Id) == null))
        .Where(unit => unit is { IsAlive: true, Builder: not null, Gathering.HasCargo: false } && w.Match.RoadWorkOf(unit.Id) == null);

    /// <summary>The first place on <paramref name="way"/> without a road or a plan for one that nobody sees now, as an Order for a road there takes it.</summary>
    private static Vector3? FirstHiddenOn(BotWorld w, RoadNetwork roads, IReadOnlyList<(int X, int Z)> way)
    {
        if (!w.Match.Fog.Enabled)
        {
            return null;
        }

        TeamFog known = w.Match.Fog.TeamOf(w.Side);
        for (int i = 1; i < way.Count; i++)
        {
            foreach (int cell in RoadGround.CellsBetween(w.Match.BuildGrid, way[i - 1], way[i], xFirst: true))
            {
                if (known.Cells[cell] != VisibilityState.Visible && !roads.PlansOf(w.Side).ContainsKey(cell) && new RoadCell(roads.SeenBy(known.Team.Index)[cell]).Kind == RoadKind.None)
                {
                    return roads.CenterOf(cell);
                }
            }
        }

        return null;
    }
}
