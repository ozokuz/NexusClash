using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Statecraft;

/// <summary>What a Market Post has on it as a free port, and the markers around its circle, for everybody who knows the building. Authored in ports.tscn.</summary>
public sealed partial class PortViews : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _flags = null!;
    [Export] private PackedScene _marker = null!;

    /// <summary>How many markers stand around the circle.</summary>
    [Export] private int _markers = 12;

    private readonly Dictionary<EntityId, Node3D> _shown = [];
    private ValueList<PortView> _ports = [];

    /// <summary>The Market Posts drawn as ports now.</summary>
    public IReadOnlyCollection<EntityId> Shown => _shown.Keys;

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }
    }

    private void Draw(MatchView view)
    {
        if (view.Ports.Equals(_ports))
        {
            return;
        }

        _ports = view.Ports;
        foreach (Node3D gone in _shown.Values)
        {
            gone.QueueFree();
        }

        _shown.Clear();
        foreach (PortView port in _ports)
        {
            if (view.TryGetBuilding(port.Building, out BuildingView building))
            {
                Node3D root = new() { Position = building.Position.ToGodot(), Rotation = new Vector3(0f, building.Yaw, 0f) };
                AddChild(root);
                root.AddChild(_flags.Instantiate());
                for (int i = 0; i < _markers; i++)
                {
                    Node3D marker = _marker.Instantiate<Node3D>();
                    float angle = Mathf.Tau * i / _markers;
                    marker.Position = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * port.Reach;
                    marker.Rotation = new Vector3(0f, angle, 0f);
                    root.AddChild(marker);
                }

                _shown.Add(port.Building, root);
            }
        }
    }
}
