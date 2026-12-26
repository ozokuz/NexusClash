using Godot;
using NexusClash.Data;
using NexusClash.Heroes;
using NexusClash.Heroes.Effects;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Units;

/// <summary>A Unit whose model grows with its HP (<see cref="HoardHealthDefinition"/>) or rises off the ground while it flies.</summary>
public sealed partial class Unit
{
    /// <summary>How long it takes up to where it flies and down again, in seconds.</summary>
    private const float RiseSeconds = 0.2f;

    /// <summary>How high over the ground it is drawn in the middle of a leap, in metres; 0 for a Unit that is drawn along the ground.</summary>
    [Export] private float _flightHeight;

    private bool _isDrawnFlying;

    /// <summary>How large its model is drawn, as a share of how it was made.</summary>
    public float DrawnSize => _model?.Scale.X ?? 1f;
    public bool IsDrawnFlying => _isDrawnFlying;

    /// <summary>The HP it starts with in this match.</summary>
    private int _playedHp;

    private void ShowSizeAndFlight(UnitView view)
    {
        if (_model == null || Definition == null)
        {
            return;
        }

        foreach (AbilityDefinition ability in Definition.Abilities)
        {
            if (ability.Effect is HoardHealthDefinition growth)
            {
                _model.Scale = Vector3.One * growth.DrawnSize(view.MaxHp - _playedHp);
            }
        }

        bool flies = _flightHeight > 0f && view.Conditions.HasFlag(UnitConditionFlags.Leaping);
        if (flies != _isDrawnFlying)
        {
            _isDrawnFlying = flies;
            CreateTween().TweenProperty(_model, "position:y", flies ? _flightHeight : 0f, RiseSeconds);
        }
    }
}
