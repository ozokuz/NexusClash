using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What a Tier wants of a Side before its HQ closes for it (<see cref="TierNeedRecord"/>). Whoever makes the match know about one of them (beds, meals, Storms,
/// comforts, charge) counts it in <see cref="ProvidedFor"/>; the check, the view and the panel need no change.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far <paramref name="side"/> has come with <paramref name="need"/>, counted as <see cref="WantedFor"/> does; null while no rule of the match looks at that kind, and then it counts as met.</summary>
    internal int? ProvidedFor(SideId side, TierNeedRecord need) => need.Kind switch
    {
        // A ticket that brings the thing adds its line here: #183 charge, dry places and maintenance.
        TierNeedKind.Beds => Definitions.HasHousing(FactionOf(side)) && Mode.People != null ? BedsOf(side) : null,
        TierNeedKind.Meals => FoodOf(side)?.Meals,
        TierNeedKind.UpgradedHouses when Mode.People is { HomeUpgrades.Count: > 0 } && Definitions.HasHousing(FactionOf(side)) =>
            CountHomes(side) is ( > 0 and int all, int upgraded) ? upgraded * 100 / all : 0,
        TierNeedKind.StormsWithNobodyOutside => WeatherOf(side)?.SafeStorms,
        TierNeedKind.Comforts => MoodOf(side)?.WholeHalves / HalvesPerComfort,
        TierNeedKind.NoGrumbling => MoodOf(side) is People.SideMood mood ? (mood.HasEndedWell ? 1 : 0) : null,
        _ => null,
    };

    /// <summary>How much of <paramref name="need"/> it takes for <paramref name="side"/> now: what the Tier says, or one for each Unit where a need is for everybody.</summary>
    internal int WantedFor(SideId side, TierNeedRecord need) => need.Kind switch
    {
        TierNeedKind.Beds => (HalfPlacesUsedBy(side) + 1) / UnitRecord.WholePlace,
        TierNeedKind.Meals => FoodOf(side)?.Eaters ?? 0,
        TierNeedKind.NoGrumbling => 1,
        _ => need.Amount,
    };

    internal bool IsMet(SideId side, TierNeedRecord need) => ProvidedFor(side, need) is not int provided || provided >= WantedFor(side, need);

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
