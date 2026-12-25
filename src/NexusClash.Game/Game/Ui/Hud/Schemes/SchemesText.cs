using Godot;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.Schemes;

/// <summary>What the HUD says about Schemes and the cards in play.</summary>
public static class SchemesText
{
    /// <summary>"Cyan was behind the Strike against you", for one a guard caught "Cyan was caught sending a Strike against Lime".</summary>
    /// <param name="reader">Who reads it; null for a Spectator.</param>
    public static string Exposed(SideId? sender, SideId victim, DefinitionId scheme, bool wasCaught, SideId? reader)
    {
        bool isReader = sender != null && sender == reader;
        string who = isReader ? "you were" : $"{(sender is SideId side ? SideNames.Of(side) : "somebody")} was";
        string card = MatchConfig.GetCardDisplayName(scheme);
        string whom = victim == reader ? "you" : SideNames.Of(victim);
        return wasCaught ? $"{who} caught sending a {card} against {whom}" : $"{who} behind the {card} against {whom}";
    }

    /// <summary>"On strike: your Smelter".</summary>
    public static string Started(CardDefinition card, BuildingView building, MatchController match)
    {
        string name = MatchConfig.DisplayNameOf(building.Definition, match.Config);
        return $"{card.StatusText}: {(match.Controls(building.Side) ? "your" : $"{SideNames.Of(building.Side)}'s")} {name}";
    }

    /// <summary>"On strike for 32 s", "Strike in 8 s" before it works, or only what it is called for one that doesn't run out.</summary>
    public static string Status(CardDefinition card, CardView view) =>
        !view.IsWorking ? $"{card.DisplayName} in {Mathf.CeilToInt(view.StartsInSeconds)} s"
        : view.SecondsLeft is float left ? $"{card.StatusText} for {Mathf.CeilToInt(left)} s"
        : card.StatusText;

    /// <summary><paramref name="text"/> with a capital letter in front.</summary>
    public static string Sentence(string text) => $"{char.ToUpperInvariant(text[0])}{text[1..]}";
}
