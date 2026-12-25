using System.Linq;
using Godot;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.Ui.Hud.Shocks;

/// <summary>What the HUD says about shocks and forecasts. The reader is null for a Spectator.</summary>
public static class ShockText
{
    /// <summary>"mild" or "hard".</summary>
    public static string Strength(bool isHard) => isHard ? "hard" : "mild";

    /// <summary>"Wet week: Wood gets hard to gather and dear".</summary>
    public static string Forecast(ShockDefinition shock) => $"{shock.DisplayName}: {shock.Description}";

    /// <summary>"Wet week, hard: No Wood comes in at all.", every line of what it does.</summary>
    public static string Current(ShockDefinition shock, bool isHard) => $"{shock.DisplayName}, {Strength(isHard)}: {shock.DescribeStrength(isHard).Replace('\n', ' ')}";

    /// <summary>What is known of how strong it will be and who paid to know: "Mild or hard? Lime has read it".</summary>
    public static string Known(ForecastView forecast, SideId? reader)
    {
        string strength = forecast.IsHard is bool isHard ? $"It will be {Strength(isHard)}." : "Mild or hard?";
        string readers = forecast.Readers.Count == 0 ? string.Empty
            : $" Read by {string.Join(" and ", forecast.Readers.Select(side => side == reader ? "you" : SideNames.Of(side)))}.";
        return $"{strength}{readers}{(forecast.IsEarly ? " Only your Weather Vane shows this yet." : string.Empty)}";
    }

    /// <summary>"1:07".</summary>
    public static string Clock(float seconds) => TickerText.Span(Mathf.CeilToInt(seconds));
}
