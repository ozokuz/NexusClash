using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Strange places (<see cref="EnvironmentRecord.StrangePlaces"/>), where a Field Laboratory finds samples. Some are there from the start, others are left by Storms and by use. A Side knows of one once it
/// has seen it, and that somebody has been there once it has seen it since.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far apart the points are that are tried for High ground, in cells of the Map.</summary>
    private const int HighGroundStep = 4;

    /// <summary>How far outside a Glade its strange place lies, in metres.</summary>
    private const float OutsideGlade = 5f;

    /// <summary>In the order they came to be.</summary>
    private readonly List<StrangePlace> _strangePlaces = [];
    private int _strangePlacesSoFar;

    internal IReadOnlyList<StrangePlace> StrangePlaces => _strangePlaces;

    /// <summary>What the world says about <paramref name="kind"/>; null when it has none such, or nobody looks for samples in this mode.</summary>
    internal StrangePlaceRecord? StrangePlaceOf(StrangePlaceKind kind)
    {
        foreach (StrangePlaceRecord record in Mode.Research?.Samples == null ? [] : Environment.StrangePlaces)
        {
            if (record.Kind == kind)
            {
                return record;
            }
        }

        return null;
    }

    /// <summary>For staging and tests: <paramref name="position"/> is strange, if the world has that <paramref name="kind"/> and no other is close. Who sees it learns of it as of any other.</summary>
    public void StageStrangePlace(StrangePlaceKind kind, Vector3 position) => AddStrangePlace(kind, position);

    /// <summary>
    /// <paramref name="position"/> is strange from now on, unless it is close to another: a place pays once. Where there are enough that nobody has been to, the oldest is strange no more.
    /// </summary>
    private void AddStrangePlace(StrangePlaceKind kind, Vector3 position)
    {
        if (StrangePlaceOf(kind) is not StrangePlaceRecord record || _strangePlaces.Exists(other => UnitMover.FlatDistance(other.Position, position) < record.Spacing))
        {
            return;
        }

        if (_strangePlaces.Count(other => other.Kind == kind && !other.IsTaken) >= record.Most)
        {
            _strangePlaces.RemoveAt(_strangePlaces.FindIndex(other => other.Kind == kind && !other.IsTaken));
        }

        _strangePlaces.Add(new StrangePlace(++_strangePlacesSoFar, kind, position with { Y = GroundHeightAt(position) }, 0, false, 0));
    }

    /// <summary>Once a second: the first time, what is strange from the start; and who sees what.</summary>
    private void TickStrangePlaces()
    {
        if (Mode.Research?.Samples == null || Environment.StrangePlaces.Count == 0)
        {
            return;
        }

        if (_tick == TickRate.TicksPerSecond)
        {
            FindStrangePlaces();
        }

        for (int i = 0; i < _strangePlaces.Count; i++)
        {
            StrangePlace place = _strangePlaces[i];
            int seen = 0;
            foreach (SideId side in _sides)
            {
                seen |= Fog.CellAt(side, place.Position) == VisibilityState.Visible ? 1 << (int)side : 0;
            }

            _strangePlaces[i] = place with { KnownBy = place.KnownBy | seen, TakenKnownBy = place.IsTaken ? place.TakenKnownBy | seen : 0 };
        }
    }

    private void FindStrangePlaces()
    {
        if (StrangePlaceOf(StrangePlaceKind.FarDeposit) is StrangePlaceRecord deposits)
        {
            AddFurthest(deposits, _deposits.Where(deposit => deposit.PlaceGood != null).Select(deposit => deposit.Position));
        }

        if (StrangePlaceOf(StrangePlaceKind.HighGround) is StrangePlaceRecord heights && Map?.Terrain is MapTerrain { MaxLevel: > 0 } terrain)
        {
            List<Vector3> high = [];
            for (int z = 0; z < terrain.CellsZ; z += HighGroundStep)
            {
                for (int x = 0; x < terrain.CellsX; x += HighGroundStep)
                {
                    int cell = terrain.Index(x, z);
                    if (terrain.IsWalkable(cell) && !terrain.IsRamp(cell) && terrain.LevelAt(cell) > 0)
                    {
                        high.Add(terrain.CellCenter(cell));
                    }
                }
            }

            AddFurthest(heights, high);
        }
    }

    /// <summary>Those of <paramref name="places"/> are strange that are furthest from the nearest HQ, so that nobody has them at its door.</summary>
    private void AddFurthest(StrangePlaceRecord record, IEnumerable<Vector3> places)
    {
        Vector3[] hqs = [.. _buildings.Where(IsHq).Select(hq => hq.Position)];
        foreach (Vector3 place in places.OrderByDescending(place => hqs.Length == 0 ? 0f : hqs.Min(hq => UnitMover.FlatDistance(hq, place))))
        {
            if (_strangePlaces.Count(other => other.Kind == record.Kind) >= record.Most)
            {
                return;
            }

            AddStrangePlace(record.Kind, place);
        }
    }

    /// <summary>What came out of <paramref name="glade"/> lies outside the first cell of its Cover that was taken away.</summary>
    private void AddStrangeGlade(GladeState glade)
    {
        if (glade.Cuts.Count > 0)
        {
            Vector3 lane = glade.Screen.CenterOf(glade.Cuts[0]) - glade.Position;
            AddStrangePlace(StrangePlaceKind.OpenedGlade, glade.Position + (Vector3.Normalize(lane with { Y = 0f }) * ((glade.Screen.Cells / 2f * BuildGrid.CellSize) + OutsideGlade)));
        }
    }

    private void WalkStrangePlaces(IStateWalker walker)
    {
        if (Mode.Research?.Samples != null)
        {
            walker.Walk(ref _strangePlacesSoFar);
            WalkList(walker, _strangePlaces, place => StrangePlace.Walk(walker, place));
            WalkList(walker, _laboratoriesOnTheWay, carried => LaboratoryOnTheWay.Walk(walker, carried));
        }
    }
}
