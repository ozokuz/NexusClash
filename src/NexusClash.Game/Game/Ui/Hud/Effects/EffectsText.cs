using System.Linq;
using Godot;
using NexusClash.Cards;
using NexusClash.Cards.Effects;
using NexusClash.Match;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Effects;

/// <summary>What the list of effects says about each.</summary>
public static class EffectsText
{
    /// <summary>"Strike: Sawmill", "Wet week: 3 buildings".</summary>
    public static string Name(BuildingEffect effect, MatchController match) => $"{(effect.IsAfter ? $"After {NameOf(effect)}" : NameOf(effect))}: {Where(effect, match)}";

    /// <summary>"0:32", "in 0:08" before it begins, and nothing for one that doesn't run out.</summary>
    public static string Clock(BuildingEffect effect) =>
        effect.IsComing ? $"in {TickerText.Span(Mathf.CeilToInt(effect.StartsInSeconds))}"
        : effect.SecondsLeft is float left ? TickerText.Span(Mathf.CeilToInt(left))
        : string.Empty;

    /// <summary>What it does in a sentence, and what the player can do about it.</summary>
    public static TooltipContent Tooltip(BuildingEffect effect, bool isHard)
    {
        string body = effect.IsShock ? $"{MatchConfig.FindShock(effect.Source)?.DescribeStrength(isHard).Replace('\n', ' ')}\nA building you Cover works on through it: select one."
            : effect.IsAfter ? "Closed until the time is up."
            : $"{MatchConfig.FindCard(effect.Source)?.DescribeToVictim()}{Answer(effect)}";
        return new TooltipContent { Title = NameOf(effect), Body = $"{body}\nClick to look there." };
    }

    public static Texture2D? Icon(BuildingEffect effect) => effect.IsShock ? MatchConfig.FindShock(effect.Source)?.Icon : MatchConfig.FindCard(effect.Source)?.Icon;

    private static string NameOf(BuildingEffect effect) => effect.IsShock ? MatchConfig.FindShock(effect.Source)?.DisplayName ?? effect.Source.Value : MatchConfig.GetCardDisplayName(effect.Source);

    private static string Where(BuildingEffect effect, MatchController match) =>
        effect.Tolled > 0 ? $"Freight of {Count(effect.Tolled)}"
        : effect.Buildings.Count > 1 ? Count(effect.Buildings.Count)
        : effect.Buildings.Count == 1 && match.LastView?.TryGetBuilding(effect.Buildings[0], out BuildingView building) == true ? MatchConfig.DisplayNameOf(building.Definition, match.Config)
        : "your stake";

    private static string Count(int buildings) => buildings == 1 ? "1 building" : $"{buildings} buildings";

    private static string Answer(BuildingEffect effect)
    {
        string answer = MatchConfig.FindScheme(effect.Source) is { BuyOffCredits: > 0 } scheme ? $"\nSelect the building to end it: {scheme.BuyOffText} ({scheme.BuyOffCredits} Credits)." : string.Empty;
        return MatchConfig.FindCard(effect.Source)?.Effects.OfType<EndWhenReadDefinition>().FirstOrDefault() is EndWhenReadDefinition read
            ? $"{answer}\nA Worker who stands there for {read.WorkerSeconds} s ends it." : answer;
    }
}
