using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Hud.Market;
using NexusClash.World.Places;

namespace NexusClash.World.Clearing;

/// <summary>The words for what Workers would clear away. All of it counts only what the player knows of.</summary>
public static class ClearingText
{
    public const string StrokeIsFull = "This stroke gets no longer";

    public static string HowTo => KeyText.Fill(
        $"Click {AnyOf(name => $"a {name}")} to clear it, or drag over an area\n{KeyText.Of(GameActions.SwitchBrush)} for a brush");

    public static string HowToPaint => KeyText.Fill(
        $"Hold the left button and paint over {AnyOf(name => $"{name}s")}\n{KeyText.Of(GameActions.SmallerBrush)} {KeyText.Of(GameActions.LargerBrush)} for its size, {KeyText.Of(GameActions.SwitchBrush)} for an area");

    /// <summary>Said of the time where Workers bring home each load, which nobody can reckon beforehand.</summary>
    public const string WithoutTheWays = ", plus the ways home with each load";

    public const string GoesOn = "Workers go on as they discover more in it";

    /// <summary>"14 trees", "3 trees and 1 rock".</summary>
    public static string Pieces(ClearingPreview clearing, MatchConfig config) => string.Join(" and ", clearing.Pieces
        .GroupBy(piece => piece.Fill is DefinitionId id ? config.FindFill(id)?.PieceName ?? string.Empty : string.Empty)
        .Select(group => $"{group.Count()} {group.Key}{(group.Count() == 1 ? string.Empty : "s")}"));

    /// <summary>"Left-click to clear 1 tree: 0:08 for 3 Workers".</summary>
    public static string OfPiece(ClearingPreview clearing, MatchConfig config, int workers) =>
        $"Left-click to clear {Pieces(clearing, config)}: {Time(clearing, workers)}{(PlaceText.OfClearing(clearing.Pieces[0], config) is { Length: > 0 } rough ? $"\n{rough}" : string.Empty)}";

    /// <summary>What an area or a stroke says. More may fall than it counts, so it says that too.</summary>
    public static string OfArea(ClearingPreview clearing, MatchConfig config, int workers) => clearing.Pieces.Count == 0
        ? "Nothing known to clear here"
        : $"Clear {Pieces(clearing, config)} you know of: about {Time(clearing, workers)}\n{GoesOn}";

    /// <summary>"Clears 4 trees first, 1:36 for 1 Worker" for what is placed on them; empty on free ground.</summary>
    public static string OfSite(ClearingPreview? clearing, MatchConfig config) =>
        clearing is not { Pieces.Count: > 0 } ? string.Empty : $"Clears {Pieces(clearing, config)} first, {Time(clearing, 1)}";

    /// <summary>The pieces of the fills of every world: "a tree or a rock".</summary>
    private static string AnyOf(Func<string, string> worded) => string.Join(" or ", MatchConfig.PieceNames.Select(worded));

    private static string Time(ClearingPreview clearing, int workers) =>
        $"{TickerText.Span(Mathf.CeilToInt(clearing.Seconds / Mathf.Max(1, workers)))} for {(workers == 1 ? "1 Worker" : $"{workers} Workers")}{(clearing.IsCarriedHome ? WithoutTheWays : string.Empty)}";
}
