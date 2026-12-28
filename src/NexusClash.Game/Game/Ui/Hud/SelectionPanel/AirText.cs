using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The air people carry in words.</summary>
public static class AirText
{
    /// <summary>"Air for 1:24", or "No air left".</summary>
    public static string Left(AirView air) => air.IsEmpty ? "No air left" : $"Air for {air.SecondsLeft / 60}:{air.SecondsLeft % 60:00}";

    /// <summary>Whether its Unit loses HP for want of air, or will before it is back.</summary>
    public static bool IsDeadly(AirView air) => air.IsEmpty || air.Trouble is AirTrouble.NoSource or AirTrouble.NoWay or AirTrouble.TooLate;

    /// <summary>What is wrong, as a sentence of its own; empty while all is well.</summary>
    public static string Of(AirView air) => air.IsEmpty ? "Its tank is empty: it loses HP until it breathes again" : air.GoesOn && air.Trouble == AirTrouble.None ? "Goes on until its job is done" : Why(air.Trouble);

    /// <summary>The same for the notice, to follow "Your Worker" or "3 of your people"; empty while all is well.</summary>
    public static string Why(AirTrouble trouble) => trouble switch
    {
        AirTrouble.NoSource => "Runs out of air: you have none anywhere",
        AirTrouble.NoWay => "Runs out of air: it finds no way back",
        AirTrouble.JobTooFar => "Gave up its job: the way there and back takes all of its air",
        AirTrouble.TooLate => "Runs out of air before it is back",
        _ => string.Empty,
    };
}
