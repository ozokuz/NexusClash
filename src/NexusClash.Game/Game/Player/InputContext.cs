using System.Linq;

namespace NexusClash.Player;

/// <summary>When an action of the player listens. <see cref="InputContexts"/> tells when each is live, and which of them can be at the same time.</summary>
public enum InputContext
{
    /// <summary>Always, also while a screen has the keyboard.</summary>
    Always,

    /// <summary>In the match, whatever is selected.</summary>
    Match,

    /// <summary>In the match, in combat mode.</summary>
    Combat,

    /// <summary>In the match, in building mode.</summary>
    Building,

    /// <summary>With no building in hand.</summary>
    EmptyHands,

    /// <summary>With a building in hand, to place.</summary>
    BuildingInHand,

    /// <summary>With no factory selected, for what Units are told to do.</summary>
    Units,

    /// <summary>With the Hero selected.</summary>
    Hero,

    /// <summary>With a factory selected.</summary>
    Factory,

    /// <summary>In a match with a Market, also while it has the keyboard: it takes only its own keys.</summary>
    Market,

    /// <summary>On the research screen, which takes every key.</summary>
    Research,
}

/// <summary>What decides which contexts are live: where the player is, and what is selected and in hand.</summary>
/// <param name="IsUnderMenu">The pause menu, the Controls overlay or the like is over the match.</param>
/// <param name="IsResearching">The research screen is open.</param>
/// <param name="IsBuilding">The number keys pick from the build bar.</param>
/// <param name="HasBuildingInHand">A building or a tool is being placed.</param>
/// <param name="Selected"><see cref="InputContext.Hero"/> or <see cref="InputContext.Factory"/> when that is selected, which are never both; null for anything else.</param>
public readonly record struct InputSituation(bool IsUnderMenu, bool IsResearching, bool IsBuilding, bool HasBuildingInHand, InputContext? Selected);

/// <summary>The one rule for when a context is live, and so for which actions can't share a key.</summary>
public static class InputContexts
{
    private static readonly bool[] _either = [false, true];

    private static readonly InputSituation[] _situations =
    [
        .. from isUnderMenu in _either
           from isResearching in _either
           from isBuilding in _either
           from hasBuildingInHand in _either
           from selected in new InputContext?[] { null, InputContext.Hero, InputContext.Factory }
           select new InputSituation(isUnderMenu, isResearching, isBuilding, hasBuildingInHand, selected)
    ];

    /// <summary>Whether the actions of <paramref name="context"/> do anything in <paramref name="situation"/>.</summary>
    public static bool IsLive(InputContext context, InputSituation situation) => context switch
    {
        InputContext.Always => true,
        _ when situation.IsUnderMenu => false,
        InputContext.Research => situation.IsResearching,
        _ when situation.IsResearching => false,
        InputContext.Combat => !situation.IsBuilding,
        InputContext.Building => situation.IsBuilding,
        InputContext.EmptyHands => !situation.HasBuildingInHand,
        InputContext.BuildingInHand => situation.HasBuildingInHand,
        InputContext.Units => situation.Selected != InputContext.Factory,
        InputContext.Hero or InputContext.Factory => situation.Selected == context,
        _ => true,
    };

    /// <summary>Whether something in <paramref name="one"/> and something in <paramref name="other"/> can listen at the same time.</summary>
    public static bool CanCoincide(InputContext one, InputContext other) => _situations.Any(situation => IsLive(one, situation) && IsLive(other, situation));

    /// <summary>Whether the arrows and Enter are taken: a screen that <paramref name="context"/> listens on uses them itself.</summary>
    public static bool HasFixedArrows(InputContext context) => context is InputContext.Always or InputContext.Market or InputContext.Research;
}
