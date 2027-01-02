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

    /// <summary>Written by somebody who studies: a paper.</summary>
    Written = 11,

    /// <summary>Found by an expedition: a sample.</summary>
    Found = 12,

    /// <summary>A paper that somebody has learned from.</summary>
    Read = 13,

    /// <summary>A sample that somebody has learned from.</summary>
    Studied = 14,

    /// <summary>A copy in an Archive Vault that a newer one took the place of.</summary>
    Replaced = 15,

    /// <summary>What a Testing Range has tried until it broke.</summary>
    Tested = 16,

    /// <summary>It grew in a field.</summary>
    Grown = 17,

    /// <summary>It was ripe, and nobody brought it in before it rotted.</summary>
    Rotted = 18,

    /// <summary>Water took it off the ground (<see cref="Events.IEventHost.Flood"/>).</summary>
    WashedAway = 19,

    /// <summary>Something of a Map event took it off a Cart: bandits, or what ate the road with the Cart on it. What bandits had lies there again as a gift.</summary>
    TakenByEvent = 20,

    /// <summary>An animal took it to its nest. It lies there again as a gift.</summary>
    TakenByAnimals = 21,

    /// <summary>Kept a fire burning (<see cref="Definitions.HearthRecord"/>).</summary>
    Burned = 22,

    /// <summary>Something fell on it where it lay (<see cref="Definitions.ImpactRecord"/>).</summary>
    Flattened = 23,
}

/// <summary>What came into a match and left it, by <see cref="GoodsFlow"/> and Good. What came less what left must lie somewhere: the conservation check counts it.</summary>
/// <param name="goodCount">How many Goods the match has.</param>
/// <param name="firstPaper">Which of them is the first paper; all behind it are papers too.</param>
/// <param name="hasResearch">Whether people study in this Match mode; in any other what comes of that is no part of the state.</param>
internal sealed class GoodsLedger(int goodCount, int firstPaper, bool hasResearch)
{
    private static readonly int _flows = System.Enum.GetValues<GoodsFlow>().Length;
    private readonly long[,] _amounts = new long[_flows, goodCount];
    private bool _hasPapers;

    public long this[GoodsFlow flow, int good] => _amounts[(int)flow, good];

    /// <summary>How many Goods anybody can have by now: all but the papers until there is one. Every walk over all Goods stops here.</summary>
    public int InPlay => _hasPapers ? goodCount : firstPaper;

    public void Note(GoodsFlow flow, int good, int amount)
    {
        _amounts[(int)flow, good] += amount;
        _hasPapers |= amount != 0 && good >= firstPaper;
    }

    /// <summary>How much of <paramref name="good"/> there has to be now.</summary>
    public long Expected(int good)
    {
        long expected = 0;
        for (int flow = 0; flow < _flows; flow++)
        {
            expected += (GoodsFlow)flow is GoodsFlow.Deposited or GoodsFlow.Gathered or GoodsFlow.Written or GoodsFlow.Found or GoodsFlow.Grown ? _amounts[flow, good] : -_amounts[flow, good];
        }

        return expected;
    }

    public void Walk(IStateWalker walker)
    {
        if (firstPaper < goodCount)
        {
            walker.Walk(ref _hasPapers);
        }

        int flows = hasResearch ? _flows : (int)GoodsFlow.Written;
        for (int flow = 0; flow < flows; flow++)
        {
            for (int good = 0; good < InPlay; good++)
            {
                walker.Walk(ref _amounts[flow, good]);
            }
        }
    }
}
