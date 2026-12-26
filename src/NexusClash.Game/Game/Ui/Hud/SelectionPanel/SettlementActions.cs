using System.Collections.Generic;
using System.Linq;
using NexusClash.Cards.Effects;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the player of a building can do there with what research opened, each with its words.</summary>
public static class SettlementActions
{
    /// <summary>So many buried Deposits have a button, the nearest ones.</summary>
    private const int MostFinds = 6;

    public static IReadOnlyList<BarAction> Of(BuildingView building, MatchController match)
    {
        List<BarAction> actions = [];
        if (building.IsUnderConstruction != true)
        {
            AddRations(actions, building, match);
            AddCellar(actions, building, match);
            AddCatcher(actions, building);
            AddFinds(actions, building, match);
        }

        return actions;
    }

    private static void AddCellar(List<BarAction> actions, BuildingView building, MatchController match)
    {
        if (match.EffectOf<DigCellars>(building.Side) is not DigCellars rule || building.KnowHow is { CellarPlaces: > 0 } || match.Definitions?.GetBuilding(building.Definition) is not BuildingRecord record || !SimulationMatch.CanHaveCellar(record))
        {
            return;
        }

        string text = $"Costs {Goods(rule.Cost, match)} from close by. {rule.Places} more people can hide there in a Storm, and the crew has its meals brought from below. Nobody gets out before the Storm is over, even if the building falls.";
        actions.Add(new BarAction("Dig a cellar", text, MatchOrder.DigCellar(building.Side, building.Id)));
    }

    private static void AddCatcher(List<BarAction> actions, BuildingView building)
    {
        if (building.KnowHow?.CaughtPercent is > 0)
        {
            actions.Add(new BarAction("Empty it", "Sends the nearest Worker with nothing to do, out of a shelter too. You can also right-click it with Workers selected.", MatchOrder.EmptyCatcher(building.Side, building.Id)));
        }
    }

    private static void AddFinds(List<BarAction> actions, BuildingView building, MatchController match)
    {
        if (building.KnowHow?.Sounding is not SoundingView sounding)
        {
            return;
        }

        foreach (BuriedDeposit buried in sounding.Heard.Take(MostFinds))
        {
            bool isDug = sounding.Digs == buried.Cell;
            actions.Add(new BarAction($"{buried.Yield} {match.Config.Goods.GetDisplayName(buried.Good)}", isDug ? "The crew is digging it open." : "The crew digs it open. Then it is a Deposit like any other, for everybody who finds it.",
                MatchOrder.DigUp(building.Side, building.Id, buried.Cell)) { IsOn = isDug });
        }
    }

    /// <summary>"12 Stone and 4 Planks".</summary>
    private static string Goods(GoodAmounts amounts, MatchController match) =>
        string.Join(" and ", amounts.Select(amount => $"{amount.Amount} {match.Config.Goods.GetDisplayName(amount.Good)}"));

    private static void AddRations(List<BarAction> actions, BuildingView building, MatchController match)
    {
        if (building.KnowHow?.Rations is not int now || match.Config.TechnologyEffect<SetRationsDefinition>() is not SetRationsDefinition rations)
        {
            return;
        }

        bool charges = match.Config.FactionOf(building.Side).NeedFor(NeedKind.Charge) != null;
        string? warning = match.LastView?.Weather is WeatherView { Phase: not WeatherPhase.Calm } ? "Only in the Calm" : null;
        for (int step = 0; step < rations.Steps.Length; step++)
        {
            RationStepDefinition each = rations.Steps[step];
            actions.Add(new BarAction(each.DisplayName, charges ? each.ChargeDescription : each.Description, MatchOrder.ChooseRations(building.Side, step)) { IsOn = step == now, Warning = step == now ? null : warning });
        }
    }
}
