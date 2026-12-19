using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;

namespace NexusClash.Entities.Buildings;

public sealed partial class Building
{
    private bool _isDeconstructing;
    private float _deconstructDuration;
    private float _deconstructElapsed;
    private float _underAttackRemaining;

    /// <summary>True while this building or Construction site takes itself apart (a Deconstruct).</summary>
    public bool IsDeconstructing => _isDeconstructing;

    /// <summary>How far the running Deconstruct is, from 0 to 1.</summary>
    public float DeconstructProgress => _deconstructDuration <= 0f ? 0f : Mathf.Clamp(_deconstructElapsed / _deconstructDuration, 0f, 1f);

    /// <summary>Seconds of Deconstruct work left, not counting pauses under attack.</summary>
    public float DeconstructRemainingSeconds => _isDeconstructing ? Mathf.Max(0f, _deconstructDuration - _deconstructElapsed) : 0f;

    /// <summary>Seconds left until enemy damage no longer blocks a Deconstruct or Demolish; 0 when not under attack.</summary>
    public float UnderAttackSecondsRemaining => _underAttackRemaining;

    /// <summary>True while this building has taken enemy damage recently enough to block Deconstruct and Demolish.</summary>
    public bool IsUnderAttack => _underAttackRemaining > 0f;

    /// <summary>True while a running Deconstruct waits for the under-attack window to pass.</summary>
    public bool IsDeconstructPaused => _isDeconstructing && IsUnderAttack;

    /// <summary>
    /// Every hit a building takes is enemy damage (missed shots never land); it opens the
    /// under-attack window that blocks Deconstruct and Demolish and pauses a running Deconstruct.
    /// </summary>
    public override void TakeDamage(int amount)
    {
        if (_simulation != null && !_isNetworkProxy)
        {
            if (amount <= 0 || !IsAlive)
            {
                return;
            }

            _simulation.DamageBuilding(_id, amount);
            if (BoundState is BuildingState state)
            {
                _underAttackRemaining = state.UnderAttackRemaining;
                ApplyDamage(state.Hp, amount);
            }

            return;
        }

        if (amount > 0 && IsAlive && !_isNetworkProxy)
        {
            _underAttackRemaining = Mathf.Max(_underAttackRemaining, GetUnderAttackSeconds(MatchController.FindFor(this)));
        }

        base.TakeDamage(amount);
    }

    /// <summary>
    /// Starts taking this building apart through the match (a share of its construction time, or of
    /// a Construction site's progress; a site with no progress goes at once with its full cost back).
    /// Call through the Deconstruct Order, which checks it is allowed.
    /// </summary>
    internal void BeginDeconstruct(MatchController match)
    {
        if (_simulation == null || _isDeconstructing || !IsAlive)
        {
            return;
        }

        _simulation.BeginDeconstruct(_id);
        if (BoundState is BuildingState state)
        {
            SyncView(state);
        }
    }

    /// <summary>
    /// Stops a running Deconstruct at no cost; the building goes back to working. Also called by the
    /// match when an HQ being Deconstructed loses the Side's other finished HQ.
    /// </summary>
    internal void CancelDeconstruct()
    {
        if (_simulation == null || !_simulation.CancelDeconstruct(_id))
        {
            return;
        }

        if (BoundState is BuildingState state)
        {
            SyncView(state);
        }
    }

    /// <summary>On a LAN Guest: shows the Host's Deconstruct progress and under-attack countdown.</summary>
    internal void ApplyReplicatedRemovalState(bool deconstructing, float progress, float underAttackSeconds)
    {
        if (!_isNetworkProxy)
        {
            return;
        }

        bool changed = _isDeconstructing != deconstructing;
        _isDeconstructing = deconstructing;
        _deconstructDuration = deconstructing ? 1f : 0f;
        _deconstructElapsed = deconstructing ? Mathf.Clamp(progress, 0f, 1f) : 0f;
        _underAttackRemaining = Mathf.Max(0f, underAttackSeconds);
        if (changed)
        {
            ApplyVisualState();
        }
    }

    /// <summary>
    /// Takes this view out of the match after the match removed its building without a death (a
    /// finished Deconstruct): it frees its footprint, tells its dependants it is gone (Workers, its
    /// Robot Factory) and is freed. An HQ Deconstruct finishes only while the Side keeps another
    /// finished HQ: losing that HQ cancels it (MatchController.Hqs.cs).
    /// </summary>
    private void LeaveMatch()
    {
        _isDeconstructing = false;
        MarkRemoved();
        ReleaseFootprint();
        NotifyDestroyedOnce();
        QueueFree();
    }

    private static float GetUnderAttackSeconds(MatchController? match)
    {
        MatchConfig? config = match?.Config;
        return config != null ? config.RemovalUnderAttackSeconds : MatchConfigSnapshot.GetDefault().RemovalUnderAttackSeconds;
    }
}
