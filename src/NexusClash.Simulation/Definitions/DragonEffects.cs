namespace NexusClash.Simulation.Definitions;

/// <summary>Passive: the Hero has <paramref name="HpPerLevel"/> more maximum HP for each level of its Side's Hoard (<see cref="HoardRecord"/>), and keeps its share of HP as that changes.</summary>
public sealed record HoardHealth(int HpPerLevel) : AbilityEffect;

/// <summary>
/// Cast in a direction: a line <paramref name="Width"/> metres wide and <paramref name="Length"/> long does <paramref name="Damage"/> to every enemy
/// on it, and its ground burns for <paramref name="Seconds"/>: every <paramref name="PulseSeconds"/>, the first at once, enemies there take <paramref name="PulseDamage"/>.
/// </summary>
public sealed record BurningLine(float Width, float Length, int Damage, float Seconds, float PulseSeconds, int PulseDamage) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Length > 0f && Seconds > 0f && PulseSeconds > 0f, owner, "burns over no distance or for no time");
}

/// <summary>
/// Cast at a point its Team sees: the Hero flies there at <paramref name="Speed"/> metres per second, over Cliffs and buildings. Nothing hurts
/// it on the way. Where it lands, enemies within <paramref name="BlastRadius"/> take <paramref name="Damage"/>.
/// </summary>
public sealed record FlyToPoint(float Speed, float BlastRadius, int Damage) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Speed > 0f, owner, "flies without a speed");
}

/// <summary>
/// Passive: every <paramref name="EverySeconds"/>, the first time at once, the Hero learns for each enemy Side where the finished building stands
/// that was brought the most Goods in the last <paramref name="WindowSeconds"/>, and which Good that was most of.
/// </summary>
public sealed record DeliveryScent(float EverySeconds, float WindowSeconds) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(EverySeconds > 0f && WindowSeconds > 0f, owner, "learns always, or never");
}

/// <summary>
/// Cast on a Deposit: the Hero takes up to <paramref name="Amount"/> of its Yield, is out of the match for <paramref name="AwaySeconds"/>, and comes
/// back where it left with that for its Side's Goods. Its Orders are over.
/// </summary>
/// <param name="ReturnDistance">How far from there it may land at the most when something stands there by then, in metres.</param>
/// <param name="IsFair">True when it follows the rules for Goods that cost their Side something: it pays the Freight from the Deposit, and takes
/// nothing from one that gives without end or that a rival uses, with Workers, a building or a stake.</param>
public sealed record FetchFromDeposit(int Amount, float AwaySeconds, float ReturnDistance, bool IsFair = false) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Amount >= 1 && AwaySeconds > 0f && ReturnDistance > 0f, owner, "is away for no time or for nothing, or can't land again");
}
