namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The rules that Map events share in a mode where Goods lie somewhere and people may fight: what is won lies on the ground until somebody fetches it, what is asked for is carried or driven there, and the white stones keep the peace.
/// </summary>
public sealed record OpenCountryRecord
{
    /// <summary>How long what an event gives lies where it was put down, in seconds.</summary>
    public float PrizeSeconds { get; init; }

    /// <summary>For how long the white stones don't protect one who attacked, in seconds.</summary>
    public float TruceSeconds { get; init; }

    /// <summary>How long the stones stay after their event, in seconds.</summary>
    public float StonesSeconds { get; init; }

    /// <summary>How many Carts a Side may send to one event.</summary>
    public int MostCarts { get; init; }

    /// <summary>What a promise of help that wasn't kept costs, in Renown.</summary>
    public int BrokenPledgeRenown { get; init; }

    /// <summary>How many other events come before one that nobody answered comes again.</summary>
    public int EventsBetweenReturns { get; init; }

    internal bool IsSane => PrizeSeconds > 0f && TruceSeconds >= 0f && StonesSeconds >= 0f && MostCarts >= 0 && BrokenPledgeRenown >= 0;
}
