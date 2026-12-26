using System.Collections.Generic;
using NexusClash.Cards.Effects;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the player of a building can do there with what research opened, each with its words.</summary>
public static class SettlementActions
{
    public static IReadOnlyList<BarAction> Of(BuildingView building, MatchController match)
    {
        List<BarAction> actions = [];
        if (building.IsUnderConstruction != true)
        {
            AddRations(actions, building, match);
        }

        return actions;
    }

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
