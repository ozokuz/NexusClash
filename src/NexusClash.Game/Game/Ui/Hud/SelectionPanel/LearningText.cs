using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the HUD says about the work in a building to learn in: to its own Team all of it, to others what they see from outside.</summary>
public static class LearningText
{
    /// <summary>"Closed: becomes a Great Study Hall (32s left)"; empty once it is one, as its title says so.</summary>
    public static string Upgrade(UpgradeView? upgrade, string great) => upgrade is { IsClosed: true } ? $"Closed: becomes a {great} ({Mathf.CeilToInt(upgrade.SecondsLeft)}s left)" : string.Empty;

    /// <summary>One line for each thing there is to say about <paramref name="building"/>; empty for any other building.</summary>
    public static string Of(BuildingView building, MatchController match)
    {
        if (building.IsUnderConstruction == true || match.TreeOf(building.Side) is not ResearchTree tree || match.Definitions?.GetBuilding(building.Definition) is not { IsForLearning: true } record)
        {
            return string.Empty;
        }

        List<string> lines = [];
        LearningDetail? own = building.Detail?.Learning;
        ResearchNotesView? notes = match.LastView?.SideOf(building.Side)?.Research?.Notes;
        if (own?.Copying is int copied)
        {
            lines.Add($"Copies a paper on {match.Config.TechnologyNameOf(tree[copied].Id)}: {own.CopyPercent}%");
        }

        if (own is { HasComforts: false, Copying: null })
        {
            lines.Add("Without comforts they learn slower, and only one technology");
        }

        if (record.Sky != null)
        {
            lines.Add(OfDome(building.Learning?.IsDomeOpen == true, own, match.LastView?.Weather?.Phase));
        }

        if (record.Study?.Tests is { Count: > 0 } tests)
        {
            bool isTesting = building.Learning?.IsTesting == true;
            lines.Add(own != null && isTesting ? $"Tests {match.Config.Goods.GetDisplayName(tests[own.Test].Good)}: {own.TestPercent}%. Everybody hears it"
                : isTesting ? "Something is being tested" : "No test is on");
        }

        if (record.Expedition != null && own != null)
        {
            lines.Add(OfExpedition(own, match));
        }

        if (record.Archive != null)
        {
            int papers = PapersIn(building);
            lines.Add(papers == 0 ? "No papers in it" : papers == 1 ? "1 paper in it" : $"{papers} papers in it");
            if (notes is { BankRoom: > 0 })
            {
                lines.Add($"Keeps {notes.Banked} of {notes.BankRoom} Knowledge for what you study next");
            }
        }

        return string.Join("\n", lines);
    }

    /// <summary>"5 Mana for 20 Knowledge, 30 s".</summary>
    public static string OfTest(TestRecord test, MatchConfig config) => $"{test.Amount} {config.Goods.GetDisplayName(test.Good)} for {test.Knowledge} Knowledge, {test.Seconds} s";

    /// <summary>How many papers lie in <paramref name="building"/>, as far as the viewer sees.</summary>
    private static int PapersIn(BuildingView building) => building.Stores.Sum(store => store.Held.Where(held => MatchDefinitions.TechnologyOn(held.Good) != null).Sum(held => held.Amount));

    private static string OfDome(bool isOpen, LearningDetail? own, WeatherPhase? phase)
    {
        if (!isOpen)
        {
            return "The dome is shut: nobody learns from the sky";
        }

        string? what = phase switch { WeatherPhase.Omen => "Omen", WeatherPhase.Storm => "Storm", _ => null };
        return own == null || what == null ? "The dome is open" : $"The dome is open. They have watched {own.WatchedPercent}% of this {what}";
    }

    private static string OfExpedition(LearningDetail own, MatchController match)
    {
        if (own.PackedPercent is int packed)
        {
            return $"Being packed: {packed}%";
        }

        StrangePlaceKind? kind = match.LastView?.StrangePlaces.FirstOrDefault(place => place.Number == own.Place)?.Kind;
        string? name = match.Config.PlayedEnvironment.StrangePlaces.FirstOrDefault(each => each.Kind == kind)?.DisplayName;
        return own.Place == 0 ? "No strange place in reach that nobody has been to" : $"Looks for samples: {name ?? "a strange place"}, {own.PlacePercent}%";
    }
}
