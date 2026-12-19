using Godot;
using NexusClash.Simulation.Navigation;

namespace NexusClash.World;

/// <summary>
/// The footprint authored on a building, Construction site or Deposit scene: a box of
/// <see cref="Size"/> (X by Z) centred on this node, turned with it about Y. It counts while it is in
/// <see cref="ArenaBuilder.NavSourceGroup"/>. The simulation's match alone cuts footprints out of the
/// navmesh, under entity ids; this node only shows what the view still counts.
/// </summary>
public sealed partial class NavigationFootprint : Node3D
{
    [Export] private Vector2 _size = Vector2.One;
    /// <summary>True for terrain such as a rock: placement treats it as a static obstacle.</summary>
    [Export] private bool _isTerrain;

    /// <summary>Width (X) and depth (Z) of the footprint in metres.</summary>
    public Vector2 Size
    {
        get => _size;
        set => _size = value;
    }

    /// <summary>True for terrain such as a rock, which blocks building placement as a static obstacle.</summary>
    public bool IsTerrain => _isTerrain;

    /// <summary>True while this footprint blocks navigation (it is in <see cref="ArenaBuilder.NavSourceGroup"/>).</summary>
    public bool BlocksNavigation
    {
        get => IsInGroup(ArenaBuilder.NavSourceGroup);
        set
        {
            if (value && !IsInGroup(ArenaBuilder.NavSourceGroup))
            {
                AddToGroup(ArenaBuilder.NavSourceGroup);
            }
            else if (!value && IsInGroup(ArenaBuilder.NavSourceGroup))
            {
                RemoveFromGroup(ArenaBuilder.NavSourceGroup);
            }
        }
    }

    /// <summary>The footprint as the pathfinder's obstacle, where this node stands now.</summary>
    public NavObstacle ToObstacle()
    {
        Vector3 center = IsInsideTree() ? GlobalPosition : Position;
        float yaw = IsInsideTree() ? GlobalRotation.Y : Rotation.Y;
        return new NavObstacle(center.ToNumerics(), _size.ToNumerics(), yaw);
    }

    /// <summary>A footprint of <paramref name="size"/> added under <paramref name="parent"/>, blocking navigation.</summary>
    public static NavigationFootprint Attach(Node3D parent, Vector2 size, bool isTerrain = false)
    {
        NavigationFootprint footprint = new() { Name = "NavObstacle", Size = size, _isTerrain = isTerrain };
        footprint.AddToGroup(ArenaBuilder.NavSourceGroup);
        parent.AddChild(footprint);
        return footprint;
    }
}
