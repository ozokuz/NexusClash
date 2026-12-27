using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>How a contest stands, on the card of its Map event, and the buttons to take part in it. Each kind of contest has its own (<see cref="NexusClash.MapEvents.Contests.ContestDefinition.Board"/>).</summary>
public abstract partial class ContestBoard : VBoxContainer
{
    /// <summary>Shows the open <paramref name="mapEvent"/>, whose <see cref="MapEventView.Contest"/> is of this board's kind.</summary>
    /// <param name="rules">The event as this match plays it.</param>
    /// <param name="input">Gives the player's Orders; null for who gives none.</param>
    public abstract void Show(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input);
}
