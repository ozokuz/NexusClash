using NexusClash.Player;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Hud.Panels;

/// <summary>How a panel begins a match until the player changes that.</summary>
public enum PanelStart
{
    Closed,
    Open,

    /// <summary>Open, and it stays so when another opens in its place.</summary>
    Pinned,
}

/// <summary>A panel of the HUD that the player opens, closes, minimises, moves and pins. All of them are in <see cref="HudPanelTable"/>.</summary>
/// <param name="Id">Its name in settings.cfg and in its scene, which never changes.</param>
/// <param name="Name">What its header, its button and the Controls overlay say.</param>
/// <param name="Description">What the tooltip of its button says it is for.</param>
/// <param name="Action">What opens and closes it by key; null for one that something else in the HUD opens, which has no button in the row either.</param>
/// <param name="Home">Where it stands until it is dragged: at an edge of the screen, never in the middle.</param>
public sealed record HudPanelDefinition(string Id, string Name, string Description, GameAction? Action, PanelPlace Home)
{
    /// <summary>The white picture on its button, in the folder of the UI kit's icons; null writes the name there.</summary>
    public string? Icon { get; init; }

    public PanelStart AtStart { get; init; }

    /// <summary>The Match mode that it begins open and pinned in, for those who play and those who watch; null for none.</summary>
    public DefinitionId? PinnedIn { get; init; }

    /// <summary>A screen of its own over the whole window, which takes the keyboard. It covers panels without closing them, is neither moved, minimised nor pinned, and no match begins with it.</summary>
    public bool IsScreen { get; init; }

    /// <summary>Nothing in it ever is a notice. A mode with only such panels keeps no room for notices.</summary>
    public bool IsQuiet { get; init; }

    /// <summary>The same for a Spectator or in a Replay, which have a layout of their own.</summary>
    public PanelStart WhenWatching { get; init; }

    /// <summary>What it is as long as the player changed nothing.</summary>
    public PanelState StartOf(bool isWatching, string? mode = null)
    {
        PanelStart start = PinnedIn is DefinitionId pinnedIn && pinnedIn.Value == mode ? PanelStart.Pinned : isWatching ? WhenWatching : AtStart;
        return new PanelState(start != PanelStart.Closed, false, start == PanelStart.Pinned, null);
    }
}
