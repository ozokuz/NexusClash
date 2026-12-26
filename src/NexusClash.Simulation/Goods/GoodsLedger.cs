using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>Why the Goods in a match became more or fewer. Kept in Keyframes: append only, and give each new way to lose Goods its own.</summary>
internal enum GoodsFlow
{
    /// <summary>Put into a store or onto the ground by a rule: opening Goods, what a building made, refunds, gifts and what a wreck left.</summary>
    Deposited = 0,

    /// <summary>Taken out of a Deposit by hand.</summary>
    Gathered = 1,

    /// <summary>Taken out of a store by a rule: made into something else, built with, fired or paid.</summary>
    Used = 2,

    /// <summary>Lost with the building it lay in: what didn't fall out of it.</summary>
    LostWithBuilding = 3,

    /// <summary>It lay on the ground until its time was up.</summary>
    LostOnGround = 4,

    /// <summary>Its Side had no place left at all to put it.</summary>
    LostWithoutStore = 5,

    /// <summary>Lost with the Cart it was on: what didn't fall off it.</summary>
    LostWithCart = 6,

    /// <summary>Eaten by somebody.</summary>
    Eaten = 7,

    /// <summary>Used up by people as a comfort.</summary>
    Enjoyed = 8,

    /// <summary>It went flat: a comfort that doesn't keep, at the end of a cycle.</summary>
    WentFlat = 9,

    /// <summary>Used on a Unit to keep it going, such as a Maintenance Kit.</summary>
    UsedOnUnits = 10,

    /// <summary>Water took it off the ground (<see cref="Events.IEventHost.Flood"/>).</summary>
    WashedAway = 11,

    /// <summary>Something of a Map event took it off a Cart: bandits, or what ate the road with the Cart on it. What bandits had lies there again as a gift.</summary>
    TakenByEvent = 12,
}

/// <summary>What came into a match and left it, by <see cref="GoodsFlow"/> and Good. What came less what left must lie somewhere: the conservation check counts it.</summary>
internal sealed class GoodsLedger
{
    private readonly long[,] _amounts;

    public GoodsLedger(int goodCount)
    {
        _amounts = new long[System.Enum.GetValues<GoodsFlow>().Length, goodCount];
    }

    public long this[GoodsFlow flow, int good] => _amounts[(int)flow, good];

    public void Note(GoodsFlow flow, int good, int amount) => _amounts[(int)flow, good] += amount;

    /// <summary>How much of <paramref name="good"/> there has to be now.</summary>
    public long Expected(int good)
    {
        long expected = 0;
        for (int flow = 0; flow < _amounts.GetLength(0); flow++)
        {
            expected += (GoodsFlow)flow is GoodsFlow.Deposited or GoodsFlow.Gathered ? _amounts[flow, good] : -_amounts[flow, good];
        }

        return expected;
    }

    public void Walk(IStateWalker walker)
    {
        for (int flow = 0; flow < _amounts.GetLength(0); flow++)
        {
            for (int good = 0; good < _amounts.GetLength(1); good++)
            {
                walker.Walk(ref _amounts[flow, good]);
            }
        }
    }
}
