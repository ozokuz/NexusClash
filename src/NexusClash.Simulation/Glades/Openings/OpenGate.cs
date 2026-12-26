namespace NexusClash.Simulation.Glades.Openings;

/// <summary>Workers open the gate in the Cover, wherever they were sent: <paramref name="Seconds"/> for one of them. From inside nobody needs what it costs.</summary>
public sealed record OpenGate(int Seconds) : GladeOpening
{
    internal override bool IsAtGate => true;

    internal override void Work(IGladeHost host, GladeState glade, GladeLane lane, int workers)
    {
        lane.Work += workers;
        if (lane.Work >= Seconds * TickRate.TicksPerSecond)
        {
            lane.Next = lane.Cells.Count;
            host.OpenGate(glade, lane.Side);
        }
    }

    internal override void RequireSane(string owner) => Require(Seconds >= 1, owner);
}
