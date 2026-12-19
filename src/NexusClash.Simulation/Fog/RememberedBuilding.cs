using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Fog;

/// <summary>An enemy building as a Team last saw it: what its memory shows while it is out of sight, or gone unseen.</summary>
public sealed record RememberedBuilding(SideId Side, DefinitionId Definition, Vector3 Position, float Yaw, Vector2 Footprint, int MaxHp)
{
    /// <summary>Walks one memory with its id: reading returns the one read, writing walks <paramref name="written"/> under <paramref name="writtenId"/>.</summary>
    internal static RememberedBuilding Walk(IStateWalker walker, RememberedBuilding? written, out EntityId id, EntityId writtenId = default)
    {
        int value = writtenId.Value;
        walker.Walk(ref value);
        id = new EntityId(value);
        int side = (int)(written?.Side ?? default);
        walker.Walk(ref side);
        DefinitionId definition = written?.Definition ?? default;
        walker.Walk(ref definition);
        Vector3 position = written?.Position ?? default;
        walker.Walk(ref position);
        float yaw = written?.Yaw ?? 0f;
        walker.Walk(ref yaw);
        Vector3 footprint = new(written?.Footprint.X ?? 0f, 0f, written?.Footprint.Y ?? 0f);
        walker.Walk(ref footprint);
        int maxHp = written?.MaxHp ?? 0;
        walker.Walk(ref maxHp);
        return written ?? new RememberedBuilding((SideId)side, definition, position, yaw, new Vector2(footprint.X, footprint.Z), maxHp);
    }
}
