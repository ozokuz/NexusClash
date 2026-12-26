using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace NexusClash.Simulation.Glades.Openings;

/// <summary>
/// One Worker sets fire to the Cover in <paramref name="LightSeconds"/>. It burns by itself, from there to the far side in <paramref name="BurnSeconds"/>, until none of it stands. What the Choices inside give is only
/// <paramref name="LeavesPerMille"/> thousandths afterwards.
/// </summary>
public sealed record BurnDown(int LightSeconds, int BurnSeconds, int LeavesPerMille) : GladeOpening
{
    internal override void Work(IGladeHost host, GladeState glade, GladeLane lane, int workers)
    {
        lane.Work++;
        if (lane.Work < SimMath.Max(LightSeconds * TickRate.TicksPerSecond, host.LeastTicksToOpen(glade)) || lane.Front is not int front)
        {
            return;
        }

        Vector3 start = glade.Screen.CenterOf(front);
        List<int> all = [.. Enumerable.Range(0, glade.Screen.Count).Where(cell => glade.Screen[cell]).OrderBy(cell => SimMath.DistanceSquared(glade.Screen.CenterOf(cell), start)).ThenBy(cell => cell)];
        lane.Cells.Clear();
        lane.Cells.AddRange(all);
        lane.Next = 0;
        lane.Work = 0;
        lane.GoesOnAlone = true;
        glade.KeepsPerMille = SimMath.Min(glade.KeepsPerMille, LeavesPerMille);
    }

    internal override void GoOn(IGladeHost host, GladeState glade, GladeLane lane)
    {
        lane.Work++;
        while (lane.Front is int cell && (long)lane.Next * BurnSeconds * TickRate.TicksPerSecond < (long)lane.Work * lane.Cells.Count)
        {
            host.Clear(glade, cell);
            lane.Next++;
        }
    }

    internal override void RequireSane(string owner) => Require(LightSeconds >= 1 && BurnSeconds >= 1 && LeavesPerMille is >= 0 and <= 1000, owner);
}
