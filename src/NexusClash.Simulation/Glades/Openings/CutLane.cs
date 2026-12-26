using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Glades.Openings;

/// <summary>Workers take the Cover away cell by cell, <paramref name="SecondsPerCell"/> for one of them, and keep what it is made of.</summary>
/// <param name="Yield">What each cell gives; null for nothing.</param>
public sealed record CutLane(int SecondsPerCell, GoodAmount? Yield) : GladeOpening
{
    internal override GoodAmount? Gives => Yield;

    internal override void Work(IGladeHost host, GladeState glade, GladeLane lane, int workers)
    {
        // A Cover that has to last a while is as much harder to cut, so that not even a full crew is through sooner.
        lane.Work += workers;
        int least = ((host.LeastTicksToOpen(glade) * host.MostAtLane) + glade.Screen.Ring - 1) / glade.Screen.Ring;
        if (lane.Work < SimMath.Max(SecondsPerCell * TickRate.TicksPerSecond, least) || lane.Front is not int cell)
        {
            return;
        }

        lane.Work = 0;
        lane.Next++;
        host.Clear(glade, cell);
        if (Yield is GoodAmount goods)
        {
            host.GiveFromCover(lane.Side, goods, glade.Screen.CenterOf(cell));
        }
    }

    internal override void RequireSane(string owner) => Require(SecondsPerCell >= 1 && Yield is null or { Amount: >= 1 }, owner);
}
