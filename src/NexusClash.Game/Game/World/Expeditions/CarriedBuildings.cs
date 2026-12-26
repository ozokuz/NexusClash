using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Expeditions;

/// <summary>Draws each packed Field Laboratory between the two who carry it, wherever they walk. When the viewer sees only one of them, it hangs behind or before that one.</summary>
public sealed partial class CarriedBuildings : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _packedScene = null!;

    /// <summary>How high it is carried, and how far apart the two are, in metres.</summary>
    [Export] private float _height = 0.75f;
    [Export] private float _length = 1.7f;

    private readonly List<Node3D> _shown = [];

    /// <summary>How many are drawn now.</summary>
    public int Count => _shown.Count;

    public override void _Process(double delta) => Refresh();

    public void Refresh()
    {
        MatchView? view = _matchController != null && IsInstanceValid(_matchController) ? _matchController.LastView : null;
        int count = 0;
        foreach (CarriedBuildingView carried in view?.CarriedBuildings ?? [])
        {
            Vector3? first = PlaceOf(carried.First, out Vector3 way);
            Vector3? second = PlaceOf(carried.Second, out Vector3 other);
            if (first == null && second == null)
            {
                continue;
            }

            Vector3 front = first ?? (second!.Value + (other * _length));
            Vector3 back = second ?? (front - (way * _length));
            Vector3 along = (front - back) with { Y = 0f };
            if (count == _shown.Count)
            {
                Node3D made = _packedScene.Instantiate<Node3D>();
                AddChild(made);
                _shown.Add(made);
            }

            _shown[count].GlobalPosition = front.Lerp(back, 0.5f) + (Vector3.Up * _height);
            _shown[count].Rotation = along.LengthSquared() < 0.01f ? _shown[count].Rotation : new Vector3(0f, Mathf.Atan2(along.X, along.Z), 0f);
            count++;
        }

        for (int i = _shown.Count - 1; i >= count; i--)
        {
            _shown[i].QueueFree();
            _shown.RemoveAt(i);
        }
    }

    private Vector3? PlaceOf(EntityId id, out Vector3 way)
    {
        way = Vector3.Zero;
        if (!_matchController!.TryGetUnit(id, out Unit? unit) || !unit.IsAlive || !unit.Visible)
        {
            return null;
        }

        way = unit.GlobalBasis.Z.Normalized();
        return unit.GlobalPosition;
    }
}
