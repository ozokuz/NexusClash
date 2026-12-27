using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Power;

/// <summary>The ground a building covers, in half cells, so that every distance between two of them is a whole number.</summary>
public readonly record struct PowerGround(int MinX, int MinZ, int MaxX, int MaxZ) : IComparable<PowerGround>
{
    public static PowerGround Of(Vector3 position, Vector2 footprint) => new(
        Half(position.X - (footprint.X * 0.5f)), Half(position.Z - (footprint.Y * 0.5f)), Half(position.X + (footprint.X * 0.5f)), Half(position.Z + (footprint.Y * 0.5f)));

    /// <summary>The square of the distance to the nearest edge of <paramref name="other"/>.</summary>
    public long GapTo(PowerGround other)
    {
        long x = SimMath.Max(0, SimMath.Max(other.MinX - MaxX, MinX - other.MaxX));
        long z = SimMath.Max(0, SimMath.Max(other.MinZ - MaxZ, MinZ - other.MaxZ));
        return (x * x) + (z * z);
    }

    public bool IsWithin(PowerGround other, int cells) => GapTo(other) <= 4L * cells * cells;

    /// <summary>By place, which doesn't depend on what was built first. No two buildings share one, but a corner of a roof can be that of what stands under it.</summary>
    public int CompareTo(PowerGround other) => (MinX, MinZ, MaxX).CompareTo((other.MinX, other.MinZ, other.MaxX));

    private static int Half(float meters) => (int)SimMath.Round(meters / Buildings.BuildGrid.CellSize * 2.0);
}

/// <summary>A Pylon, or an HQ that does its work: where it stands and how far it reaches.</summary>
public readonly record struct PowerNode(PowerGround Ground, int WireReach, int FeedReach)
{
    public PowerNode(Vector3 position, Vector2 footprint, BuildingPowerRecord power)
        : this(PowerGround.Of(position, footprint), power?.WireReach ?? 0, power?.FeedReach ?? 0)
    {
    }

    /// <summary>True when a wire hangs between the two: one of them reaches as far as the other.</summary>
    public bool Joins(PowerNode other) => Ground.IsWithin(other.Ground, SimMath.Max(WireReach, other.WireReach));

    public bool Feeds(PowerGround building) => Ground.IsWithin(building, FeedReach);
}

/// <summary>
/// Which Pylons hang together and what each feeds, by where they stand alone. The match works out its networks with it, and the game its wires
/// and what a new Pylon will reach, so the two never disagree.
/// </summary>
public static class PowerWires
{
    /// <summary>For each of <paramref name="nodes"/> the number of its island. Islands are numbered as their first node comes.</summary>
    public static int[] IslandsOf(IReadOnlyList<PowerNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        int[] islands = new int[nodes.Count];
        Array.Fill(islands, -1);
        Stack<int> open = [];
        int count = 0;
        for (int first = 0; first < nodes.Count; first++)
        {
            if (islands[first] >= 0)
            {
                continue;
            }

            islands[first] = count;
            open.Push(first);
            while (open.TryPop(out int at))
            {
                for (int other = 0; other < nodes.Count; other++)
                {
                    if (islands[other] < 0 && nodes[at].Joins(nodes[other]))
                    {
                        islands[other] = count;
                        open.Push(other);
                    }
                }
            }

            count++;
        }

        return islands;
    }

    /// <summary>The node that feeds a building on <paramref name="ground"/>: the nearest that reaches it, the first by place of several; -1 when none does.</summary>
    public static int FeederOf(PowerGround ground, IReadOnlyList<PowerNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        int feeder = -1;
        long nearest = long.MaxValue;
        for (int i = 0; i < nodes.Count; i++)
        {
            long gap = nodes[i].Ground.GapTo(ground);
            if (nodes[i].Feeds(ground) && (gap < nearest || (gap == nearest && nodes[i].Ground.CompareTo(nodes[feeder].Ground) < 0)))
            {
                (feeder, nearest) = (i, gap);
            }
        }

        return feeder;
    }

    /// <summary>
    /// The wires to draw between <paramref name="nodes"/>. Two that join get none when a third hangs between them, nearer to both: the same
    /// ones stay joined, and a dense row of Pylons isn't a carpet of wires.
    /// </summary>
    public static List<(int From, int To)> WiresOf(IReadOnlyList<PowerNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        List<(int, int)> wires = [];
        for (int i = 0; i < nodes.Count; i++)
        {
            for (int j = i + 1; j < nodes.Count; j++)
            {
                if (nodes[i].Joins(nodes[j]) && !HasOneBetween(nodes, i, j))
                {
                    wires.Add((i, j));
                }
            }
        }

        return wires;
    }

    private static bool HasOneBetween(IReadOnlyList<PowerNode> nodes, int from, int to)
    {
        long length = LengthOf(nodes[from], nodes[to]);
        for (int i = 0; i < nodes.Count; i++)
        {
            if (i != from && i != to && nodes[i].Joins(nodes[from]) && nodes[i].Joins(nodes[to])
                && LengthOf(nodes[i], nodes[from]) < length && LengthOf(nodes[i], nodes[to]) < length)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The square of four times the distance between the middles.</summary>
    private static long LengthOf(PowerNode one, PowerNode other)
    {
        long x = one.Ground.MinX + one.Ground.MaxX - other.Ground.MinX - other.Ground.MaxX;
        long z = one.Ground.MinZ + one.Ground.MaxZ - other.Ground.MinZ - other.Ground.MaxZ;
        return (x * x) + (z * z);
    }
}
