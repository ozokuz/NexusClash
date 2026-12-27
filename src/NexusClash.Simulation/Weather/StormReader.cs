using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Weather;

/// <summary><paramref name="Side"/> knows what the next <paramref name="Storms"/> Storms are like.</summary>
internal readonly record struct StormReader(SideId Side, int Storms)
{
    public static StormReader Walk(IStateWalker walker, StormReader reader)
    {
        int side = (int)reader.Side;
        int storms = reader.Storms;
        walker.Walk(ref side);
        walker.Walk(ref storms);
        return new StormReader((SideId)side, storms);
    }
}
