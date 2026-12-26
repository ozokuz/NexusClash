using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>Batteries and Charging Stations in words.</summary>
public static class BatteryText
{
    /// <summary>For the placing hint of a building or a road further from every place to charge than a low Robot gets.</summary>
    public const string OutOfReach = "too far for Robots to go and charge";

    /// <summary>"64%  ·  5 min", with the minutes of work that are left; the seconds in the last two minutes.</summary>
    public static string Left(BatteryView battery) => battery.IsFlat ? "Flat" : $"{(battery.PerMille + 9) / 10}%  ·  {Time(battery.SecondsLeft)}";

    /// <summary>Why it won't be charged in time, to follow "goes flat"; empty while all is well.</summary>
    public static string Why(ChargeTrouble trouble) => trouble switch
    {
        ChargeTrouble.NoStation => "you have nowhere to charge",
        ChargeTrouble.NoWay => "it finds no way to charge",
        ChargeTrouble.TooFar => "it is too far from where it could charge",
        ChargeTrouble.NoPower => "there is no power where it could charge",
        ChargeTrouble.StaysOut => "Auto-charge is off",
        _ => string.Empty,
    };

    /// <summary>"2 of 2 pads in use, 3 more on the way  ·  charges at 40%" for a building where Robots charge.</summary>
    public static string Of(ChargingView? charging)
    {
        if (charging == null)
        {
            return string.Empty;
        }

        string pads = $"{charging.Charging} of {charging.Pads} pads in use";
        string coming = charging.Coming > 0 ? $", {charging.Coming} waiting or on the way" : string.Empty;
        string slow = charging.SharePercent == 0 ? "  •  No power: nobody charges" : charging.SharePercent < 100 ? $"  •  Charges at {charging.SharePercent}% speed: too little power" : string.Empty;
        return pads + coming + slow;
    }

    private static string Time(int seconds) => seconds >= 120 ? $"{seconds / 60} min" : $"{seconds} s";
}
