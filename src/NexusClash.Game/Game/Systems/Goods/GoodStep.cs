namespace NexusClash.Systems.Goods;

/// <summary>
/// How far a Good is from the ground, or what else sets it apart. The Stockpile bar groups the Goods by it, in this
/// order. It is for display only: no rule reads it.
/// </summary>
public enum GoodStep
{
    /// <summary>Gathered, hunted or grown.</summary>
    Raw,

    /// <summary>Made in one step from Raw resources.</summary>
    Simple,
    Skilled,
    Fine,

    /// <summary>What a Wonder is made of.</summary>
    Wonder,

    /// <summary>Left over when something else is made.</summary>
    ByProduct,

    /// <summary>Wanted by people and needed by nobody.</summary>
    Luxury,

    /// <summary>Of one Faction's own, outside the shared steps.</summary>
    Faction,
}
