using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>Turns what lies along the way through a Glade (<see cref="GladeWay"/>) that way, and moves its two ends to the edges.</summary>
public sealed partial class WayTurn : Node3D
{
    /// <summary>What lies at the edges, with +Z outwards. None for what only stands in the middle.</summary>
    [Export] private Node3D[] _ends = [];

    public void Show(GladeView glade)
    {
        System.ArgumentNullException.ThrowIfNull(glade);
        GladeWay way = new(glade.Position, glade.Cells);
        Vector3 aside = (way.At(0).ToGodot() + way.At(glade.Cells - 1).ToGodot()) * 0.5f;
        GlobalPosition = new Vector3(aside.X, GlobalPosition.Y, aside.Z);
        GlobalRotation = new Vector3(0f, way.RunsAlongX ? Mathf.Pi / 2f : 0f, 0f);
        for (int i = 0; i < _ends.Length; i++)
        {
            _ends[i].Position = new Vector3(0f, _ends[i].Position.Y, glade.Size.X * 0.5f * (i % 2 == 0 ? 1f : -1f));
        }
    }
}
