namespace NexusClash.Simulation.Definitions;

/// <summary>Passive: after <paramref name="AfterSeconds"/> without damage, the next hit on the Hero does no damage. What else the hit does to it, such as a stun, still counts.</summary>
public sealed record IgnoreHit(float AfterSeconds) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(AfterSeconds > 0f, owner, "ignores every hit");
}

/// <summary>
/// Cast on an enemy Unit: the Hero flies at it over other Units, but not over Cliffs, buildings and Deposits, and follows it while it sees it and the way stays free.
/// If that Unit is within <paramref name="Reach"/> of its edge where it lands, it takes <paramref name="Damage"/> and <paramref name="DamagePerMetre"/>
/// more for each metre flown, and <paramref name="Conditions"/>.
/// </summary>
/// <param name="Speed">Metres per second.</param>
public sealed record FlyAtUnit(float Speed, float Reach, int Damage, float DamagePerMetre, ValueList<UnitCondition> Conditions) : AbilityEffect
{
    internal override void RequireSane(string owner)
    {
        Require(Speed > 0f, owner, "flies without a speed");
        UnitCondition.RequireSane(Conditions, owner);
    }

    internal int DamageAfter(float metres) => Damage + (int)SimMath.Floor((metres * DamagePerMetre) + 0.5f);
}

/// <summary>Passive: the Side's Units move <paramref name="MoveFactor"/> times as fast while their Order leads to within <paramref name="Radius"/> of a place the Hero was at in the last <paramref name="Seconds"/>.</summary>
public sealed record KnownWays(float Radius, float Seconds, float MoveFactor) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Radius > 0f && Seconds > 0f && MoveFactor >= 1f, owner, "slows down those it should help, or never helps");
}
