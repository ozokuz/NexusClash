using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Tiers;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What people who walked out ask for, and how it gets to them. A wish names a Good its Side has in store or a way to make (<see cref="GoodsInReachOf"/>). Its Side decides
/// whether to pay: then the Good is part of the Bill on the main HQ, and haulers bring it like the rest of that.
/// </summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="side"/>'s people ask for; null when they ask for nothing.</summary>
    internal GoodAmount? WishOf(SideId side) => MoodOf(side) is { IsWalkout: true, WishGood: >= 0 } mood ? new GoodAmount(Definitions.Goods[mood.WishGood].Id, mood.WishAmount) : null;

    private GoodAmount? PromisedWishOf(SideId side) => MoodOf(side) is { IsPromised: true } ? WishOf(side) : null;

    /// <summary>
    /// Every Good <paramref name="side"/> can get at its Tier, from now on for as long as it likes: gathered at a Station it has or may build, or made in a building it has or may
    /// build from such Goods. What another Side has isn't in reach: nobody has to trade, and what an offer brought is in store by then.
    /// </summary>
    internal HashSet<DefinitionId> GoodsInReachOf(SideId side)
    {
        HashSet<DefinitionId> onMap = [.. _deposits.Where(deposit => deposit.IsForStations && IsGatherable(deposit)).Select(deposit => deposit.Good)];
        HashSet<DefinitionId> goods = [];
        HashSet<DefinitionId> standing = [.. _buildings.Where(building => building.Side == side && building.IsAlive).Select(building => building.Definition)];
        bool CanPay(GoodAmounts cost) => cost.All(amount => goods.Contains(amount.Good) || Goods.Available(side, GoodsContext.SideWide, amount.Good) >= amount.Amount);
        List<BuildingRecord> closed = [.. Definitions.Buildings.Where(building => standing.Contains(building.Id) || (building.Buildable && MayMake(side, building.Id, isBuilding: true).IsAllowed))];
        List<BuildingRecord> open = [];
        int before;
        do
        {
            before = goods.Count + open.Count;
            open.AddRange(closed.Where(building => standing.Contains(building.Id) || CanPay(building.Cost)));
            closed.RemoveAll(open.Contains);
            foreach (BuildingRecord building in open)
            {
                if (building.StationGood is DefinitionId gathered && (building.GathersAroundDeposits ? onMap.Count > 0 : onMap.Contains(gathered)))
                {
                    goods.Add(gathered);
                }

                foreach (FactoryRecipeRecord recipe in Definitions.RecipesOf(building.Id))
                {
                    if (MayMake(side, recipe.Id).IsAllowed && recipe.Inputs.All(input => goods.Contains(input.Good)) && (recipe.OnDeposit is not DefinitionId deposit || onMap.Contains(deposit)))
                    {
                        goods.UnionWith(recipe.Outputs.Select(output => output.Good));
                    }
                }
            }
        }
        while (goods.Count + open.Count > before);
        return goods;
    }

    /// <summary>What a wish names: first a habit they miss, then a comfort they don't have, then food if they are hungry, any other comfort, any food, and last whatever the Side has most of.</summary>
    private GoodAmount? ChooseWish(SideId side, SideMood mood, MoodRecord rules)
    {
        int people = UnitCountOf(side);
        HashSet<DefinitionId> inReach = GoodsInReachOf(side);
        bool CanGet(GoodAmount wish) => inReach.Contains(wish.Good) || Goods.Available(side, GoodsContext.SideWide, wish.Good) >= wish.Amount;
        IEnumerable<GoodAmount> Comforts(System.Func<ComfortState, bool> counts) => rules.Comforts.Where((_, i) => counts(mood.Comforts[i]))
            .Select(comfort => new GoodAmount(comfort.Good, SimMath.Max(1, (people + comfort.PeoplePerGood - 1) / comfort.PeoplePerGood)));
        GoodAmount[] meals = [.. (FactionOf(side).NeedFor(NeedKind.Food)?.Choices ?? []).Select(meal => meal with { Amount = meal.Amount * people })];
        GoodAmount[] wishes =
        [
            .. Comforts(comfort => comfort is { IsHabit: true, IsHad: false }), .. Comforts(comfort => !comfort.IsHad), .. IsHungry(side) ? meals : [], .. Comforts(_ => true), .. meals,
            .. Goods.Available(side, GoodsContext.SideWide).OrderByDescending(held => held.Amount),
        ];
        foreach (GoodAmount wish in wishes)
        {
            if (CanGet(wish))
            {
                return wish;
            }
        }

        return null;
    }

    private OrderRejection AnswerWish(SideId issuer, MatchOrder order)
    {
        if (order.Value is not (0 or 1))
        {
            return OrderRejection.InvalidOrder;
        }

        if (WishOf(issuer) == null)
        {
            return OrderRejection.NobodyWishes;
        }

        SideMood mood = MoodOf(issuer)!;
        if (mood.IsPromised == (order.Value == 1))
        {
            return OrderRejection.AlreadySet;
        }

        mood.IsPromised = order.Value == 1;
        SizeHqBill(issuer);
        return OrderRejection.None;
    }

    /// <summary>Everything the HQ of <paramref name="side"/> with <paramref name="state"/> is brought: the Bill of its next Tier while it grows, and at the main one a wish that the Side means to grant.</summary>
    internal GoodAmounts BillOf(SideId side, SideTier state) =>
        [.. state is { IsUpgrading: true, IsClosed: false } ? DueFor(side, state) : [], .. state == TierStateOf(side) && PromisedWishOf(side) is GoodAmount wish ? new[] { wish } : []];

    private void SizeHqBill(SideId side) => SizeBill(side, TierStateOf(side));

    /// <summary>Makes the Bill on the HQ with <paramref name="state"/> ask for what it should, and takes it off when that is nothing. Not while the HQ is closed.</summary>
    private void SizeBill(SideId side, SideTier? state)
    {
        if (state is not { IsClosed: false } || _stores?.At(state.Hq) is not BuildingStores at)
        {
            return;
        }

        GoodAmounts due = BillOf(side, state);
        if (!due.IsEmpty)
        {
            Spill(_stores.SetBill(state.Hq, due), at.Position);
        }
        else if (at.Bill != null)
        {
            Spill(_stores.DropBill(state.Hq), at.Position);
        }
    }

    /// <summary>Hands out what <paramref name="side"/> promised once all of it lies on the Bill; true when it did.</summary>
    private bool TakeWish(SideId side, SideMood mood)
    {
        if (PromisedWishOf(side) is not GoodAmount wish || TierStateOf(side) is not SideTier { IsClosed: false } state || _stores?.At(state.Hq) is not BuildingStores at)
        {
            return false;
        }

        if (at.Bill == null)
        {
            // Its HQ was closed or another one when it promised.
            SizeHqBill(side);
        }

        return _stores.TryUseFromBill(state.Hq, wish.Good, mood.WishAmount);
    }

    /// <summary>
    /// How much one of <paramref name="good"/> is worth to <paramref name="side"/> now, to compare with another: its price, and more than that for what its people miss and
    /// for what they walked out for (<see cref="OffersRecord"/>). For whoever weighs an exchange of Goods (#185, #134).
    /// </summary>
    internal int ValueTo(SideId side, DefinitionId good)
    {
        int price = SimMath.Max(1, Definitions.GetGood(good).Price);
        if (WishOf(side)?.Good == good)
        {
            return price * Mode.Offers!.BotWishFactor;
        }

        bool isMissed = MoodOf(side) is SideMood mood && FactionOf(side).Mood!.ComfortOf(good) is >= 0 and int comfort && !mood.Comforts[comfort].IsHad && (int)mood.Step < FactionOf(side).Mood!.Steps.Count - 1;
        bool isFood = FactionOf(side).NeedFor(NeedKind.Food)?.Choices.Any(meal => meal.Good == good) == true && FoodOf(side)?.Seconds < Mode.People!.LowFoodSeconds;
        return isMissed || isFood ? price * Mode.Offers!.BotMissedFactor : price;
    }
}
