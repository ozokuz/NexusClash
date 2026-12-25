using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Trades over the fence in a Match mode that has them (<see cref="NeighbourhoodRecord.TradesOverTheFence"/>). Whenever the user starts a batch, what
/// the maker's Side has of the Good comes straight out of its Stockpile, and the user's Side pays that Side today's price for it. No Shelf
/// moves, no fee and no Freight is due, and the ticker says nothing. A trade ends by itself once one of the two can't go on.
/// </summary>
public sealed partial class Match
{
    private readonly List<FenceTrade> _fences = new();

    /// <summary>The trades over the fence that are offered or running, in the order they were offered.</summary>
    public IReadOnlyList<FenceTrade> Fences => _fences;

    private OrderOutcome SubmitFence(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = order.Definition is not DefinitionId good ? OrderRejection.InvalidOrder
            : order.Kind == MatchOrderKind.AgreeFence ? AgreeFence(issuer, order.Target, new EntityId(order.Value), good)
            : _fences.RemoveAll(trade => trade.IsBetween(issuer) && trade.IsOver(order.Target, new EntityId(order.Value), good)) == 0
                ? OrderRejection.NothingOverTheFence
            : OrderRejection.None;
        return rejection == OrderRejection.None
            ? new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1)
            : OrderOutcome.Refuse(tag, order.Kind, rejection);
    }

    private OrderRejection AgreeFence(SideId issuer, EntityId makerId, EntityId userId, DefinitionId good)
    {
        // As for any building, the answer never tells what the fog hides.
        if (!Fog.HasDiscovered(issuer, makerId) || !Fog.HasDiscovered(issuer, userId)
            || !_buildingsById.TryGetValue(makerId, out BuildingState? maker) || !_buildingsById.TryGetValue(userId, out BuildingState? user))
        {
            return OrderRejection.InvalidTarget;
        }

        if (maker.Side != issuer && user.Side != issuer)
        {
            return OrderRejection.NotOwned;
        }

        FenceTrade offer = new(makerId, userId, good, maker.Side, user.Side, issuer, FenceState.Offered);
        if (NeighbourhoodRules?.TradesOverTheFence != true || !CanGoOn(offer))
        {
            return OrderRejection.NothingOverTheFence;
        }

        if (_market?.Trades(good) != true)
        {
            return OrderRejection.NotOnMarket;
        }

        _fences.RemoveAll(trade => !CanGoOn(trade));
        int known = _fences.FindIndex(trade => trade.IsOver(makerId, userId, good));
        if (known < 0)
        {
            _fences.Add(offer);
            return OrderRejection.None;
        }

        if (_fences[known].State == FenceState.Running || _fences[known].OfferedBy == issuer)
        {
            return OrderRejection.AlreadySet;
        }

        _fences[known] = _fences[known] with { State = FenceState.Running };
        return OrderRejection.None;
    }

    /// <summary>What could go over the fence between a building of <paramref name="side"/> and another Side's beside it that it knows of, and isn't offered yet.</summary>
    internal List<FenceTrade> PossibleFencesOf(SideId side)
    {
        List<FenceTrade> possible = [];
        if (NeighbourhoodRules?.TradesOverTheFence != true || IsOutOfPlay(side))
        {
            return possible;
        }

        foreach (BuildingState own in _buildings)
        {
            if (own.Side != side || !IsOpen(own))
            {
                continue;
            }

            foreach (BuildingState other in _buildings)
            {
                if (other.Side == side || other.Side == SideId.Neutral || IsOutOfPlay(other.Side) || !IsOpen(other)
                    || !Touch(own, other) || !Fog.HasDiscovered(side, other.Id))
                {
                    continue;
                }

                foreach ((BuildingState maker, BuildingState user) in new[] { (own, other), (other, own) })
                {
                    foreach (GoodAmount input in UsedBy(user))
                    {
                        if (MadeBy(maker)[input.Good] > 0 && _market!.Trades(input.Good) && !_fences.Exists(trade => trade.IsOver(maker.Id, user.Id, input.Good)))
                        {
                            possible.Add(new FenceTrade(maker.Id, user.Id, input.Good, maker.Side, user.Side, side, FenceState.Possible));
                        }
                    }
                }
            }
        }

        return possible;
    }

    /// <summary>True while both buildings of <paramref name="trade"/> stand open beside each other with the owners it was offered by, and one makes what the other uses.</summary>
    private bool CanGoOn(FenceTrade trade) =>
        _buildingsById.TryGetValue(trade.Maker, out BuildingState? maker) && _buildingsById.TryGetValue(trade.User, out BuildingState? user)
        && maker.Side == trade.MakerSide && user.Side == trade.UserSide && maker.Side != user.Side
        && maker.Side != SideId.Neutral && user.Side != SideId.Neutral && !IsOutOfPlay(maker.Side) && !IsOutOfPlay(user.Side)
        && Touch(maker, user) && MadeBy(maker)[trade.Good] > 0 && UsedBy(user)[trade.Good] > 0;

    /// <summary>What a batch of <paramref name="building"/> takes in now; nothing while it is closed or gets ready for another recipe.</summary>
    private GoodAmounts UsedBy(BuildingState building) =>
        IsOpen(building) && building.AutomaticFactory?.IsSwitching == false && ActiveRecipeOf(building) is FactoryRecipeRecord recipe ? recipe.Inputs : default;

    private void TickFences()
    {
        if (_fences.Count > 0)
        {
            _fences.RemoveAll(trade => !CanGoOn(trade));
        }
    }

    /// <summary>
    /// What of <paramref name="inputs"/> comes over the fence for the next batch of <paramref name="user"/>: as much as each maker's Side has.
    /// A trade that its Side has no Credits for ends here: like an automatic line it never borrows.
    /// </summary>
    private List<FenceLoad> LoadsFor(BuildingState user, GoodAmounts inputs)
    {
        List<FenceLoad> loads = [];
        if (_fences.Count == 0)
        {
            return loads;
        }

        Credits left = BooksOf(user.Side)!.Credits;
        foreach (FenceTrade trade in _fences.ToArray())
        {
            if (trade.User != user.Id || trade.State != FenceState.Running || !CanGoOn(trade))
            {
                continue;
            }

            int wanted = inputs[trade.Good];
            foreach (FenceLoad load in loads)
            {
                wanted -= load.Trade.Good == trade.Good ? load.Amount : 0;
            }

            int amount = SimMath.Min(wanted, Goods.Available(trade.MakerSide, GoodsContext.SideWide, trade.Good));
            if (amount <= 0)
            {
                continue;
            }

            Credits cost = new(_market!.PriceOf(trade.Good).Hundredths * amount);
            if (cost > left)
            {
                _fences.Remove(trade);
                continue;
            }

            left -= cost;
            loads.Add(new FenceLoad(trade, amount, cost));
        }

        return loads;
    }

    private void Settle(FenceLoad load)
    {
        Goods.TryCharge(load.Trade.MakerSide, GoodsContext.SideWide, load.Trade.Good, load.Amount);
        BooksOf(load.Trade.UserSide)!.Owe(load.Cost);
        BooksOf(load.Trade.MakerSide)!.Receive(load.Cost);
    }

    /// <summary>What goes over the fence for one batch, and what is paid for it.</summary>
    private readonly record struct FenceLoad(FenceTrade Trade, int Amount, Credits Cost);
}
