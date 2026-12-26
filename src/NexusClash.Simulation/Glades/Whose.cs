namespace NexusClash.Simulation.Glades;

/// <summary>Whom something is about that comes out of a Glade. It is one rule for all of them. Resources hold the numbers: append only.</summary>
public enum Whose
{
    /// <summary>Whoever gave the answer.</summary>
    Winner = 0,

    /// <summary>The Side with the building nearest the Glade: the clock doesn't care who opened it.</summary>
    Nearest = 1,

    /// <summary>Whoever opened it.</summary>
    Opener = 2,

    /// <summary>The nearest Side that isn't on the Team of who answered.</summary>
    WinnersRival = 3,

    /// <summary>The nearest Side that isn't on the Team of who opened it.</summary>
    OpenersRival = 4,

    /// <summary>Everybody.</summary>
    All = 5,
}
