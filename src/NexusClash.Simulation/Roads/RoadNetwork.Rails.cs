using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Roads;

/// <summary>
/// Rail-bed in everybody's way. A change of the navmesh costs milliseconds and sends everybody looking for a new way, so Rail-bed isn't added
/// cell by cell: until the next batch it can still be walked over. Straight pieces go in as one box each.
/// </summary>
public sealed partial class RoadNetwork
{
    /// <summary>The longest box: longer ones would have more of the navmesh built again whenever one end grows.</summary>
    private const int LongestRun = 16;

    /// <summary>How much the ground may rise between two cells of one box, in metres.</summary>
    private const float LevelSlack = 0.05f;

    /// <summary>How many cells change the navmesh together at most: each tile of it that they reach is built again in that tick.</summary>
    private const int MostAtOnce = 48;

    /// <summary>True when Rail-bed was laid or torn up that the navmesh doesn't know of yet.</summary>
    internal bool AreWallsBehind { get; private set; } = true;

    /// <summary>
    /// Has the Rail-bed laid since the last time stand in the way, but where one of <paramref name="occupied"/> is, which waits for the next
    /// time. So does what is over <see cref="MostAtOnce"/> of a very long one. True when anything changed.
    /// </summary>
    internal bool RaiseWalls(HashSet<int> occupied)
    {
        List<int> behind = [.. _touched];
        behind.RemoveAll(cell => At(cell).IsBarrier == _walls[cell]);
        behind.Sort();
        int changed = 0;
        foreach (int cell in behind)
        {
            bool isBarrier = At(cell).IsBarrier;
            if (changed < MostAtOnce && !(isBarrier && occupied.Contains(cell)))
            {
                _walls[cell] = isBarrier;
                changed++;
            }
        }

        AreWallsBehind = changed < behind.Count;
        return changed > 0;
    }

    /// <summary>
    /// The boxes that stand for all Rail-bed in the way, each under an id below zero that follows from its first cell, so no entity has it and
    /// the same Rail-bed always gives the same ones.
    /// </summary>
    internal List<KeyValuePair<EntityId, NavFootprint>> WallFootprints(System.Func<Vector3, float> heightAt)
    {
        List<int> cells = [.. _touched];
        cells.RemoveAll(cell => !_walls[cell]);
        cells.Sort();
        List<KeyValuePair<EntityId, NavFootprint>> boxes = [];
        HashSet<int> done = [];
        foreach (int first in cells)
        {
            if (done.Contains(first))
            {
                continue;
            }

            bool alongX = IsFree(NextTo(first, RoadSides.East));
            RoadSides on = alongX ? RoadSides.East : RoadSides.South;
            Vector3 start = OnGround(first);
            int last = first;
            int length = 1;
            done.Add(first);
            for (int next = NextTo(first, on); IsFree(next) && (alongX ? next % Grid.CellsX : next / Grid.CellsX) % LongestRun != 0
                && SimMath.Abs(OnGround(next).Y - start.Y) <= LevelSlack; next = NextTo(next, on))
            {
                last = next;
                length++;
                done.Add(next);
            }

            Vector3 center = (start + OnGround(last)) * 0.5f;
            Vector2 size = alongX ? new Vector2(length, 1f) : new Vector2(1f, length);
            boxes.Add(new(new EntityId(-1 - first), new NavFootprint(center, size * BuildGrid.CellSize)));
        }

        return boxes;

        bool IsFree(int cell) => cell >= 0 && _walls[cell] && !done.Contains(cell);

        Vector3 OnGround(int cell)
        {
            Vector3 center = CenterOf(cell);
            return center with { Y = heightAt(center) };
        }
    }
}
