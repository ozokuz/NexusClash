using System.Collections.Generic;
using System.Linq;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Hud.Market;
using NexusClash.World.Traders;

namespace NexusClash.Player;

/// <summary>Bills for a Trader from the local player: a right-click on its landing sends every selected Worker there with one.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What a right-click on <paramref name="landing"/> does; empty without a selected Worker or a Trader.</summary>
    public string LandingHintFor(TraderLanding landing)
    {
        if (landing.Shown is not TraderVisit visit || ActiveMatch is not { HasMatchEnded: false } match || TraderRulesOf(match) is not TradersRecord rules)
        {
            return string.Empty;
        }

        // A Hero carries as many bills as it counts for, as nothing it can load is known here.
        int workers = SelectedRunners(match).Sum(unit => unit.Shown?.Detail?.Hero == null ? 1 : match.Config.HeroRules?.RaceWeight ?? 1);
        string what = $"{workers * rules.GoodsPerBill} {match.Config.Goods.GetDisplayName(visit.Good)} at {CreditsText.Exact(visit.Each)}";
        return workers == 0 ? string.Empty : $"Right-click to send {(workers == 1 ? "a bill" : $"{workers} bills")}: {(visit.Wants ? "sell" : "buy")} {what} each";
    }

    /// <summary>Takes a right-click on <paramref name="landing"/> as an Order to run there; false when no Trader comes or nobody selected can go, so the click means the ground.</summary>
    private bool TryRightClickLanding(TraderLanding landing)
    {
        if (landing.Shown is not TraderVisit visit || RefusalToGiveOrders() != null || ActiveMatch is not MatchController match || SelectedRunners(match) is not { Count: > 0 } able)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(MatchOrderKind.JoinRace, null, landing.GlobalPosition);
        match.Submit(MatchOrder.JoinRace(LocalSide, [.. able.Select(unit => unit.Id)], visit.Id), outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }

    private static TradersRecord? TraderRulesOf(MatchController match) => match.Definitions?.ModeOrDefault(match.Config.Mode).Economy?.Traders;

    /// <summary>The selected Units that may carry a bill, as the match has it.</summary>
    private List<Unit> SelectedRunners(MatchController match) => match.Definitions is not MatchDefinitions definitions ? []
        : [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView shown && definitions.GetUnit(shown.Definition).CanRace)];
}
