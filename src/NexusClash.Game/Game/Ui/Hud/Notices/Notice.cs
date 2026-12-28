using Godot;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud.Panels;

namespace NexusClash.Ui.Hud.Notices;

/// <summary>One line of what goes on, as <see cref="MatchNotices"/> reads it from the view of the match. <see cref="NoticeBoard"/> decides whether and where it shows.</summary>
/// <param name="Key">What stays the same as long as it is the same matter, and is another for the next one.</param>
/// <param name="Panel">The panel that has all of it, which a click opens unless there is a <see cref="Place"/> to go to; null for one that no panel has more about.</param>
public sealed record Notice(string Key, HudPanelDefinition? Panel, string Text)
{
    /// <summary>How long before its end a deadline gets loud, in seconds.</summary>
    public const float UsualLoudSeconds = 15f;

    public Texture2D? Icon { get; init; }

    /// <summary>What its countdown shows; null for one without.</summary>
    public float? SecondsLeft { get; init; }

    /// <summary>True when something begins at the end of the countdown, false when it ends then.</summary>
    public bool IsComing { get; init; }

    /// <summary>Whether somebody can still do something about it until the countdown ends. A countdown that only tells is none.</summary>
    public bool IsDeadline { get; init; }

    /// <summary>Whether the player can. A Spectator never can.</summary>
    public bool CanAct { get; init; }

    public float LoudSeconds { get; init; } = UsualLoudSeconds;

    /// <summary>Whether lives are lost now unless somebody does something: it shows under "hide all" too, and before all others.</summary>
    public bool IsUrgent { get; init; }

    /// <summary>Where the camera goes with a click; null for a line that opens its panel instead.</summary>
    public Vector3? Place { get; init; }

    /// <summary>The building there that a click selects; none for anything else.</summary>
    public EntityId Building { get; init; }

    /// <summary>The Glade it is about; none for anything else.</summary>
    public EntityId Glade { get; init; }

    /// <summary>The Patent whose licence is offered; null for anything else.</summary>
    public DefinitionId? Patent { get; init; }

    /// <summary>Who made the offer it is about; null for anything else.</summary>
    public SideId? Partner { get; init; }

    /// <summary>Shortly before a deadline of the player's, or while lives are lost.</summary>
    public bool IsLoud => IsUrgent || (IsDeadline && CanAct && SecondsLeft <= LoudSeconds);
}
