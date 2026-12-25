using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Heroes.Visuals;

/// <summary>The icon over a building of what works on it, authored in building_condition_icon.tscn: its Crank while that is on, an enemy Hero that takes it apart, or else a Hero's ability, dimmed while the building rests after working faster.</summary>
public sealed partial class BuildingConditionIcon : Sprite3D
{
    [Export] private Texture2D _burst = null!;
    [Export] private Texture2D _brace = null!;
    [Export] private Texture2D _crank = null!;
    [Export] private Texture2D _strip = null!;
    [Export] private Texture2D _neighbours = null!;
    [Export] private Color _restingTint = new(0.45f, 0.45f, 0.5f);

    /// <summary>Shows what works on <paramref name="view"/>, or hides the icon when nothing does or the viewer can't see it now.</summary>
    public void ShowFor(BuildingView view)
    {
        // A tired field is no one's doing: the selection panel tells of it.
        BuildingConditionFlags conditions = view.IsRemembered ? BuildingConditionFlags.None : view.Conditions & ~BuildingConditionFlags.TiredField;
        Visible = conditions != BuildingConditionFlags.None;
        bool isCranked = (conditions & (BuildingConditionFlags.Cranked | BuildingConditionFlags.Kicked)) != 0;
        bool isBraced = conditions.HasFlag(BuildingConditionFlags.Braced);
        bool isStripped = conditions.HasFlag(BuildingConditionFlags.Stripped);
        Texture = isStripped ? _strip : isCranked ? _crank : isBraced ? _brace : conditions.HasFlag(BuildingConditionFlags.ExtraNeighbours) ? _neighbours : _burst;
        Modulate = !isStripped && !isCranked && !isBraced && conditions.HasFlag(BuildingConditionFlags.Resting) ? _restingTint : Colors.White;
    }
}
