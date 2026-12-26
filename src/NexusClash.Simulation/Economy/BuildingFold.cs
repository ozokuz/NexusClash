using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>A building that is folded up to move. It stands closed on its old ground until it opens on the new one.</summary>
/// <param name="To">Where it is to open. Nothing keeps that place free for it.</param>
/// <param name="TicksWaited">How long it has waited for people to leave the place.</param>
public sealed record BuildingFold(EntityId Building, BuildPlacement To, int TicksWaited)
{
    internal static BuildingFold Walk(IStateWalker walker, BuildingFold? fold)
    {
        int building = fold?.Building.Value ?? 0;
        int x = fold?.To.GridX ?? 0;
        int z = fold?.To.GridZ ?? 0;
        int rotation = (int)(fold?.To.Rotation ?? default);
        int waited = fold?.TicksWaited ?? 0;
        walker.Walk(ref building);
        walker.Walk(ref x);
        walker.Walk(ref z);
        walker.Walk(ref rotation);
        walker.Walk(ref waited);
        return fold ?? new BuildingFold(new EntityId(building), new BuildPlacement(x, z, (BuildRotation)rotation), waited);
    }
}
