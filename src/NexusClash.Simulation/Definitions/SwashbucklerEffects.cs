namespace NexusClash.Simulation.Definitions;

/// <summary>
/// Passive: after <paramref name="QuietSeconds"/> in which the Hero neither hit an enemy nor was hit by one, the next enemy hit does nothing to it.
/// An attacker within <paramref name="Reach"/> then takes <paramref name="DamageFactor"/> times the damage of the Hero's own attack at once.
/// </summary>
public sealed record Riposte(float QuietSeconds, float Reach, float DamageFactor) : AbilityEffect;

/// <summary>
/// Cast at a point within <paramref name="EdgeReach"/> of a building its Team sees or of a Cliff edge: the Hero swings to the free ground there at
/// <paramref name="Speed"/> metres per second, over everything. Enemy Units within <paramref name="PathRadius"/> of its way take
/// <paramref name="Damage"/> and are pushed <paramref name="PushMetres"/> as it passes.
/// </summary>
public sealed record SwingToEdge(float Speed, float EdgeReach, float PathRadius, int Damage, float PushMetres, float PushSpeed) : AbilityEffect
{
    internal override void RequireSane(string owner)
    {
        Require(Speed > 0f && EdgeReach > 0f, owner, "swings nowhere, or without a speed");
        Require(!(PushMetres > 0f) || PushSpeed > 0f, owner, "pushes without a speed");
    }
}

/// <summary>
/// Cast: every enemy Unit within <paramref name="Radius"/> takes <paramref name="Damage"/>, then the one of them left with the least HP
/// takes <paramref name="WeakestDamage"/> more.
/// </summary>
public sealed record BladeFlurry(float Radius, int Damage, int WeakestDamage) : AbilityEffect;

/// <summary>Passive: each hit of the Hero on an enemy moves up to <paramref name="Amount"/> of the Good its Side has most of to the Hero's own Side.</summary>
public sealed record StealOnHit(int Amount) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Amount >= 1, owner, "steals nothing");
}

/// <summary>
/// Cast on a finished enemy building: while the Hero stands beside it, it loses <paramref name="HpShareLost"/> of its full HP over
/// <paramref name="Seconds"/>. When that is done, it stops working until it is back at full HP. It ends early when the Hero moves, is stunned or gets another Order.
/// </summary>
public sealed record GutBuilding(float Seconds, float HpShareLost) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Seconds > 0f && HpShareLost is > 0f and <= 1f, owner, "would never end, or do nothing");
}
