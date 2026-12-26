using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>Moving parts of a building with beds, a watch or a gate, a child of the building's scene. Outside a match, and in one where it does no such work, everything stays as its scene has it.</summary>
public abstract partial class PostVisuals : Node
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
        if (_building?.Shown is BuildingView { Post: PostView post } shown)
        {
            Show(post, shown, view);
        }
    }

    /// <summary>Shows the work in <paramref name="building"/> as <paramref name="post"/> has it.</summary>
    protected abstract void Show(PostView post, BuildingView building, MatchView view);
}
