using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tiers;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What a Tier wants of a Side before its HQ closes for it (<see cref="TierNeedRecord"/>). Whoever makes the match know about one of them (beds, meals, Storms,
/// comforts) counts it in <see cref="ProvidedFor"/>; the check, the view and the panel need no change.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far <paramref name="side"/> has come with <paramref name="need"/>, counted as <see cref="WantedFor"/> does, at a colony only with what is around that (<paramref name="colony"/>); null for what nobody of the Side wants or this world doesn't have: that counts as met and shows nowhere.</summary>
    internal int? ProvidedFor(SideId side, TierNeedRecord need, ColonyLife? colony = null) => need.Kind switch
    {
        TierNeedKind.Beds => Definitions.HasHousing(FactionOf(side)) && Mode.People != null ? colony?.Beds ?? BedsOf(side) : null,
        TierNeedKind.Meals => colony is ColonyLife there && Eats(side) ? there.Meals : FoodOf(side)?.Meals,
        TierNeedKind.UpgradedHouses when Mode.People is { HomeUpgrades.Count: > 0 } && Definitions.HasHousing(FactionOf(side)) =>
            (colony is ColonyLife there ? (there.Homes, there.UpgradedHomes) : CountHomes(side)) is ( > 0 and int all, int upgraded) ? upgraded * 100 / all : 0,
        TierNeedKind.StormsWithNobodyOutside => WeatherOf(side)?.SafeStorms,
        TierNeedKind.Comforts => MoodOf(side)?.WholeHalves / HalvesPerComfort,
        TierNeedKind.NoGrumbling => MoodOf(side) is People.SideMood mood ? (mood.HasEndedWell ? 1 : 0) : null,
        TierNeedKind.Charge => NeedOf(side, NeedKind.Charge)?.Have,
        TierNeedKind.DryPlaces => NeedOf(side, NeedKind.DryPlace)?.Have,
        TierNeedKind.Maintenance => NeedOf(side, NeedKind.Care) is NeedState care ? (care.Want == 0 ? 100 : care.Have * 100 / care.Want) : null,
        TierNeedKind.NoGuests => TierStateOf(side) is { } state && HasRoomsForGuests(colony?.Hq ?? state.Hq) ? 0 : null,
        _ => null,
    };

    /// <summary>How much of <paramref name="need"/> it takes for <paramref name="side"/> now: what the Tier says, or one for each Unit where a need is for everybody.</summary>
    internal int WantedFor(SideId side, TierNeedRecord need, ColonyLife? colony = null) => need.Kind switch
    {
        TierNeedKind.Beds => ((colony?.HalfPlaces ?? HalfPlacesUsedBy(side)) + 1) / UnitRecord.WholePlace,
        TierNeedKind.Meals => colony?.Eaters ?? FoodOf(side)?.Eaters ?? 0,
        TierNeedKind.NoGrumbling or TierNeedKind.NoGuests => 1,
        TierNeedKind.Charge => NeedOf(side, NeedKind.Charge)?.Want ?? 0,
        TierNeedKind.DryPlaces => NeedOf(side, NeedKind.DryPlace)?.Want ?? 0,
        _ => need.Amount,
    };

    internal bool IsMet(SideId side, TierNeedRecord need, ColonyLife? colony = null) => ProvidedFor(side, need, colony) is not int provided || provided >= WantedFor(side, need, colony);

    /// <summary>What <paramref name="tier"/> wants before the HQ closes for it: what its data say, and that nobody was promised a place in there for the Storm.</summary>
    internal static IEnumerable<TierNeedRecord> NeedsOf(TierRecord tier) => tier.Needs.Append(new TierNeedRecord(TierNeedKind.NoGuests));

    private bool MeetsNeeds(SideId side, TierRecord tier, ColonyLife? colony)
    {
        foreach (TierNeedRecord need in NeedsOf(tier))
        {
            if (!IsMet(side, need, colony))
            {
                return false;
            }
        }

        return true;
    }
}
