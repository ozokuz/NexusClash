using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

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
        if (amount > 0 && IsAlive && !_isNetworkProxy)
        {
            _underAttackRemaining = Mathf.Max(_underAttackRemaining, GetUnderAttackSeconds(MatchController.FindFor(this)));
        }

        base.TakeDamage(amount);
    }

    /// <summary>
    /// Starts taking this building apart over a share (DeconstructDurationFraction in
    /// match_rules.tres) of its construction time, or a Construction site over that share of its current progress. A site with no progress is removed at once with its full cost back.
    /// Call through the Deconstruct Order, which checks it is allowed.
    /// </summary>
    internal void BeginDeconstruct(MatchController match)
    {
        if (_isDeconstructing || !IsAlive)
        {
            return;
        }

        if (_isUnderConstruction && _constructionElapsed <= 0f)
        {
            Refund(match, 1f);
            RemoveFromMatch(match);
            return;
        }

        _isDeconstructing = true;
        _deconstructElapsed = 0f;
        float fullConstructionSeconds = ResolveTuning(_buildingType, match.Config).ConstructionSeconds;
        MatchConfig? config = match.Config;
        float durationFraction = config != null ? config.DeconstructDurationFraction : MatchConfigSnapshot.GetDefault().DeconstructDurationFraction;
        _deconstructDuration = (_isUnderConstruction ? _constructionElapsed : fullConstructionSeconds) * durationFraction;
        ApplyVisualState();
        if (_deconstructDuration <= 0f)
        {
            CompleteDeconstruct(match);
        }
    }

    /// <summary>
    /// Stops a running Deconstruct at no cost; the building goes back to working. Also called by the
    /// match when an HQ being Deconstructed loses the Side's other finished HQ.
    /// </summary>
    internal void CancelDeconstruct()
    {
        if (!_isDeconstructing)
        {
            return;
        }

        _isDeconstructing = false;
        _deconstructElapsed = 0f;
        _deconstructDuration = 0f;
        ApplyVisualState();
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

    private void TickDeconstruct(float tickSeconds, MatchController match)
    {
        if (!IsAlive)
        {
            return;
        }

        bool wasUnderAttack = _underAttackRemaining > 0f;
        if (wasUnderAttack)
        {
            _underAttackRemaining = Mathf.Max(0f, _underAttackRemaining - tickSeconds);
        }

        if (!_isDeconstructing || wasUnderAttack || match.HasMatchEnded)
        {
            return;
        }

        _deconstructElapsed += tickSeconds;
        if (_deconstructElapsed >= _deconstructDuration)
        {
            CompleteDeconstruct(match);
        }
    }

    private void CompleteDeconstruct(MatchController match)
    {
        MatchConfig? config = match.Config;
        float fraction = config != null ? config.DeconstructRefundFraction : MatchConfigSnapshot.GetDefault().DeconstructRefundFraction;
        Refund(match, fraction);
        RemoveFromMatch(match);
    }

    private void Refund(MatchController match, float fraction)
    {
        BuildingTuning tuning = ResolveTuning(_buildingType, match.Config);
        GoodAmounts refund = new(Mathf.FloorToInt(tuning.WoodCost * fraction), Mathf.FloorToInt(tuning.OreCost * fraction));
        match.Goods.Deposit(Side, GoodsContexts.At(this), refund);
    }

    /// <summary>
    /// Takes this building out of the match without dying: it frees its footprint, tells its
    /// dependants it is gone (Workers, its Robot Factory) and is freed. An HQ Deconstruct finishes only
    /// while the Side keeps another finished HQ: losing that HQ cancels it (MatchController.Hqs.cs).
    /// </summary>
    private void RemoveFromMatch(MatchController match)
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

    /// <summary>A running Deconstruct and the under-attack window in a keyframe (ADR 0009).</summary>
    internal readonly record struct DeconstructKeyframe(bool IsDeconstructing, float Duration, float Elapsed, float UnderAttackRemaining);

    private DeconstructKeyframe CaptureDeconstructKeyframe() =>
        new(_isDeconstructing, _deconstructDuration, _deconstructElapsed, _underAttackRemaining);

    private void RestoreDeconstructKeyframe(DeconstructKeyframe keyframe)
    {
        _isDeconstructing = keyframe.IsDeconstructing;
        _deconstructDuration = keyframe.Duration;
        _deconstructElapsed = keyframe.Elapsed;
        _underAttackRemaining = keyframe.UnderAttackRemaining;
    }

    private void AppendDeconstructStateHash(StateHasher hasher)
    {
        hasher.Add(_isDeconstructing);
        hasher.Add(_deconstructDuration);
        hasher.Add(_deconstructElapsed);
        hasher.Add(_underAttackRemaining);
    }
}
