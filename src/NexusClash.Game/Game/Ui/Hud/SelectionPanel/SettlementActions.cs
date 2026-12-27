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
using NexusClash.Ui.Hud.Minimap;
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
            AddLevy(actions, building, match);
            AddPosts(actions, building, match);
            AddLevers(actions, building, match);
            actions.AddRange(GuardianText.Actions(building, match));
        }

        return actions;
    }

    private static void AddLevy(List<BarAction> actions, BuildingView building, MatchController match)
    {
        if (match.EffectOf<ArmWorkers>(building.Side) is not ArmWorkers rule || match.Definitions?.GetBuilding(building.Definition).IsHq != true || building.KnowHow?.LevySeconds != null)
        {
            return;
        }

        string text = $"Rings the bell: all Workers in the circles of your HQs and Depots fight for {KnowHowText.Clock(rule.Seconds)}, right where they stand. Crews come out and everything stops. Then they go back to work.";
        string? warning = match.LastView?.SideOf(building.Side)?.Research?.Notes?.HasLevied == true ? "Again after the next Storm" : null;
        actions.Add(new BarAction("Call the levy", text, MatchOrder.CallLevy(building.Side)) { Warning = warning });
    }

    private static void AddPosts(List<BarAction> actions, BuildingView building, MatchController match)
    {
        if (match.EffectOf<PostFighters>(building.Side) == null || match.Definitions?.GetBuilding(building.Definition).KnowHow is not { PostPlaces: > 0 } record)
        {
            return;
        }

        int posted = building.KnowHow?.Posted ?? 0;
        if (posted < record.PostPlaces)
        {
            actions.Add(new BarAction("Post a fighter", "The nearest one with nothing to do. It comes back here from everything else, and what it needs is brought here, but it eats for two and can't Retrain. You can also right-click with fighters selected.",
                MatchOrder.ForUnits(MatchOrderKind.TakePost, building.Side, [], building.Id)));
        }

        if (posted > 0)
        {
            actions.Add(new BarAction("Relieve one", "One fighter less has its post here.", MatchOrder.ForUnits(MatchOrderKind.LeavePost, building.Side, [], building.Id)));
        }
    }

    private static void AddLevers(List<BarAction> actions, BuildingView building, MatchController match)
    {
        if (building.KnowHow?.Engine is not EngineView engine || match.LastView?.Weather is not WeatherView weather || match.Definitions?.GetBuilding(building.Definition).KnowHow?.Engine is not WeatherEngineRecord rule)
        {
            return;
        }

        string? closed = weather.Phase == WeatherPhase.Storm ? "The Storm is on" : engine.Pulled != null ? "One lever for each Storm: again after this one" : !engine.HasPower ? "It needs all its power" : null;
        Add("Storm now", "Its Omen begins at once, all of it, for everybody.", WeatherLever.Now, weather.Phase == WeatherPhase.Omen ? "Only in the Calm" : null);
        Add("Hold back", $"The Storm comes {KnowHowText.Clock(rule.DelaySeconds)} later for everybody. It works once for each Storm, whoever does it.", WeatherLever.Back, weather.IsHeldBack ? "It has been held back once" : null);
        foreach ((WeatherLever lever, string name) in MinimapHalves.LeversFor(match))
        {
            Add($"Worse: {name}", $"The next Storm is {rule.WorsePercent}% stronger in the {name} half of your Minimap, for everybody there.", lever, null);
        }

        void Add(string text, string body, WeatherLever lever, string? warning) => actions.Add(new BarAction(text, $"{body} Everybody hears that it was you, and where this stands.", MatchOrder.PullLever(building.Side, building.Id, lever))
        {
            IsOn = engine.Pulled == lever,
            Warning = closed ?? warning,
        });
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
                MatchOrder.DigUp(building.Side, building.Id, buried.Cell))
            { IsOn = isDug });
        }
    }

    /// <summary>"12 Stone and 4 Planks".</summary>
    internal static string Goods(GoodAmounts amounts, MatchController match) =>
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
