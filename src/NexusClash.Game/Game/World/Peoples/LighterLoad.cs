using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Peoples;

/// <summary>What lies in a boat of a people while it has Goods aboard, a child of the boat's scene.</summary>
public sealed partial class LighterLoad : Node
{
    [Export] private Node3D _load = null!;

    private Unit? _boat;
    private MatchController? _match;

    public override void _Ready()
    {
        _boat = GetParentOrNull<Unit>();
        _match = _boat == null ? null : MatchController.FindFor(this);
        if (_match != null)
        {
            _match.ViewUpdated += Follow;
        }
    }

    public override void _ExitTree()
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.ViewUpdated -= Follow;
        }

        _match = null;
    }

    private void Follow(MatchView view) => _load.Visible = _boat?.Shown?.Conditions.HasFlag(UnitConditionFlags.Laden) == true;
}
