using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.People;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of moods: all about its own Side's, and of another's the shelf of a Commons it sees, unless that is locked.</summary>
public static partial class Observer
{
    private static MoodView? MoodViewOf(Match match, SideId side)
    {
        if (match.MoodOf(side) is not SideMood mood)
        {
            return null;
        }

        ValueList<ComfortRecord> comforts = match.FactionOf(side).Mood!.Comforts;
        return new MoodView(
            mood.Step,
            [.. match.MoodCausesOf(side)],
            [.. comforts.Select((comfort, i) => new ComfortView(comfort.Good, mood.Comforts[i].IsHad, mood.Comforts[i].Cycles, mood.Comforts[i].IsHabit))],
            mood.IsWalkout ? WishViewOf(match, side, mood) : null);
    }

    private static WishView WishViewOf(Match match, SideId side, SideMood mood)
    {
        GoodAmount? wish = match.WishOf(side);
        int brought = 0;
        if (wish is GoodAmount asked && match.TierStateOf(side) is { } tier && match.Stores is LocalStores stores && stores.At(tier.Hq)?.Bill is GoodsStore bill)
        {
            brought = SimMath.Min(asked.Amount, bill.Held(stores.IndexOf(asked.Good)));
        }

        return new WishView(match.CountWalkedOut(side), wish?.Good, mood.WishAmount, brought, mood.WishTicks / TickRate.TicksPerSecond, mood.IsPromised);
    }

    private static CommonsView? CommonsViewOf(Match match, BuildingState building, bool team)
    {
        if (match.CommonsOf(building) is not CommonsState commons || match.FactionOf(building.Side).Mood is not MoodRecord mood)
        {
            return null;
        }

        return new CommonsView(
            commons.IsLocked,
            team || !commons.IsLocked ? [.. commons.Rows.Select(row => mood.Comforts[row.Comfort].Good)] : [],
            team ? match.PeopleNearCommons(building.Side).Near.Find(near => near.Commons == building).People : null);
    }
}
