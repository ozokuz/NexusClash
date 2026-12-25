using System;

namespace NexusClash.Simulation.Definitions;

/// <summary>What a condition changes about a Unit. Resources and Keyframes hold the numbers: append only.</summary>
public enum UnitConditionKind
{
    /// <summary>How fast it moves, by a factor.</summary>
    MoveSpeed = 0,

    /// <summary>How fast it attacks, by a factor.</summary>
    AttackSpeed = 1,

    /// <summary>The damage it deals, by a factor.</summary>
    DamageDealt = 2,

    /// <summary>The damage it takes, by a factor.</summary>
    DamageTaken = 3,

    /// <summary>It can't move, attack, work or cast.</summary>
    Stunned = 4,

    /// <summary>It can't cast.</summary>
    Silenced = 5,

    /// <summary>The damage it takes from the Side that marked it, by a factor.</summary>
    Marked = 6,

    /// <summary>So much damage is taken from it before its HP.</summary>
    Armour = 7,

    /// <summary>Its shield blocks every shot.</summary>
    BlocksShots = 8,

    /// <summary>Damage takes it down to 1 HP and no further.</summary>
    Undying = 9,

    /// <summary>It can only attack its opponent, which only a <see cref="ChallengeUnit"/> gives it.</summary>
    Challenged = 10,

    /// <summary>It sees no further than so many metres.</summary>
    SightLimit = 11,

    /// <summary>It lives through the next strike of a weapon that would kill it (<see cref="WeaponRecord.KillsUser"/>), which uses this up.</summary>
    SurvivesStrike = 12,

    /// <summary>It is drawn larger, and nothing else.</summary>
    Enlarged = 13,

    /// <summary>Enemy Units within so many metres of it must attack it.</summary>
    Taunting = 14,

    /// <summary>It must attack a taunting Unit near it, which only that Unit's <see cref="Taunting"/> gives it.</summary>
    Taunted = 15,

    /// <summary>How fast it moves to where a Hero of its Side was, by a factor, which only a <see cref="KnownWays"/> gives it. Its enemies aren't told.</summary>
    KnowsTheWay = 16,
}

/// <summary>
/// A condition an ability, a Unit or a building puts on a Unit for <paramref name="Seconds"/>. Two of the
/// same kind don't add up: the strongest counts for as long as it lasts, and one given again starts its
/// time anew. Different kinds combine, and so do a factor that helps and one that hurts.
/// </summary>
/// <param name="Kind">What it changes.</param>
/// <param name="Seconds">How long it lasts; <see cref="Forever"/> for armour that stays until it is used up.</param>
/// <param name="Strength">The factor, the amount of armour or the metres a taunt reaches; unused for one that is only there or not.</param>
public sealed record UnitCondition(UnitConditionKind Kind, float Seconds, float Strength = 1f)
{
    public const float Forever = float.PositiveInfinity;

    /// <summary>The factor whose change is <paramref name="share"/> larger: 1.4 becomes 1.48 at 0.2, and 0.5 becomes 0.4.</summary>
    internal static float StrongerFactor(float factor, float share) => SimMath.Max(0f, 1f + ((factor - 1f) * (1f + share)));

    /// <summary>It with a factor that changes more, more armour, or for one that is only there or not, a longer time.</summary>
    internal UnitCondition StrongerBy(float share) => Kind switch
    {
        UnitConditionKind.MoveSpeed or UnitConditionKind.AttackSpeed or UnitConditionKind.DamageDealt or UnitConditionKind.DamageTaken
            or UnitConditionKind.Marked => this with { Strength = StrongerFactor(Strength, share) },
        UnitConditionKind.Armour => this with { Strength = Strength * (1f + share) },
        _ => this with { Seconds = Seconds * (1f + share) },
    };

    /// <summary>Refuses conditions of <paramref name="owner"/> that do nothing, or that only the match itself gives.</summary>
    internal static void RequireSane(ValueList<UnitCondition> conditions, string owner)
    {
        foreach (UnitCondition condition in conditions)
        {
            if (condition.Kind is UnitConditionKind.Challenged or UnitConditionKind.Taunted or UnitConditionKind.KnowsTheWay || !(condition.Seconds > 0f) || !(condition.Strength >= 0f) || !float.IsFinite(condition.Strength))
            {
                throw new ArgumentException($"{owner} gives {condition.Kind} for {condition.Seconds} s at {condition.Strength}.");
            }
        }
    }
}

/// <summary>Whom an <see cref="AffectUnits"/> works on.</summary>
public enum AffectedUnits
{
    /// <summary>The Hero itself.</summary>
    Self = 0,

    /// <summary>Other Units of the Hero's own Side.</summary>
    OwnSide = 1,

    /// <summary>Enemy Units the Hero's Side sees.</summary>
    Enemies = 2,

    /// <summary>Every Unit of the Hero's Team, the Hero itself included.</summary>
    Team = 3,
}
