using System.Linq;
using Godot;
using NexusClash.Cards;
using NexusClash.Cards.Effects;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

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
        // Whoever finds one that was on nobody more than others is no victim.
        string against = MatchConfig.FindCard(scheme)?.Target is CardTargetKind.Good or CardTargetKind.OwnSide or CardTargetKind.Ground ? string.Empty : $" against {whom}";
        return wasCaught ? $"{who} caught sending a {card}{against}" : $"{who} behind the {card}{against}";
    }

    /// <summary>"On strike: your Smelter".</summary>
    public static string Started(CardDefinition card, BuildingView building, MatchController match)
    {
        string name = MatchConfig.DisplayNameOf(building.Definition, match.Config);
        return $"{card.StatusText}: {(match.Controls(building.Side) ? "your" : $"{SideNames.Of(building.Side)}'s")} {name}";
    }

    /// <summary>"Claim in dispute: your stake".</summary>
    public static string StartedAtStake(CardDefinition card, SideId side, MatchController match) =>
        $"{card.StatusText}: {(match.Controls(side) ? "your" : $"{SideNames.Of(side)}'s")} stake";

    /// <summary>For how many more seconds nobody can trade in the Shares of <paramref name="side"/>; 0 when anybody can.</summary>
    public static int SharesClosedFor(MatchView view, SideId side) =>
        view.Cards.FirstOrDefault(card => card.IsWorking && card.Target.Side == side && MatchConfig.FindCard(card.Card)?.Effects.Any(effect => effect is CloseShareTradeDefinition) == true) is CardView closed
            ? Mathf.CeilToInt(closed.SecondsLeft ?? 0f) : 0;

    /// <summary>"On strike for 32 s", "Strike in 8 s" before it works, or only what it is called for one that doesn't run out.</summary>
    public static string Status(CardDefinition card, CardView view) =>
        view.IsAfter ? $"Closed after {card.DisplayName} for {Mathf.CeilToInt(view.SecondsLeft ?? 0f)} s"
        : !view.IsWorking ? $"{card.DisplayName} in {Mathf.CeilToInt(view.StartsInSeconds)} s"
        : view.SecondsLeft is float left ? $"{card.StatusText} for {Mathf.CeilToInt(left)} s"
        : card.StatusText;

    /// <summary>"False Shortage on Ore: 0:32", "Straw Buyer: 2 more trades": a card that is at no building. A Spectator also reads whose it is and how much it hides.</summary>
    /// <param name="sender">Who played it, for a Spectator or when everybody may know; null for a player's own and for what nobody is told.</param>
    public static string Working(CardDefinition card, CardView view, MatchGoods goods, SideId? sender)
    {
        string on = view.Target.Good is DefinitionId good ? $" on {goods.GetDisplayName(good)}"
            : view.Target.Side is SideId side && card.Target is CardTargetKind.RivalSide or CardTargetKind.AnySide ? $" on {SideNames.Of(side)}"
            : string.Empty;
        string left = view.UsesLeft > 0 ? $"{view.UsesLeft} more trade{(view.UsesLeft == 1 ? string.Empty : "s")}"
            : view.SecondsLeft is float seconds ? TickerText.Span(Mathf.CeilToInt(seconds))
            : string.Empty;
        string whose = sender is SideId by ? $"{SideNames.Of(by)}'s " : string.Empty;
        return $"{whose}{card.DisplayName}{on}: {left}{(view.Hidden > 0 ? $", {view.Hidden} hidden" : string.Empty)}";
    }

    /// <summary><paramref name="text"/> with a capital letter in front.</summary>
    public static string Sentence(string text) => $"{char.ToUpperInvariant(text[0])}{text[1..]}";
}
