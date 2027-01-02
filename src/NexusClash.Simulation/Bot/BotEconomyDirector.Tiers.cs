using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tiers;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Grows the HQ in a Match mode with Tiers, simply: the Bot starts an upgrade once it has everything on the Bill, and sends a few Workers to bring it.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>What the next Bill asks for, each line with the choice that takes the fewest buildings: a higher Tier has room for more people, and its homes can be made nicer.</summary>
    private void AddBill(BotWorld w, SupplyChains chains)
    {
        if (w.Match.TierStateOf(w.Side) is not { IsUpgrading: false } || w.Match.NextTierOf(w.Side) is not TierRecord next)
        {
            return;
        }

        foreach (BillLineRecord line in next.Bill)
        {
            GoodAmount? easiest = null;
            int fewest = int.MaxValue;
            foreach (GoodAmount choice in line.Choices)
            {
                if (chains.StepsTo(choice.Good, []) is { } steps && steps.Count < fewest)
                {
                    (easiest, fewest) = (choice, steps.Count);
                }
            }

            if (easiest is { } cost)
            {
                AddSupply(w, chains, cost.Good, cost.Amount);
            }
        }
    }

    /// <summary>Puts the next Bill on the HQ when the Side can pay it now, each line with what it has most of to spare.</summary>
    private static void StartUpgradeWhenPayable(BotWorld w)
    {
        if (w.Match.TierStateOf(w.Side) is not { IsUpgrading: false } state || w.Match.NextTierOf(w.Side) is not TierRecord next)
        {
            return;
        }

        GoodAmounts stockpile = w.Stockpile;
        GoodAmount[] picks = [.. next.Bill.Select(line => line.Choices.MaxBy(choice => stockpile[choice.Good] - choice.Amount)!)];
        if (!w.CanSpend([.. picks]))
        {
            return;
        }

        for (int line = 0; line < picks.Length; line++)
        {
            if (next.Bill[line].ChoiceOf(picks[line].Good) != state.ChoiceOf(line))
            {
                w.Submit(MatchOrder.ChooseBillLine(w.Side, state.Hq, line, picks[line].Good));
            }
        }

        w.Submit(MatchOrder.StartUpgrade(w.Side, state.Hq));
    }

    /// <summary>True while <paramref name="unit"/> carries Goods to the HQ for its Bill, which it goes on with until that has all.</summary>
    private static bool IsPayingBill(BotWorld w, UnitState unit) =>
        w.Match.TierStateOf(w.Side) is { IsUpgrading: true } state && w.Match.Stores?.AskOf(unit.Id) is CarryAsk ask && ask.To == state.Hq;

    private void SendWorkersToBill(BotWorld w)
    {
        if (w.Match.TierStateOf(w.Side) is not SideTier { IsUpgrading: true, IsClosed: false } state || w.Match.Stores?.BillLacksWhatLies(state.Hq) != true)
        {
            return;
        }

        int carriers = w.Units.Count(unit => unit.IsAlive && IsPayingBill(w, unit));
        foreach (UnitState worker in (UnitState[])[.. _idleWorkersBuffer, .. _gatheringWorkersBuffer])
        {
            if (carriers >= w.Tuning.BillCarriers)
            {
                return;
            }

            if (worker.Gathering is { HasCargo: false } && w.Submit(MatchOrder.Carry(w.Side, [worker.Id], state.Hq)).Applied)
            {
                carriers++;
                _idleWorkersBuffer.Remove(worker);
                _gatheringWorkersBuffer.Remove(worker);
            }
        }
    }
}
