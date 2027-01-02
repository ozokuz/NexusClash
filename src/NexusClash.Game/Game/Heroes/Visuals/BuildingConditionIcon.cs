using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Heroes.Visuals;

/// <summary>The icon over a building of what works on it, authored in building_condition_icon.tscn: its Crank while that is on, an enemy Hero that takes it apart, that one broke it, or else a Hero's ability (to the Team that spoiled its next batch, that), dimmed while the building rests after working faster. One that is frozen shut shows only that, and a cold one that when nothing else works on it.</summary>
public sealed partial class BuildingConditionIcon : Sprite3D
{
    [Export] private Texture2D _burst = null!;
    [Export] private Texture2D _brace = null!;
    [Export] private Texture2D _crank = null!;
    [Export] private Texture2D _strip = null!;
    [Export] private Texture2D _broken = null!;
    [Export] private Texture2D _neighbours = null!;
    [Export] private Texture2D _spoiled = null!;
    [Export] private Texture2D _cold = null!;
    [Export] private Texture2D _frozen = null!;
    [Export] private Color _restingTint = new(0.45f, 0.45f, 0.5f);

    /// <summary>Shows what works on <paramref name="view"/>, or hides the icon when nothing does or the viewer can't see it now.</summary>
    public void ShowFor(BuildingView view)
    {
        // A tired field is no one's doing, and closed ground is plain to see: the selection panel tells of both.
        BuildingConditionFlags conditions = view.IsRemembered ? BuildingConditionFlags.None : view.Conditions & ~(BuildingConditionFlags.TiredField | BuildingConditionFlags.OnStilts | BuildingConditionFlags.OnClosedGround);
        Visible = conditions != BuildingConditionFlags.None;
        // The cold comes last, as it is over much of the Map, but a building that froze shut does nothing else.
        bool isFrozen = conditions.HasFlag(BuildingConditionFlags.Frozen);
        if (isFrozen || conditions == BuildingConditionFlags.Cold)
        {
            (Texture, Modulate) = (isFrozen ? _frozen : _cold, Colors.White);
            return;
        }

        bool isCranked = (conditions & (BuildingConditionFlags.Cranked | BuildingConditionFlags.Kicked)) != 0;
        bool isBraced = conditions.HasFlag(BuildingConditionFlags.Braced);
        bool isStripped = conditions.HasFlag(BuildingConditionFlags.Stripped);
        bool isBroken = conditions.HasFlag(BuildingConditionFlags.Broken);
        Texture = isStripped ? _strip : isBroken ? _broken : isCranked ? _crank : isBraced ? _brace : conditions.HasFlag(BuildingConditionFlags.ExtraNeighbours) ? _neighbours
            : (conditions & (BuildingConditionFlags.Bursting | BuildingConditionFlags.Resting)) == 0 && conditions.HasFlag(BuildingConditionFlags.Spoiled) ? _spoiled : _burst;
        Modulate = !isStripped && !isBroken && !isCranked && !isBraced && conditions.HasFlag(BuildingConditionFlags.Resting) ? _restingTint : Colors.White;
    }
}
