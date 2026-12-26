using System;

namespace NexusClash.Data;

/// <summary>
/// Marks a number that the pace of a Match mode changes (<c>PaceRecord</c> in the simulation has the rules), so that a text which names it says
/// what it comes to in the match. A test finds an ability's number without its mark.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class PacedAttribute(PacedBy by) : Attribute
{
    public PacedBy By => by;
}

/// <summary>Which part of a pace changes a number.</summary>
public enum PacedBy
{
    Speed,
    Hp,
    Damage,

    /// <summary>Damage for each of something: it keeps its fraction.</summary>
    DamageRate,
    Healing,
}
