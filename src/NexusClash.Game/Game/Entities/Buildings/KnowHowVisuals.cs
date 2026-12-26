using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// Moving parts of a building that works in a way research opened (<see cref="KnowHowView"/>), a child of the building's scene. Outside a match, and while it is being built or only
/// remembered, everything stays as it is.
/// </summary>
public abstract partial class KnowHowVisuals : Node
{
    private Building? _building;

    protected MatchController? Match { get; private set; }

    public override void _Ready()
    {
        _building = GetParentOrNull<Building>();
        Match = _building == null ? null : MatchController.FindFor(this);
        if (Match != null)
        {
            Match.ViewUpdated += Follow;
        }
    }

    public override void _ExitTree()
    {
        if (Match != null && IsInstanceValid(Match))
        {
            Match.ViewUpdated -= Follow;
        }

        Match = null;
    }

    private void Follow(MatchView view)
    {
        if (_building?.Shown is BuildingView { IsRemembered: false, IsUnderConstruction: not true } shown)
        {
            Show(shown);
        }
    }

    /// <summary>Shows <paramref name="building"/> as it is now.</summary>
    protected abstract void Show(BuildingView building);
}
