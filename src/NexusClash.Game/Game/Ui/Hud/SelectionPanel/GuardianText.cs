using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the HUD says and offers about the tame guardians of the player at a building.</summary>
public static class GuardianText
{
    /// <summary>A line for each that holds <paramref name="building"/>: "Lamp Mother holds this post and eats 6 Meat a day".</summary>
    public static IEnumerable<string> At(BuildingView building, MatchController match) => (match.LastView?.Glades?.Guardians ?? [])
        .Where(guardian => guardian.Post == building.Id && match.Controls(guardian.Side)).Select(guardian => $"{NameOf(guardian, match)} holds this post{Living(guardian, match)}");

    /// <summary>A button for each that could hold <paramref name="building"/> instead of its post.</summary>
    public static IEnumerable<BarAction> Actions(BuildingView building, MatchController match)
    {
        if (match.Definitions?.GetBuilding(building.Definition) is not BuildingRecord record || (!record.IsHq && record.KnowHow?.PostPlaces is not > 0))
        {
            return [];
        }

        return (match.LastView?.Glades?.Guardians ?? []).Where(guardian => guardian.Side == building.Side && guardian.Post != building.Id).Select(guardian => new BarAction(
            $"Post: {NameOf(guardian, match)}",
            $"It walks here and attacks every rival that comes near. {(guardian.Meal is GoodAmount meal ? $"It eats {Goods(meal, match)} at a time out of this building; people bring it to a post outside." : $"It takes {guardian.Power} power here.")} Hungry for too long, it turns on this building.",
            MatchOrder.PostGuardian(building.Side, guardian.Unit, building.Id)));
    }

    private static string Living(GuardianView guardian, MatchController match) =>
        guardian.SecondsLeft is float left ? $". It is {(guardian.Meal == null ? "without power" : "hungry")} and turns on this in {KnowHowText.Clock((int)left)}"
        : guardian.Meal is GoodAmount meal ? $" and eats {Goods(meal, match)} at a time" : $" and takes {guardian.Power} power";

    private static string Goods(GoodAmount meal, MatchController match) => $"{meal.Amount} {match.Config.Goods.GetDisplayName(meal.Good)}";

    private static string NameOf(GuardianView guardian, MatchController match) => match.Config.Units.Find(guardian.Definition)?.DisplayName ?? guardian.Definition.Value;
}
