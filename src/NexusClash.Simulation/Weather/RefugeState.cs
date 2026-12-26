using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Weather;

/// <summary>A Unit the bell called in.</summary>
/// <param name="Building">The building it has a place in, whether it is there or goes there; none while it waits outside for one, after its own had to let it out.</param>
/// <param name="Work">What it did before, which it takes up again after the all-clear.</param>
internal sealed record RefugeState(EntityId Building, InterruptedWork Work)
{
    /// <summary>Writes <paramref name="refuge"/> and returns it, or returns what is read in its place.</summary>
    public static RefugeState Walk(IStateWalker walker, RefugeState? refuge)
    {
        int building = refuge?.Building.Value ?? 0;
        walker.Walk(ref building);
        var work = InterruptedWork.Walk(walker, refuge?.Work);
        return walker.IsReading ? new RefugeState(new EntityId(building), work) : refuge!;
    }
}
