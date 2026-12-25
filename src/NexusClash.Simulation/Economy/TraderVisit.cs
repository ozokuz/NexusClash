using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Economy;

/// <summary>A place a Trader's skyship can land on. Everyone knows it from the start, and nobody can build there. Units walk under it.</summary>
public readonly record struct Landing(Vector3 Position, Vector2 Footprint)
{
    internal NavFootprint Ground => new(Position, Footprint);

    /// <summary>True when a footprint of these half-extents round <paramref name="center"/> would share ground with it.</summary>
    internal bool Overlaps(Vector3 center, float halfX, float halfZ) => Buildings.PlacementPreview.FootprintsOverlap(center, halfX, halfZ, Position, Footprint);

    internal static Landing Walk(IStateWalker walker, Landing landing)
    {
        Vector3 position = landing.Position;
        Vector3 footprint = new(landing.Footprint.X, 0f, landing.Footprint.Y);
        walker.Walk(ref position);
        walker.Walk(ref footprint);
        return new Landing(position, new Vector2(footprint.X, footprint.Z));
    }
}

/// <summary>
/// A Trader that is announced or has landed. It trades one Good at one price until <paramref name="Left"/> is used up or it leaves, and everybody
/// knows all of it.
/// </summary>
/// <param name="Landing">Which landing it comes to, by its place in the list.</param>
/// <param name="Wants">True when it takes the Good and pays for it, false when it brings it.</param>
/// <param name="Left">How many it still takes or has.</param>
/// <param name="Each">What it pays or asks for one.</param>
/// <param name="LandsAt">The first tick in which it trades.</param>
/// <param name="LeavesAt">The first tick in which it is gone.</param>
public sealed record TraderVisit(EntityId Id, int Landing, bool Wants, DefinitionId Good, int Left, Credits Each, long LandsAt, long LeavesAt)
{
    internal static TraderVisit Walk(IStateWalker walker, TraderVisit? visit)
    {
        int id = visit?.Id.Value ?? 0;
        int landing = visit?.Landing ?? 0;
        bool wants = visit?.Wants ?? false;
        DefinitionId good = visit?.Good ?? default;
        int left = visit?.Left ?? 0;
        long each = visit?.Each.Hundredths ?? 0;
        long landsAt = visit?.LandsAt ?? 0;
        long leavesAt = visit?.LeavesAt ?? 0;
        walker.Walk(ref id);
        walker.Walk(ref landing);
        walker.Walk(ref wants);
        walker.Walk(ref good);
        walker.Walk(ref left);
        walker.Walk(ref each);
        walker.Walk(ref landsAt);
        walker.Walk(ref leavesAt);
        return visit ?? new TraderVisit(new EntityId(id), landing, wants, good, left, new Credits(each), landsAt, leavesAt);
    }
}
