namespace NexusClash.Simulation.Carts;

/// <summary>Where a Cart is, as the roads see it. Saved in Keyframes.</summary>
internal enum CartPlace : byte
{
    /// <summary>In the yard of a building, off the road and in nobody's way.</summary>
    Yard = 0,

    /// <summary>On the road, in its file.</summary>
    Road = 1,

    /// <summary>On the verge beside the road, in nobody's way.</summary>
    Verge = 2,
}

/// <summary>What a Cart is doing, for its own Team. Sent in views: the numbers stay as they are.</summary>
public enum CartActivity : byte
{
    /// <summary>It has no line and nothing on it.</summary>
    Free = 0,

    /// <summary>It has work, and nobody pulls it.</summary>
    NeedsPuller = 1,

    /// <summary>It is being loaded or unloaded.</summary>
    Loading = 2,

    /// <summary>It is on its way.</summary>
    Driving = 3,

    /// <summary>It stands in a queue, or beside the road until there is room.</summary>
    InQueue = 4,

    /// <summary>The Depot it loads at has none of the Good to give away.</summary>
    WaitsForGoods = 5,

    /// <summary>The Depot it loads at has some of the Good, but keeps it.</summary>
    WaitsForKeep = 6,

    /// <summary>There is no room where its Goods should go.</summary>
    WaitsForRoom = 7,

    /// <summary>No road leads to where it should go.</summary>
    NoRoad = 8,

    /// <summary>It is broken.</summary>
    Broken = 9,

    /// <summary>An enemy holds it up and takes what is on it.</summary>
    HeldUp = 10,

    /// <summary>It stands still until the Storm is over.</summary>
    WaitsOutStorm = 11,

    /// <summary>It waits for the others of its convoy, or for the time they leave.</summary>
    WaitsForConvoy = 12,

    /// <summary>The ground under it is closed, and it stands still until that opens.</summary>
    WaitsForGround = 13,
}
