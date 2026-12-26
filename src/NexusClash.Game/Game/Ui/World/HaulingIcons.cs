using Godot;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.World;

/// <summary>
/// What the player should see of the haulers over a building's door, authored in hauling_icons.tscn: a grey hook while it stands in no
/// Depot's circle, and a flag on the one with First call. Only its Team sees them.
/// </summary>
public sealed partial class HaulingIcons : Node3D
{
    [Export] private Sprite3D _hook = null!;
    [Export] private Sprite3D _flag = null!;

    /// <summary>How far in front of the building's edge they hang.</summary>
    [Export] private float _inFront = 0.5f;

    public bool IsHookShown => Visible && _hook.Visible;
    public bool IsFlagShown => Visible && _flag.Visible;

    /// <summary>Shows what <paramref name="view"/> says of the haulers of a building of <paramref name="footprint"/>.</summary>
    /// <param name="isStopSignShown">True while something else over it says why it stands still: then the hook stays away.</param>
    public void ShowFor(BuildingView view, Vector2 footprint, bool isStopSignShown)
    {
        bool isHooked = !isStopSignShown && !view.IsRemembered && view.Detail?.Hauling?.State == HaulingState.InNoCircle;
        bool isFirst = !view.IsRemembered && view.Detail?.HasFirstCall == true;
        Visible = isHooked || isFirst;
        if (Visible)
        {
            (_hook.Visible, _flag.Visible) = (isHooked, isFirst);
            Position = new Vector3(0f, Position.Y, (footprint.Y * 0.5f) + _inFront);
        }
    }
}
