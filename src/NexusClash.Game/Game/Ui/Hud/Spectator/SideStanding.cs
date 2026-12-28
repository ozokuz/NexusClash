using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Production;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Spectator;

/// <summary>What one line about a Side says: its colour, its name and the one number that decides the match.</summary>
public readonly record struct SideStanding(SideId Side, string Name, Color Colour, string Number, bool IsDefeated)
{
    private const string Unknown = "–";

    public static SideStanding Of(MatchView view, SideView side) =>
        new(side.Side, SideNames.Of(side.Side), SidePaletteResource.Default.Of(side.Side).Colour, Measure(view, side).Number, side.IsDefeated);

    /// <summary>"Renown", "Worth" or "Units": what the numbers of the match count.</summary>
    public static string MeasureOf(MatchView view) => view.Sides.Count == 0 ? string.Empty : Measure(view, view.Sides[0]).Name;

    /// <summary>The one place that knows which number decides: Renown in a match that is won by it, else Worth where Sides have one, else their Units.</summary>
    private static (string Name, string Number) Measure(MatchView view, SideView side) => view.Events?.Open is { WinsIn.Count: > 0 } open ? ("Renown", $"{open.Renown[(int)side.Side]}")
        : side.Worth is { } worth ? ("Worth", CreditsText.Whole(worth.Worth))
        : ("Units", side.HalfPlacesUsed is int used ? $"{UnitPlaces.Format(used)}/{side.UnitCap}" : Unknown);
}
