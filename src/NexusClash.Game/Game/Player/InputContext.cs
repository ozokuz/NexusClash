namespace NexusClash.Player;

/// <summary>When an action of the player listens. <see cref="InputContexts"/> tells which of these can be at the same time.</summary>
public enum InputContext
{
    /// <summary>Always, also while a screen has the keyboard.</summary>
    Always,

    /// <summary>In the match, whatever is selected.</summary>
    Match,

    /// <summary>In the match, while the player isn't picking a building.</summary>
    Combat,

    /// <summary>While the player picks a building.</summary>
    Building,

    /// <summary>With no building in hand.</summary>
    EmptyHands,

    /// <summary>With a building in hand, to place.</summary>
    BuildingInHand,

    /// <summary>With the Hero selected.</summary>
    Hero,

    /// <summary>With a factory selected.</summary>
    Factory,

    /// <summary>In a match with a Market, also while it has the keyboard: it takes only its own keys.</summary>
    Market,

    /// <summary>On the research screen, which takes every key.</summary>
    Research,
}

/// <summary>The one rule for which contexts go together, and so which actions can't share a key.</summary>
public static class InputContexts
{
    /// <summary>Whether something in <paramref name="one"/> and something in <paramref name="other"/> can listen at the same time.</summary>
    public static bool CanCoincide(InputContext one, InputContext other) => one == other || !(AreApart(one, other) || AreApart(other, one));

    /// <summary>Whether the arrows and Enter are taken: a screen that <paramref name="context"/> listens on uses them itself.</summary>
    public static bool HasFixedArrows(InputContext context) => context is InputContext.Always or InputContext.Market or InputContext.Research;

    private static bool AreApart(InputContext one, InputContext other) => (one, other) switch
    {
        (InputContext.Research, not InputContext.Always) => true,
        (InputContext.Combat, InputContext.Building) => true,
        (InputContext.EmptyHands, InputContext.BuildingInHand) => true,
        // A Hero and a building are never selected together.
        (InputContext.Hero, InputContext.Factory) => true,
        _ => false,
    };
}
