namespace NexusClash.Simulation.Glades.Openings;

/// <summary>One Worker lays a charge at the edge, and after <paramref name="FuseSeconds"/> the whole lane is open at once. Every Side hears it, unless it <see cref="IsSilent"/>.</summary>
public sealed record BlastLane(int FuseSeconds) : GladeOpening
{
    /// <summary>True for what melts, shores up or lights a lane: nobody hears that.</summary>
    public bool IsSilent { get; init; }

    internal override void Work(IGladeHost host, GladeState glade, GladeLane lane, int workers)
    {
        lane.Work++;
        if (lane.Work < SimMath.Max(FuseSeconds * TickRate.TicksPerSecond, host.LeastTicksToOpen(glade)) || lane.Front is not int front)
        {
            return;
        }

        if (!IsSilent)
        {
            host.SoundBlast(lane.Side, glade.Screen.CenterOf(front));
        }

        while (lane.Front is int cell)
        {
            host.Clear(glade, cell);
            lane.Next++;
        }
    }

    internal override void RequireSane(string owner) => Require(FuseSeconds >= 1, owner);
}
