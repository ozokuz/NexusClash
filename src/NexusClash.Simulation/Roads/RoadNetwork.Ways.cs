using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Roads;

/// <summary>Ways over the roads: whether two places are joined for people on foot, and the quickest ways for them and for Carts.</summary>
public sealed partial class RoadNetwork
{
    /// <summary>Which roads belong together for people on foot, from 1; 0 for a cell that isn't for them.</summary>
    private readonly int[] _labels;
    private readonly Dictionary<EntityDoor, int[]> _doors = [];
    private readonly RoadSearch _search;
    private bool _areLabelsOld = true;

    private readonly record struct EntityDoor(Vector3 Center, Vector2 Size);

    /// <summary>True when a road that people can walk leads from <paramref name="from"/> to <paramref name="to"/>, or they stand so close that none is needed.</summary>
    public bool Joins(NavFootprint from, NavFootprint to)
    {
        float gapX = SimMath.Abs(from.Center.X - to.Center.X) - ((from.Size.X + to.Size.X) * 0.5f);
        float gapZ = SimMath.Abs(from.Center.Z - to.Center.Z) - ((from.Size.Y + to.Size.Y) * 0.5f);
        if (SimMath.Max(gapX, gapZ) <= 2f * Rules.DoorReach)
        {
            return true;
        }

        int[] there = LabelsAt(to);
        foreach (int label in LabelsAt(from))
        {
            if (Array.IndexOf(there, label) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The cells with a road that lead to a building on <paramref name="footprint"/>: those within <see cref="Definitions.RoadsRecord.DoorReach"/> of it, row by row.</summary>
    public List<int> DoorsOf(NavFootprint footprint)
    {
        List<int> doors = [];
        foreach (int cell in RoadGround.CellsUnder(Grid, footprint, Rules.DoorReach))
        {
            if (_codes[cell] != 0)
            {
                doors.Add(cell);
            }
        }

        return doors;
    }

    /// <summary>
    /// The quickest way for a Cart over roads and Rail-beds from any of <paramref name="from"/> to any of <paramref name="to"/>, cell by cell
    /// into <paramref name="route"/>; false when there is none. It goes straight on over crossings, and through none of the cells <paramref name="shut"/>.
    /// </summary>
    public bool TryFindRoute(IReadOnlyList<int> from, IReadOnlyList<int> to, List<int> route, int avoid = -1, IReadOnlySet<int>? shut = null)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        ArgumentNullException.ThrowIfNull(route);
        route.Clear();
        return Count > 0 && _search.TryFindCartRoute(from, to, route, avoid, shut);
    }

    /// <summary>
    /// The part of a walk from <paramref name="from"/> to <paramref name="to"/> that goes over roads, when that takes less than
    /// <paramref name="direct"/>: where it gets on, turns and gets off. Times count as metres at full speed on open ground; off the
    /// road the way is taken to be straight. Empty when no road helps. It keeps off the cells <paramref name="shut"/>.
    /// </summary>
    internal IReadOnlyList<int> WalkOver(Vector3 from, Vector3 to, float direct, float offRoadSpeed, IReadOnlySet<int>? shut = null) =>
        Count > 0 ? _search.FindWalk(from, to, direct, offRoadSpeed, shut) : [];

    private int[] LabelsAt(NavFootprint footprint)
    {
        if (_areLabelsOld)
        {
            LabelRoads();
        }

        EntityDoor door = new(footprint.Center, footprint.Size);
        if (!_doors.TryGetValue(door, out int[]? labels))
        {
            List<int> found = [];
            foreach (int cell in DoorsOf(footprint))
            {
                if (_labels[cell] > 0 && !found.Contains(_labels[cell]))
                {
                    found.Add(_labels[cell]);
                }
            }

            labels = [.. found];
            _doors[door] = labels;
        }

        return labels;
    }

    private void LabelRoads()
    {
        _areLabelsOld = false;
        _doors.Clear();
        foreach (int cell in _touched)
        {
            _labels[cell] = 0;
        }

        int label = 0;
        Stack<int> open = new();
        foreach (int start in _touched)
        {
            if (!At(start).IsForFeet || _labels[start] != 0)
            {
                continue;
            }

            _labels[start] = ++label;
            open.Push(start);
            while (open.TryPop(out int cell))
            {
                foreach (RoadSides side in RoadLinks.Sides)
                {
                    int next = NextTo(cell, side);
                    if (next >= 0 && At(next).IsForFeet && _labels[next] == 0)
                    {
                        _labels[next] = label;
                        open.Push(next);
                    }
                }
            }
        }
    }
}
