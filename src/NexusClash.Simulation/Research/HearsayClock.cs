using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Research;

/// <summary>For how many seconds a Side has had something in Current sight that shows it a technology of another.</summary>
internal record struct HearsayClock(int Technology, SideId From, int Seconds)
{
    public static HearsayClock Walk(IStateWalker walker, HearsayClock clock)
    {
        (int technology, int from, int seconds) = (clock.Technology, (int)clock.From, clock.Seconds);
        walker.Walk(ref technology);
        walker.Walk(ref from);
        walker.Walk(ref seconds);
        return new HearsayClock(technology, (SideId)from, seconds);
    }
}
