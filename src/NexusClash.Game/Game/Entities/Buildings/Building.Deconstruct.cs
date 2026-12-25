using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;

namespace NexusClash.Entities.Buildings;

public sealed partial class Building
{
    private bool _isDeconstructing;
    private float _deconstructProgress;
    private float _underAttackRemaining;

    /// <summary>True while this building or Construction site takes itself apart (a Deconstruct).</summary>
    public bool IsDeconstructing => _isDeconstructing;

    /// <summary>How far the running Deconstruct is, from 0 to 1.</summary>
    public float DeconstructProgress => _deconstructProgress;

    /// <summary>Seconds left until enemy damage no longer blocks a Deconstruct or Demolish; 0 when not under attack.</summary>
    public float UnderAttackSecondsRemaining => _underAttackRemaining;

    /// <summary>True while this building has taken enemy damage recently enough to block Deconstruct and Demolish.</summary>
    public bool IsUnderAttack => _underAttackRemaining > 0f;

    /// <summary>True while a running Deconstruct waits for the under-attack window to pass.</summary>
    public bool IsDeconstructPaused => _isDeconstructing && IsUnderAttack;

    /// <summary>Shows the view's Deconstruct progress and under-attack countdown.</summary>
    private void ShowRemoval(bool deconstructing, float progress, float underAttackSeconds)
    {
        _underAttackRemaining = Mathf.Max(0f, underAttackSeconds);
        bool changed = _isDeconstructing != deconstructing;
        _isDeconstructing = deconstructing;
        _deconstructProgress = deconstructing ? Mathf.Clamp(progress, 0f, 1f) : 0f;
        if (changed)
        {
            ApplyVisualState();
        }
    }

    /// <summary>
    /// Takes this view out of the match after the match removed its building without a death (a
    /// finished Deconstruct): it frees its footprint, tells its dependants it is gone (Workers, its
    /// Production building) and is freed. An HQ Deconstruct finishes only while the Side keeps another
    /// finished HQ: losing that HQ cancels it (MatchController.HasAnotherStandingHq).
    /// </summary>
    private void LeaveMatch()
    {
        _isDeconstructing = false;
        MarkRemoved();
        ReleaseFootprint();
        NotifyDestroyedOnce();
        QueueFree();
    }
}
