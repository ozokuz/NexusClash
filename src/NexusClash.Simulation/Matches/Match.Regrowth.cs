using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// How the pieces of a fill come back that do (<see cref="FillReturn"/>), in a Match mode whose Deposits grow: never on a path in use. The time of a stump starts again whenever
/// anybody on foot passes it, of whatever Side and neutral ones too, but not who is in the air. Before the end of it a shoot shows. What keeps the place free for good,
/// such as a road or a stake, lets no shoot up. Nor does one come up, or a piece come back, that would shut anybody in: then the whole time starts again.
/// For those that only a Storm brings the time stands still between the Storms, until a shoot is up.
/// </summary>
public sealed partial class Match
{
    /// <summary>Every Unit is looked at once in this many ticks. In between nobody gets past a stump.</summary>
    private const int PassingTicks = 5;

    /// <summary>For how many stumps a tick looks at the ways round them. When many fell together the others wait: at least one of those before them is through with every look.</summary>
    private const int MostLooksAtWays = 6;

    /// <summary>The stumps that have a shoot or may get one in this tick. Only of use within it.</summary>
    private readonly List<DepositState> _dueStumps = [];

    /// <summary>Starts from those who walk, not from the stumps, of which there may be thousands.</summary>
    private void PassStumps()
    {
        if (!HasFills)
        {
            return;
        }

        foreach (UnitState unit in _units)
        {
            if ((_tick + unit.Id.Value) % PassingTicks == 0 && unit.IsAlive && !unit.IsAloft)
            {
                _deposits.PassStumps(unit.Position);
            }
        }
    }

    /// <summary>In entity-id order, looks at each of the due stumps once a second, so that those that fell together don't all look in the same tick.</summary>
    private void TickStumps(DepositGrowthRecord growth)
    {
        // One a tick comes back at most: they are in no hurry, and each has a part of the navmesh made anew.
        bool hasReturned = false;
        int looks = 0;
        foreach (DepositState stump in _dueStumps)
        {
            if ((_tick + stump.Id.Value) % TickRate.TicksPerSecond != 0)
            {
                continue;
            }

            NavFootprint place = FootprintOf(stump);
            bool hasShoot = stump.Youth == DepositYouth.Shoot;
            if (IsKeptFree(place) || HasPileOn(place))
            {
                if (hasShoot)
                {
                    stump.LoseShoot(growth);
                }

                continue;
            }

            if ((hasShoot && !(stump.IsShootDue && HasDepositTurn && !hasReturned)) || looks == MostLooksAtWays || IsAnybodyOn(place))
            {
                continue;
            }

            looks++;
            if (!IsInTheOpen(place))
            {
                if (!MaySearchWays())
                {
                    continue;
                }

                if (ShutsAnybodyIn(place))
                {
                    stump.StartReturnAgain(growth);
                    continue;
                }
            }

            if (hasShoot)
            {
                Return(stump, growth);
                hasReturned = true;
            }
            else
            {
                stump.PutOutShoot();
            }
        }
    }

    private bool HasPileOn(NavFootprint place) =>
        _piles.Exists(pile => SimMath.Abs(pile.Position.X - place.Center.X) <= place.Size.X * 0.5f && SimMath.Abs(pile.Position.Z - place.Center.Z) <= place.Size.Y * 0.5f);

    /// <summary>True when a piece on <paramref name="place"/> shuts nobody in because one can walk round it. Beside Rail-bed, which nobody can cross, it takes a search.</summary>
    private bool IsInTheOpen(NavFootprint place) =>
        !(_roads is { Count: > 0 } roads && RoadGround.CellsUnder(BuildGrid, place, WalkingGround.RoundReach).Any(cell => roads.At(cell).IsBarrier)) && CanWalkRound(place);

    /// <summary>True when something solid on <paramref name="place"/> would close the last way out into the open for a Unit or a building, so also the last one between two HQs.</summary>
    private bool ShutsAnybodyIn(NavFootprint place) => new WalkingGround(GroundCorners, Pathfinder.Footprints.Values).ShutsAnyIn(place, [.. BuildingsAndUnits()]);

    /// <summary>The ground of every building, and the cell each Unit stands on.</summary>
    private IEnumerable<NavFootprint> BuildingsAndUnits()
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && building.IsSolid)
            {
                yield return building.NavFootprint;
            }
        }

        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && BuildGrid.TryCellAt(unit.Position, out int x, out int z))
            {
                yield return new NavFootprint(BuildGrid.CellCenter(x, z), new Vector2(BuildGrid.CellSize));
            }
        }
    }
}
