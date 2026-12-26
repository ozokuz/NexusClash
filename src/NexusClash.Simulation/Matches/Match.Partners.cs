using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Partners in a Match mode that has rules for them (<see cref="PartnersRecord"/>). What one sends the other gets, less the fee on Credits, so nothing is made. Three rules keep
/// it from being more than help: nobody sends what its Debt stands on, a Side in a Final Call sends nothing, and for the Team itself Shares of the two cost as if nothing
/// had passed between them (<see cref="WorthForTrade"/>), or one could empty itself, have its Shares bought cheaply and be filled again.
/// </summary>
public sealed partial class Match
{
    private PartnersRecord? PartnerRules => Mode.Economy?.Partners;

    /// <summary>The partners <paramref name="side"/> can send to now: those of its Team that are in play and that nobody bought.</summary>
    public ValueList<SideId> PartnersOf(SideId side) =>
        PartnerRules == null || IsBranch(side) || IsDefeated(side) ? [] : [.. MatchFormats.AlliesOf(Settings.Format, side).Where(partner => partner != side && !IsBranch(partner) && !IsDefeated(partner))];

    private bool ArePartners(SideId a, SideId b) => PartnerRules != null && OwnerOf(a) != OwnerOf(b) && AreAllies(a, b);

    private bool IsInFinalCall(SideId side) => _finalCalls.Exists(call => call.Side == side);

    private OrderOutcome SubmitSend(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = !PartnersOf(issuer).Contains(order.Receiver) ? OrderRejection.NoPartner
            : IsInFinalCall(issuer) ? OrderRejection.CannotSendInFinalCall
            : order.Kind == MatchOrderKind.SendCredits ? SendCredits(issuer, order.Receiver, order.Price)
            : SendGoods(issuer, order.Receiver, order.Definition, order.SentAmount);
        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    /// <summary>What it sends has to be there: nobody borrows for a partner.</summary>
    private OrderRejection SendCredits(SideId from, SideId to, Credits amount)
    {
        SideBooks books = BooksOf(from)!;
        if (amount <= default(Credits))
        {
            return OrderRejection.InvalidOrder;
        }

        if (amount > SpendableOf(from))
        {
            return OrderRejection.NotEnoughCredits;
        }

        books.Owe(amount);
        books.NoteFromPartner(new Credits(-amount.Hundredths));
        ReceiveFromPartner(BooksOf(to)!, amount);
        return OrderRejection.None;
    }

    private OrderRejection SendGoods(SideId from, SideId to, DefinitionId? sent, int amount)
    {
        if (sent is not DefinitionId good || amount <= 0)
        {
            return OrderRejection.InvalidOrder;
        }

        if (amount > Goods.Available(from, GoodsContext.SideWide, good) - OwedBy(from, good))
        {
            return OrderRejection.NotEnoughGoods;
        }

        if (amount > RoomOf(to) - Goods.Available(to, GoodsContext.SideWide, good))
        {
            return OrderRejection.StockpileFull;
        }

        GoodAmounts goods = [new GoodAmount(good, amount)];
        if (SpendableOf(from) is var spendable && spendable < default(Credits) && -spendable.Hundredths > DebtLimitOf(from, goods).Hundredths)
        {
            return OrderRejection.DebtLimitReached;
        }

        NoteUsed(from, good);
        NoteUsed(to, good);
        Goods.TryCharge(from, GoodsContext.SideWide, good, amount);
        NoteGoods(from, good, -amount);
        NoteGoods(to, good, amount);
        Goods.Deposit(to, GoodsContext.SideWide, goods);
        if (_sales?.Of(good) is BoughtGoods bought)
        {
            // What the partner made counts as bought too, at today's price: a card that delays the sales of one works for what that one made.
            int made = amount - bought.Send(from, to, amount);
            bought.Add(new BoughtLot(to, made, PlainCostOf(good, made).Hundredths, IsMarked: false));
        }

        SellForDebt(to, BooksOf(to)!, goods);
        return OrderRejection.None;
    }

    private void NoteGoods(SideId side, DefinitionId good, int amount)
    {
        for (int i = 0; i < _market!.Goods.Count; i++)
        {
            if (_market.Goods[i].Id == good)
            {
                BooksOf(side)!.NoteFromPartner(i, amount);
            }
        }
    }

    /// <summary>Gives <paramref name="books"/> what is left of <paramref name="amount"/> from a partner after the fee, which is rounded up.</summary>
    private void ReceiveFromPartner(SideBooks books, Credits amount)
    {
        long fee = ((amount.Hundredths * PartnerRules!.SendFeePerMille) + 999) / 1000;
        Credits left = new(amount.Hundredths - fee);
        books.Receive(left);
        books.NoteFromPartner(left);
    }

    /// <summary>Whether <paramref name="building"/> may go to a partner of its owner for <paramref name="price"/>: not when it leaves a Debt that what is left can't carry, nor in a Final Call.</summary>
    private OrderRejection CheckSaleToPartner(BuildingState building, Credits price)
    {
        SideId seller = OwnerOf(building.Side);
        Credits after = SpendableOf(seller) + price;
        return IsInFinalCall(seller) ? OrderRejection.CannotSendInFinalCall
            : after < default(Credits) && Mode.Economy!.Debt is DebtRecord debt
                && -after.Hundredths > DebtLimitOf(seller).Hundredths - (WorthOfBuilding(building).Hundredths * debt.LimitPerMille / 1000)
                ? OrderRejection.DebtLimitReached
            : OrderRejection.None;
    }

    /// <summary>What <paramref name="building"/> adds to the Worth of whoever has it, with its Claim.</summary>
    private Credits WorthOfBuilding(BuildingState building) =>
        MostForBuilding(building) ?? default;

    /// <summary>What <paramref name="side"/> would be worth had nothing passed between it and its partner.</summary>
    private Credits CountWorthAlone(SideBooks books, WorthRecord rules)
    {
        GoodAmounts goods = [.. _market!.Goods.Select((good, i) => new GoodAmount(good.Id, books.GoodsFromPartners(i))).Where(amount => amount.Amount != 0)];
        return CountWorth(books, rules, goods).Worth - books.CreditsFromPartners;
    }

    /// <summary>
    /// The Worth that Shares of <paramref name="side"/> are priced by for <paramref name="trader"/>, null for anybody. For the Side itself and its partners it is
    /// the one that is worse for them, with or without what passed between the partners.
    /// </summary>
    private Credits WorthForTrade(SideId side, SideId? trader, bool isPurchase)
    {
        SideBooks books = BooksOf(side)!;
        Credits seen = books.Worth.Worth;
        if (PartnerRules == null || trader is not SideId own || !AreAllies(own, side))
        {
            return seen;
        }

        return isPurchase == books.WorthAlone > seen ? books.WorthAlone : seen;
    }

    /// <summary>
    /// Has the Seat of <paramref name="bought"/> give Orders for a partner nobody bought too, and for its Branches. When that partner is bought later it passes to its buyer, and neither
    /// Seat gives it Orders any more.
    /// </summary>
    private void MoveInWithPartner(SideId bought)
    {
        if (PartnerRules == null)
        {
            return;
        }

        foreach (SideId partner in MatchFormats.AlliesOf(Settings.Format, bought))
        {
            if (partner != bought && !IsBranch(partner) && !IsDefeated(partner))
            {
                foreach (SideId side in GroupOf(partner))
                {
                    Control.Give(bought, side);
                }

                // What one sent the other is gone or kept for good.
                BooksOf(partner)!.ForgetPartners();
            }
        }
    }
}
