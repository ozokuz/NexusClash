using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>The stone jurors of the Empty Court, whose heads follow whoever stands nearest.</summary>
public sealed partial class CourtProp : GladeProp
{
    private const float TurnsPerSecond = 1.5f;

    [Export] private Node3D[] _heads = [];

    /// <summary>What lies there once somebody broke the bench.</summary>
    [Export] private Node3D[] _whole = [];
    [Export] private Node3D _broken = null!;
    [Export] private string _breakChoice = string.Empty;

    /// <summary>How near somebody has to stand, in metres.</summary>
    [Export] private float _sight = 9f;

    private Vector3? _looksAt;

    public override void Show(GladeView glade, MatchController match)
    {
        Vector3 middle = glade.Position.ToGodot();
        UnitView? nearest = match.LastView?.Units.Where(unit => unit.Position.ToGodot().DistanceTo(middle) <= _sight).MinBy(unit => unit.Position.ToGodot().DistanceSquaredTo(middle));
        _looksAt = nearest?.Position.ToGodot();
        bool isBroken = glade.Content?.Answers.Any(answer => answer.Choice.Value == _breakChoice) == true;
        foreach (Node3D whole in _whole)
        {
            whole.Visible = !isBroken;
        }

        _broken.Visible = isBroken;
    }

    public override void _Process(double delta)
    {
        foreach (Node3D head in _heads)
        {
            Vector3 way = _looksAt is Vector3 there ? there - head.GlobalPosition : head.GetParentNode3D().GlobalBasis.Z;
            float angle = Mathf.LerpAngle(head.GlobalRotation.Y, Mathf.Atan2(way.X, way.Z), Mathf.Min(1f, (float)delta * TurnsPerSecond));
            head.GlobalRotation = new Vector3(0f, angle, 0f);
        }
    }
}
