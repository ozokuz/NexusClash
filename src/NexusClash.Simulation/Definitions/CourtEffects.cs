namespace NexusClash.Simulation.Definitions;

/// <summary>
/// Passive: the Side's own <paramref name="Units"/> within the radius deal <paramref name="DamageFactor"/> times their damage, and those of them that stand
/// Idle and can charge go for whoever hits the Hero, as far as their leash lets them.
/// </summary>
public sealed record GuardedByUnits(float Radius, float DamageFactor, ValueList<DefinitionId> Units) : AbilityEffect;

/// <summary>
/// Cast on an enemy Unit: a cloud follows it for <paramref name="Seconds"/>, into a building too, does <paramref name="DamagePerSecond"/> to it once a
/// second, the first at once, and lets it see no further than <paramref name="SightRange"/> metres. It ends when the Unit dies, not when the Hero does.
/// </summary>
public sealed record SwarmUnit(float Seconds, int DamagePerSecond, float SightRange) : AbilityEffect;

/// <summary>Passive: while the Hero stands Idle, the <paramref name="Units"/> its Side's buildings bring arrive beside it instead of at the building.</summary>
public sealed record ArrivalsAtHero(ValueList<DefinitionId> Units) : AbilityEffect;

/// <summary>
/// Cast on a finished building of a Faction with Neighbours (<see cref="NeighboursRecord"/>): for <paramref name="Seconds"/> it counts as
/// touching <paramref name="Neighbours"/> more that fit it, also above the most that count. It gives nothing to those it touches.
/// </summary>
public sealed record ExtraNeighbours(float Seconds, int Neighbours) : AbilityEffect;
