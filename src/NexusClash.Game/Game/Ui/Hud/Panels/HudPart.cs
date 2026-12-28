using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Ui.Hud.Panels;

/// <summary>What the player made of a <see cref="HudPart"/>.</summary>
public enum HudPartState
{
    /// <summary>As at the start.</summary>
    Usual,

    /// <summary>Less of it shows.</summary>
    Minimised,

    /// <summary>It stands on the screen on its own.</summary>
    Pinned,
}

/// <summary>The parts of the HUD that are no panels, but that the player minimises or pins, which is remembered with the layout.</summary>
public static class HudPart
{
    /// <summary>The news of the Market, which can stand above the build bar.</summary>
    public const string Ticker = "ticker";

    /// <summary>The lines of the Sides that a Spectator sees.</summary>
    public const string SideLines = "side_lines";

    public static readonly IReadOnlyList<string> All = [Ticker, SideLines];

    /// <summary>As settings.cfg has it, such as "pinned".</summary>
    public static string ToText(HudPartState state) => state.ToString().ToLowerInvariant();

    /// <summary>Reads what <see cref="ToText"/> wrote. The first players' files say "open pinned".</summary>
    public static HudPartState Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] words = text.Split(' ');
        return Enum.GetValues<HudPartState>().FirstOrDefault(state => words.Contains(ToText(state)));
    }
}
