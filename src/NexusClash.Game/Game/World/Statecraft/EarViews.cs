using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Statecraft;

/// <summary>
/// An ear trumpet before every building in which the player pays for an ear, seen through any fog, and before each of their own in which they have found one. Nobody else sees it. Authored in
/// ears.tscn.
/// </summary>
public sealed partial class EarViews : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _trumpet = null!;

    /// <summary>How far in front of the building's edge it stands.</summary>
    [Export] private float _inFront = 0.6f;

    private readonly Dictionary<EntityId, Node3D> _shown = [];
    private ValueList<EarView> _ears = [];

    /// <summary>The buildings with a trumpet now.</summary>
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
        if (view.Ears.Equals(_ears))
        {
            return;
        }

        _ears = view.Ears;
        foreach (Node3D gone in _shown.Values)
        {
            gone.QueueFree();
        }

        _shown.Clear();
        foreach (EarView ear in _ears)
        {
            if (_shown.ContainsKey(ear.Building) || !view.TryGetBuilding(ear.Building, out BuildingView building))
            {
                continue;
            }

            Node3D trumpet = _trumpet.Instantiate<Node3D>();
            AddChild(trumpet);
            trumpet.Position = building.Position.ToGodot() + (Basis.FromEuler(new Vector3(0f, building.Yaw, 0f)) * new Vector3(building.Footprint.X * 0.5f, 0f, (building.Footprint.Y * 0.5f) + _inFront));
            trumpet.Rotation = new Vector3(0f, building.Yaw, 0f);
            _shown.Add(ear.Building, trumpet);
        }
    }
}
