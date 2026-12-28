using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The contract board of a mode that has one (<see cref="ContractsRecord"/>). It offers a few contracts, drawn from <see cref="EventRandom"/>
/// when they are put up and never before, so nobody can know the next one but a Side with a head start (Match.ComingContracts.cs). A Side may sign one at a time. When it is due the match takes
/// the Goods by itself, or the penalty when even one is missing. A mode without a board holds and walks none of this.
/// </summary>
public sealed partial class Match
{
    private readonly List<Contract> _contracts = new();

    /// <summary>The first tick in which the board fills up again.</summary>
    private long _boardFillsAt;

    private ContractsRecord? ContractRules => Mode.Economy?.Contracts;

    /// <summary>Every contract on the board, open or signed, in entity-id order.</summary>
    public IReadOnlyList<Contract> Contracts => _contracts;

    /// <summary>The contract <paramref name="side"/> has signed and not kept yet; null when it has none.</summary>
    public Contract? ContractOf(SideId side) => _contracts.Find(contract => contract.Side == side);

    private OrderOutcome SubmitContractOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ContractRules == null ? OrderRejection.InvalidOrder
            : order.Kind == MatchOrderKind.SignContract ? SignContract(issuer, order.Target)
            : ContractOf(issuer) is not Contract signed ? OrderRejection.NoContract
            : KeepContract(signed) ? OrderRejection.None
            : OrderRejection.NotEnoughGoods;
        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private OrderRejection SignContract(SideId side, EntityId id)
    {
        int index = _contracts.FindIndex(contract => contract.Id == id && contract.Side == null);
        if (index < 0)
        {
            return OrderRejection.ContractGone;
        }

        if (ContractOf(side) != null)
        {
            return OrderRejection.HasContract;
        }

        // The first signature starts the wait, so the board is never short of offers for longer than that.
        _boardFillsAt = _boardFillsAt > _tick ? _boardFillsAt : _tick + ((long)ContractRules!.RefillSeconds * TickRate.TicksPerSecond);
        Contract contract = _contracts[index] with { Side = side };
        _contracts[index] = contract;
        _ticker!.Add(new ContractSigned(_tick, side, contract.Good, contract.Amount));
        return OrderRejection.None;
    }

    /// <summary>Takes the Goods of <paramref name="contract"/> from the Side that signed it and pays for them; false and no change when it hasn't got all of them.</summary>
    private bool KeepContract(Contract contract)
    {
        SideId side = contract.Side!.Value;
        if (!Goods.TryCharge(side, GoodsContext.SideWide, contract.Good, contract.Amount))
        {
            return false;
        }

        BooksOf(side)!.ReceiveForGoods(contract.Pays);
        _contracts.Remove(contract);
        _ticker!.Add(new ContractKept(_tick, side, contract.Good, contract.Amount));
        return true;
    }

    /// <summary>Settles the contracts that are due, by their ids, takes down offers it is too late for, and fills the board up.</summary>
    private void TickContracts()
    {
        if (ContractRules is not ContractsRecord rules)
        {
            return;
        }

        if (_tick < TicksOf(rules.OpensAtSeconds))
        {
            DrawComingContracts(rules);
            return;
        }

        foreach (Contract contract in _contracts.Where(contract => contract.Side != null && contract.DueAt <= _tick).ToArray())
        {
            if (!KeepContract(contract))
            {
                BooksOf(contract.Side!.Value)!.Owe(Lowered(contract.Penalty, CostPerMilleOf(contract.Side!.Value, LoweredCost.ContractPenalty)));
                _contracts.Remove(contract);
                _ticker!.Add(new ContractFailed(_tick, contract.Side, contract.Good, contract.Amount));
            }
        }

        long lastCall = _tick + ((long)rules.LastCallSeconds * TickRate.TicksPerSecond);
        _contracts.RemoveAll(contract => contract.Side == null && contract.DueAt <= lastCall);
        int open = _contracts.Count(contract => contract.Side == null);
        if (_tick >= _boardFillsAt && open < rules.Offers)
        {
            for (; open < rules.Offers && _comingContracts.Count > 0; open++)
            {
                _contracts.Add(PutUp(_comingContracts[0]));
                _comingContracts.RemoveAt(0);
            }

            DefinitionId[] goods = open < rules.Offers ? GoodsForContracts(rules) : [];
            for (; open < rules.Offers && goods.Length > 0; open++)
            {
                _contracts.Add(PutUp(DrawContract(rules, goods)));
            }
        }

        DrawComingContracts(rules);
    }

    private DefinitionId[] GoodsForContracts(ContractsRecord rules)
    {
        // What a Trader brought was there for everybody.
        DefinitionId[] goods = GoodsForDeals();
        return InReach(_broughtGood is DefinitionId brought && !goods.Contains(brought) ? [.. goods, brought] : goods, rules.LeastWorth, rules.MostWorth);
    }

    private Contract PutUp(ComingContract drawn) => new(AllocateId(), drawn.Good, drawn.Amount, drawn.Each, drawn.Penalty, _tick + drawn.TermTicks, null);

    /// <summary>A new contract for one of <paramref name="goods"/>, another than those that are open or coming ask for while there is one.</summary>
    private ComingContract DrawContract(ContractsRecord rules, DefinitionId[] goods)
    {
        DefinitionId[] fresh = [.. goods.Where(good => !_contracts.Exists(contract => contract.Side == null && contract.Good == good) && !_comingContracts.Exists(contract => contract.Good == good))];
        GoodRecord good = Definitions.GetGood(EventRandom.Pick(fresh.Length > 0 ? fresh : goods));
        int amount = DrawAmount(good, rules.LeastWorth, rules.MostWorth);
        Credits each = OfferedPrice(Credits.Of(good.Price), EventRandom.Next(rules.LeastPricePerMille, rules.MostPricePerMille + 1));
        long term = (long)EventRandom.Next(rules.LeastTermSeconds, rules.MostTermSeconds + 1) * TickRate.TicksPerSecond;
        return new ComingContract(good.Id, amount, each, new Credits(each.Hundredths * amount * rules.PenaltyPerMille / 1000), term, _tick);
    }

    /// <summary><paramref name="perMille"/> thousandths of <paramref name="price"/>, in tenths of a Credit, as players read it, and never nothing.</summary>
    private static Credits OfferedPrice(Credits price, int perMille) => new(SimMath.Max(1, (int)(price.Hundredths * perMille / 10_000)) * 10L);

    /// <summary>Those of <paramref name="goods"/> of which some whole amount is worth <paramref name="least"/> to <paramref name="most"/> Credits. A very dear one may be worth more by itself.</summary>
    private DefinitionId[] InReach(DefinitionId[] goods, int least, int most) =>
        [.. goods.Where(id => Definitions.GetGood(id) is GoodRecord good && most / good.Price * good.Price >= least)];

    /// <summary>How many of <paramref name="good"/> a deal is about: worth <paramref name="least"/> to <paramref name="most"/> Credits at its normal price, but no more than any Stockpile holds.</summary>
    private int DrawAmount(GoodRecord good, int least, int most)
    {
        int worth = EventRandom.Next(least, most + 1);
        int amount = SimMath.Clamp((worth + (good.Price / 2)) / good.Price, (least + good.Price - 1) / good.Price, most / good.Price);
        return SimMath.Min(amount, Mode.Economy!.StockpileRoom);
    }

    /// <summary>
    /// The Goods on the Market that a contract or a Trader may ask for, in the Market's order: those every Side can make, so that nobody gains
    /// more by it than another. When there are none, those anyone can make.
    /// </summary>
    private DefinitionId[] GoodsForDeals()
    {
        List<HashSet<DefinitionId>> made = MakeableBySide();
        DefinitionId[] all = [.. _market!.Goods.Select(good => good.Id).Where(good => made.TrueForAll(side => side.Contains(good)))];
        return all.Length > 0 ? all : [.. _market.Goods.Select(good => good.Id).Where(good => made.Exists(side => side.Contains(good)))];
    }

    /// <summary>What each Side can make on this Map now, in Seat order: a Deposit that is gone for good gives nobody anything, one that grows back does.</summary>
    private List<HashSet<DefinitionId>> MakeableBySide()
    {
        HashSet<DefinitionId> deposits = [.. _deposits.Where(deposit => deposit.IsForStations && (!deposit.IsDepleted || deposit.Kind == DepositKind.Renewable)).Select(deposit => deposit.Good)];
        return [.. Factions.Select(faction => MakeableGoods.Of(Definitions, faction, deposits))];
    }

    /// <summary>A Defeated Side owes nobody anything.</summary>
    private void DropContractOf(SideId side) => _contracts.RemoveAll(contract => contract.Side == side);

    private void WalkContracts(IStateWalker walker)
    {
        if (ContractRules != null)
        {
            walker.Walk(ref _boardFillsAt);
            WalkList<Contract>(walker, _contracts, contract => Contract.Walk(walker, contract));
            WalkComingContracts(walker);
        }
    }
}
