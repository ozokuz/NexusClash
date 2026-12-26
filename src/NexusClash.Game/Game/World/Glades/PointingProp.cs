using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>What stands in a Glade that shows the way to another: one part of it turns there, the rest is as in a <see cref="PartsProp"/>.</summary>
public sealed partial class PointingProp : PartsProp
{
    [Export] private Node3D _pointer = null!;

    public override void Show(GladeView glade, MatchController match)
    {
        base.Show(glade, match);
        if (glade.Content is GladeContentView content && match.LastView?.Glades?.Find(content.PointsTo) is GladeView peril)
        {
            Vector3 way = peril.Position.ToGodot() - glade.Position.ToGodot();
            _pointer.GlobalRotation = new Vector3(0f, Mathf.Atan2(way.X, way.Z), 0f);
        }
    }
}
