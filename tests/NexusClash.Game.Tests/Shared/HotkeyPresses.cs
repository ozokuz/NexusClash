using NexusClash.Match;
using NexusClash.Player;

namespace NexusClash.Tests.Shared;

internal static class HotkeyPresses
{
    /// <summary>Presses what does <paramref name="action"/>.</summary>
    public static bool HandleHotkey(this HumanPlayerInput input, GameAction action, bool addHeld, MatchController? match = null, bool attackMoveHeld = false) =>
        input.HandleHotkey(ControlBindings.Current.Of(action)[0], addHeld, match, attackMoveHeld);
}
