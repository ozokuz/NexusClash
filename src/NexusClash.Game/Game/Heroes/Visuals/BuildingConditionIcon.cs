using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Heroes.Visuals;

/// <summary>The icon over a building of the ability that works on it, authored in building_condition_icon.tscn: dimmed while the building rests after working faster.</summary>
public sealed partial class BuildingConditionIcon : Sprite3D
{
    [Export] private Texture2D _burst = null!;
    [Export] private Texture2D _brace = null!;
    [Export] private Color _restingTint = new(0.45f, 0.45f, 0.5f);

    /// <summary>Shows what works on <paramref name="view"/>, or hides the icon when nothing does or the viewer can't see it now.</summary>
    public void ShowFor(BuildingView view)
    {
        BuildingConditionFlags conditions = view.IsRemembered ? BuildingConditionFlags.None : view.Conditions;
        Visible = conditions != BuildingConditionFlags.None;
        bool isBraced = conditions.HasFlag(BuildingConditionFlags.Braced);
        Texture = isBraced ? _brace : _burst;
        Modulate = !isBraced && conditions.HasFlag(BuildingConditionFlags.Resting) ? _restingTint : Colors.White;
    }
}
