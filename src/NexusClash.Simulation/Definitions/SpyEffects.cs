namespace NexusClash.Simulation.Definitions;

/// <summary>Passive: every enemy Unit the Hero hits, with its weapon or thrown blades (<see cref="BladeFan"/>), gets <paramref name="Conditions"/> right after the hit.</summary>
public sealed record ConditionsOnHit(ValueList<UnitCondition> Conditions) : AbilityEffect
{
    internal override void RequireSane(string owner) => UnitCondition.RequireSane(Conditions, owner);
}

/// <summary>
/// Cast in a direction: <paramref name="Blades"/> fly in a fan <paramref name="SpreadDegrees"/> wide, each through every enemy on its way like a
/// <see cref="PiercingLine"/>, for <paramref name="Damage"/>. An enemy whose edge is within <paramref name="CloseRange"/> of the Hero takes up to
/// <paramref name="MostHitsClose"/> of those that reach it, one further off only the first.
/// </summary>
/// <param name="Width">How wide the way of one blade is, in metres.</param>
public sealed record BladeFan(int Blades, float SpreadDegrees, float Length, float Width, int Damage, float CloseRange, int MostHitsClose) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Blades >= 1 && Length > 0f && MostHitsClose >= 1, owner, "throws nothing");

    /// <summary>How far blade <paramref name="index"/> flies to the side of where the fan is thrown, in radians.</summary>
    public float AngleOf(int index) => Blades < 2 ? 0f : (float)(SpreadDegrees * SimMath.Pi / 180.0) * ((index / (Blades - 1f)) - 0.5f);
}

/// <summary>Passive: the Hero's player sees the Stockpile of every Side that has a building in the Hero's own sight, for as long as it is.</summary>
public sealed record KnownStockpiles : AbilityEffect;

/// <summary>Cast on an enemy building that makes Goods: the next batch it finishes gives nothing. Its Side learns of it only then.</summary>
public sealed record SpoilBatch : AbilityEffect;
