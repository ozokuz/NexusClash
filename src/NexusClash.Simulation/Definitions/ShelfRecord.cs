namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The shelf of a post by the road: it holds a little of a few Goods its player chooses. It has no haulers of its own. Those of the circles it hangs on keep it filled, carry its Goods
/// on to the next post and from there to whatever stands near, and fighters fill up at it. Nothing locks it, so an enemy takes the whole post by standing there.
/// </summary>
public sealed record ShelfRecord
{
    /// <summary>How many Goods its player may choose.</summary>
    public int Goods { get; init; } = 1;

    /// <summary>How much of each fits.</summary>
    public int RoomPerGood { get; init; } = 1;

    /// <summary>How far away a building may stand that is served from it, in metres between the middles.</summary>
    public float Reach { get; init; }

    /// <summary>How far away the HQ, Depot or post may stand that it is filled from, in the same way.</summary>
    public float LinkReach { get; init; }

    /// <summary>True for one that only what lies on the same Elevation level is filled from and served from.</summary>
    public bool IsForItsLevel { get; init; }

    /// <summary>How long enemy fighters have to stand at it, with none of its own Team there, until it is theirs; 0 for one that nobody takes that way.</summary>
    public int TakenAfterSeconds { get; init; }
}
