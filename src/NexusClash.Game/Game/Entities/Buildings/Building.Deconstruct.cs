using Godot;
using NexusClash.Match;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings;

public sealed partial class Building
{
    private bool isDeconstructing;
    private float deconstructDuration;
    private float deconstructElapsed;
    private float underAttackRemaining;

    /// <summary>True while this building or Construction site takes itself apart (a Deconstruct).</summary>
    public bool IsDeconstructing => isDeconstructing;

    /// <summary>How far the running Deconstruct is, from 0 to 1.</summary>
    public float DeconstructProgress => deconstructDuration <= 0f ? 0f : Mathf.Clamp(deconstructElapsed / deconstructDuration, 0f, 1f);

    /// <summary>Seconds of Deconstruct work left, not counting pauses under attack.</summary>
    public float DeconstructRemainingSeconds => isDeconstructing ? Mathf.Max(0f, deconstructDuration - deconstructElapsed) : 0f;

    /// <summary>Seconds left until enemy damage no longer blocks a Deconstruct or Demolish; 0 when not under attack.</summary>
    public float UnderAttackSecondsRemaining => underAttackRemaining;

    /// <summary>True while this building has taken enemy damage recently enough to block Deconstruct and Demolish.</summary>
    public bool IsUnderAttack => underAttackRemaining > 0f;

    /// <summary>True while a running Deconstruct waits for the under-attack window to pass.</summary>
    public bool IsDeconstructPaused => isDeconstructing && IsUnderAttack;

    /// <summary>
    /// Every hit a building takes is enemy damage (missed shots never land); it opens the
    /// under-attack window that blocks Deconstruct and Demolish and pauses a running Deconstruct.
    /// </summary>
    public override void TakeDamage(int amount)
    {
        if (amount > 0 && IsAlive && !isNetworkProxy)
        {
            underAttackRemaining = Mathf.Max(underAttackRemaining, GetUnderAttackSeconds(MatchController.FindFor(this)));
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
        if (isDeconstructing || !IsAlive)
        {
            return;
        }

        if (isUnderConstruction && constructionElapsed <= 0f)
        {
            Refund(match, 1f);
            RemoveFromMatch(match);
            return;
        }

        isDeconstructing = true;
        deconstructElapsed = 0f;
        float fullConstructionSeconds = ResolveTuning(buildingType, match.Config).ConstructionSeconds;
        MatchConfig? config = match.Config;
        float durationFraction = config != null ? config.DeconstructDurationFraction : MatchConfigSnapshot.GetDefault().DeconstructDurationFraction;
        deconstructDuration = (isUnderConstruction ? constructionElapsed : fullConstructionSeconds) * durationFraction;
        ApplyVisualState();
        if (deconstructDuration <= 0f)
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
        if (!isDeconstructing)
        {
            return;
        }

        isDeconstructing = false;
        deconstructElapsed = 0f;
        deconstructDuration = 0f;
        ApplyVisualState();
    }

    /// <summary>On a LAN Guest: shows the Host's Deconstruct progress and under-attack countdown.</summary>
    internal void ApplyReplicatedRemovalState(bool deconstructing, float progress, float underAttackSeconds)
    {
        if (!isNetworkProxy)
        {
            return;
        }

        bool changed = isDeconstructing != deconstructing;
        isDeconstructing = deconstructing;
        deconstructDuration = deconstructing ? 1f : 0f;
        deconstructElapsed = deconstructing ? Mathf.Clamp(progress, 0f, 1f) : 0f;
        underAttackRemaining = Mathf.Max(0f, underAttackSeconds);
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

        bool wasUnderAttack = underAttackRemaining > 0f;
        if (wasUnderAttack)
        {
            underAttackRemaining = Mathf.Max(0f, underAttackRemaining - tickSeconds);
        }

        if (!isDeconstructing || wasUnderAttack || match.HasMatchEnded)
        {
            return;
        }

        deconstructElapsed += tickSeconds;
        if (deconstructElapsed >= deconstructDuration)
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
        BuildingTuning tuning = ResolveTuning(buildingType, match.Config);
        Stockpile stockpile = match.GetStockpile(Side);
        stockpile.Add(GoodType.Wood, Mathf.FloorToInt(tuning.WoodCost * fraction));
        stockpile.Add(GoodType.Ore, Mathf.FloorToInt(tuning.OreCost * fraction));
    }

    /// <summary>
    /// Takes this building out of the match without dying: it frees its footprint, tells its
    /// dependants it is gone (Workers, its Robot Factory) and is freed. An HQ Deconstruct finishes only
    /// while the Side keeps another finished HQ: losing that HQ cancels it (MatchController.Hqs.cs).
    /// </summary>
    private void RemoveFromMatch(MatchController match)
    {
        isDeconstructing = false;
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
        new(isDeconstructing, deconstructDuration, deconstructElapsed, underAttackRemaining);

    private void RestoreDeconstructKeyframe(DeconstructKeyframe keyframe)
    {
        isDeconstructing = keyframe.IsDeconstructing;
        deconstructDuration = keyframe.Duration;
        deconstructElapsed = keyframe.Elapsed;
        underAttackRemaining = keyframe.UnderAttackRemaining;
    }

    private void AppendDeconstructStateHash(StateHasher hasher)
    {
        hasher.Add(isDeconstructing);
        hasher.Add(deconstructDuration);
        hasher.Add(deconstructElapsed);
        hasher.Add(underAttackRemaining);
    }
}
