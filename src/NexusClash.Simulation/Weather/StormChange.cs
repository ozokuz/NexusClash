using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Weather;

/// <summary>Storm number <paramref name="Storm"/> is <paramref name="Steps"/> steps harder than its turn makes it.</summary>
internal readonly record struct StormChange(int Storm, int Steps)
{
    public static StormChange Walk(IStateWalker walker, StormChange change)
    {
        int storm = change.Storm;
        int steps = change.Steps;
        walker.Walk(ref storm);
        walker.Walk(ref steps);
        return new StormChange(storm, steps);
    }
}
