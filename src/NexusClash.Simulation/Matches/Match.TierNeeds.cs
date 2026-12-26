using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What a Tier wants of a Side before its HQ closes for it (<see cref="TierNeedRecord"/>). Whoever makes the match know about one of them (beds, meals, Storms,
/// comforts, charge) counts it in <see cref="ProvidedFor"/>; the check, the view and the panel need no change.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far <paramref name="side"/> has come with <paramref name="need"/>, counted as its <see cref="TierNeedRecord.Amount"/> is; null while no rule of the match looks at that kind, and then it counts as met.</summary>
    internal int? ProvidedFor(SideId side, TierNeedRecord need) => need.Kind switch
    {
        TierNeedKind.StormsWithNobodyOutside => WeatherOf(side)?.SafeStorms,

        // A ticket that brings the thing adds its line here: #179 beds and meals, #182 comforts and Houses, #183 charge, dry places and maintenance.
        _ => null,
    };

    internal bool IsMet(SideId side, TierNeedRecord need) => ProvidedFor(side, need) is not int provided || provided >= need.Amount;

    private bool MeetsNeeds(SideId side, TierRecord tier)
    {
        foreach (TierNeedRecord need in tier.Needs)
        {
            if (!IsMet(side, need))
            {
                return false;
            }
        }

        return true;
    }
}
