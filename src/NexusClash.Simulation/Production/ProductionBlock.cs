namespace NexusClash.Simulation.Production;

/// <summary>Why a factory's next Unit or cycle cannot start.</summary>
public enum ProductionBlock
{
    /// <summary>Nothing holds it up (or there is nothing to start).</summary>
    None = 0,

    /// <summary>The factory is still a Construction site.</summary>
    UnderConstruction = 1,

    /// <summary>The Side cannot pay the cost; the factory lists the Goods missing.</summary>
    MissingGoods = 2,

    /// <summary>The Side's live Units and builds in progress already fill its Unit cap.</summary>
    UnitCap = 3,

    /// <summary>Nobody is inside a building that stands still without a crew; a running cycle keeps its progress.</summary>
    NoCrew = 4,

    /// <summary>A Hero's ability made it stand still: it rests after working faster, or stands braced. It keeps its progress.</summary>
    Resting = 5,

    /// <summary>The factory is being set up for another recipe, which lost the cycle it was on.</summary>
    Switching = 6,

    /// <summary>The building is closed while it is upgraded or folded up, which lost the cycle it was on.</summary>
    Closed = 7,

    /// <summary>A card stopped the building, such as a Scheme. It keeps its progress.</summary>
    Stopped = 8,

    /// <summary>What it made before still lies in its Out-tray, which has no room for another batch.</summary>
    OutTrayFull = 40,

    /// <summary>It does nothing without power, and gets none.</summary>
    NoPower = 44,

    /// <summary>The fire of a Generator went out: Workers have to turn its wheel first.</summary>
    FireOut = 45,

    /// <summary>Everybody inside rests after a long shift; a running cycle keeps its progress.</summary>
    CrewResting = 48,

    /// <summary>The crew it shares with another building works there. It keeps its progress.</summary>
    CrewNextDoor = 102,

    /// <summary>One of its type is badly damaged, and all of them were built after the same pattern. It keeps its progress.</summary>
    FaultyPattern = 107,

    /// <summary>Something out of a Glade stands in its door or keeps its crew. It keeps its progress.</summary>
    HeldUp = 113,

    /// <summary>A Ruin of its Side makes the same Good, and nobody else may while it stands.</summary>
    MadeInMould = 114,

    /// <summary>The ground it works on has lost what it needs there, such as the light of a lamp (<see cref="Definitions.BuildingGroundRecord"/>). It keeps its progress.</summary>
    NoLight = 170,
}
