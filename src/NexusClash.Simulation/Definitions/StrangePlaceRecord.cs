namespace NexusClash.Simulation.Definitions;

/// <summary>What makes a place strange, by which the match knows where there is one and the game how to draw it. Ids are saved in Keyframes and never change.</summary>
public enum StrangePlaceKind
{
    /// <summary>Lightning struck there.</summary>
    LightningScar = 1,

    /// <summary>A Storm burnt out a power network there.</summary>
    BurntNetwork = 2,

    /// <summary>A Deposit was used up there.</summary>
    EmptyDeposit = 3,

    /// <summary>High ground, far from every HQ.</summary>
    HighGround = 4,

    /// <summary>One of the Deposits furthest from every HQ.</summary>
    FarDeposit = 5,

    /// <summary>Somebody opened a Glade there. It lies outside the way in, as nothing but a Camp stands in a Glade.</summary>
    OpenedGlade = 6,
}

/// <summary>One kind of strange place that a world has. A Field Laboratory finds samples there, once.</summary>
/// <param name="Kind">What makes it strange.</param>
/// <param name="Samples">How many samples there are.</param>
/// <param name="Most">The most of this kind that nobody has been to yet. What a Storm or use makes beyond that takes the place of the oldest.</param>
/// <param name="Spacing">How far it is at least from every other strange place, in metres.</param>
public sealed record StrangePlaceRecord(StrangePlaceKind Kind, int Samples, int Most, float Spacing);
