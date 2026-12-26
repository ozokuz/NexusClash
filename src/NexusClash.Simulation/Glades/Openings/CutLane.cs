using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Glades.Openings;

/// <summary>Workers take the Cover away cell by cell, <paramref name="SecondsPerCell"/> for one of them, and keep what it is made of.</summary>
/// <param name="Yield">What each cell gives; null for nothing.</param>
public sealed record CutLane(int SecondsPerCell, GoodAmount? Yield) : GladeOpening
{
    internal override GoodAmount? Gives => Yield;

    internal override void Work(IGladeHost host, GladeState glade, GladeLane lane, int workers)
    {
        lane.Work += workers;
        if (lane.Work < SecondsPerCell * TickRate.TicksPerSecond || lane.Front is not int cell)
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
