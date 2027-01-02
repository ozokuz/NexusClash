using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tiers;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What a Tier wants of a Side before its HQ closes for it (<see cref="TierNeedRecord"/>). Whoever makes the match know about one of them (beds, meals, Storms,
/// comforts) counts it in <see cref="StandingOn"/>; the check, the view and the panel need no change.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// How far <paramref name="side"/> has come with <paramref name="need"/> and how much of it it takes now, at a colony only with what is around that (<paramref name="colony"/>): what the
    /// Tier says, or one for each Unit where a need is for everybody. Null for what nobody of the Side wants or this world doesn't have: that counts as met and shows nowhere.
    /// </summary>
    internal NeedState? StandingOn(SideId side, TierNeedRecord need, ColonyLife? colony = null)
    {
        switch (need.Kind)
        {
            case TierNeedKind.Beds:
                return Definitions.HasHousing(FactionOf(side)) && Mode.People != null
                    ? new(colony?.Beds ?? BedsOf(side), ((colony?.HalfPlaces ?? HalfPlacesUsedBy(side)) + 1) / UnitRecord.WholePlace) : null;
            case TierNeedKind.Meals when colony is ColonyLife there && Eats(side):
                return new(there.Meals, there.Eaters);
            case TierNeedKind.Meals:
                return FoodOf(side) is FoodState food ? new(food.Meals, colony?.Eaters ?? food.Eaters) : null;
            case TierNeedKind.Charge:
                return NeedOf(side, NeedKind.Charge);
            case TierNeedKind.DryPlaces:
                return NeedOf(side, NeedKind.DryPlace);
        }

        int? provided = need.Kind switch
        {
            TierNeedKind.UpgradedHouses when Mode.People is { HomeUpgrades.Count: > 0 } && Definitions.HasHousing(FactionOf(side)) =>
                (colony is ColonyLife there ? (there.Homes, there.UpgradedHomes) : CountHomes(side)) is ( > 0 and int all, int upgraded) ? upgraded * 100 / all : 0,
            TierNeedKind.StormsWithNobodyOutside => CanAnyStormHarm(side) ? WeatherOf(side)?.SafeStorms : null,
            TierNeedKind.Comforts => MoodOf(side)?.WholeHalves / HalvesPerComfort,
            TierNeedKind.NoGrumbling => MoodOf(side) is People.SideMood mood ? (mood.HasEndedWell ? 1 : 0) : null,
            TierNeedKind.Maintenance => NeedOf(side, NeedKind.Care) is NeedState care ? (care.Want == 0 ? 100 : care.Have * 100 / care.Want) : null,
            TierNeedKind.NoGuests => TierStateOf(side) is { } state && HasRoomsForGuests(colony?.Hq ?? state.Hq) ? 0 : null,
            _ => null,
        };
        return provided is int have ? new(have, need.Kind is TierNeedKind.NoGrumbling or TierNeedKind.NoGuests ? 1 : need.Amount) : null;
    }

    internal bool IsMet(SideId side, TierNeedRecord need, ColonyLife? colony = null) => StandingOn(side, need, colony) is not { Missing: > 0 };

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
