using Godot;
using NexusClash.Simulation.Goods;
using NexusClash.World;

namespace NexusClash.Systems.Goods;

/// <summary>Builds the <see cref="GoodsContext"/> a charge or deposit happens at from game positions and nodes.</summary>
public static class GoodsContexts
{
    /// <summary>At <paramref name="position"/>, with no building named (buildings get entity ids in #15).</summary>
    public static GoodsContext At(Vector3 position) => GoodsContext.At(position.ToNumerics());

    /// <summary>At <paramref name="node"/>'s position.</summary>
    public static GoodsContext At(Node3D node) => At(node.IsInsideTree() ? node.GlobalPosition : node.Position);
}
