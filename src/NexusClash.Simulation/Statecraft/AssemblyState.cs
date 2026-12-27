using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Statecraft;

/// <summary>A law of <see cref="CallAssembly"/>, voted on or in force.</summary>
internal sealed class Motion
{
    private DefinitionId? _law;
    private SideId? _by;
    private SideId? _named;
    private long _endsAt;

    public DefinitionId Law { get => _law!.Value; init => _law = value; }

    /// <summary>Who called the vote.</summary>
    public SideId By { get => _by!.Value; init => _by = value; }

    /// <summary>The Side it is against; null for a law that names none.</summary>
    public SideId? Named { get => _named; init => _named = value; }

    /// <summary>The tick at which the vote closes, or the law ends where no Storm comes.</summary>
    public long EndsAt { get => _endsAt; init => _endsAt = value; }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _law);
        _by = AuctionHouse.WalkSide(walker, _by);
        _named = AuctionHouse.WalkSide(walker, _named);
        walker.Walk(ref _endsAt);
    }

    public static Motion? Walked(IStateWalker walker, Motion? motion)
    {
        bool isThere = motion != null;
        walker.Walk(ref isThere);
        motion = !isThere ? null : walker.IsReading ? new Motion() : motion;
        motion?.Walk(walker);
        return motion;
    }
}

/// <summary>What all Sides decide together, and how each of them stands to it.</summary>
internal sealed class AssemblyState(int sides)
{
    private readonly int[] _votes = new int[sides];
    private readonly int[] _calledIn = new int[sides];
    private readonly int[] _breaches = new int[sides];
    private readonly long[] _brokeAt = new long[sides];

    /// <summary>What is voted on now; null for nothing.</summary>
    public Motion? Open { get; private set; }

    /// <summary>The law in force; null for none.</summary>
    public Motion? Law { get; private set; }

    /// <summary>How <paramref name="side"/> votes on <see cref="Open"/>; null while it hasn't.</summary>
    public bool? VoteOf(SideId side) => _votes[(int)side] == 0 ? null : _votes[(int)side] > 0;

    public void Vote(SideId side, bool isYes) => _votes[(int)side] = isYes ? 1 : -1;

    /// <summary>The Weather cycle in which <paramref name="side"/> last called a vote; 0 for never.</summary>
    public int CalledIn(SideId side) => _calledIn[(int)side];

    /// <summary>How often <paramref name="side"/> broke the law that is in force.</summary>
    public int BreachesOf(SideId side) => _breaches[(int)side];

    public void Begin(Motion motion, int cycle)
    {
        Open = motion;
        System.Array.Clear(_votes);
        _calledIn[(int)motion.By] = cycle;
        Vote(motion.By, isYes: true);
    }

    public void Close() => Open = null;

    public void Pass(Motion? law)
    {
        Law = law;
        System.Array.Clear(_breaches);
        System.Array.Clear(_brokeAt);
    }

    /// <summary><paramref name="side"/> broke the law; false when that was so short a time ago that it counts as the same.</summary>
    public bool Breach(SideId side, long tick, long quietTicks)
    {
        if (BreachesOf(side) > 0 && tick - _brokeAt[(int)side] < quietTicks)
        {
            return false;
        }

        _breaches[(int)side]++;
        _brokeAt[(int)side] = tick;
        return true;
    }

    public void Walk(IStateWalker walker)
    {
        Open = Motion.Walked(walker, Open);
        Law = Motion.Walked(walker, Law);
        for (int seat = 0; seat < _votes.Length; seat++)
        {
            walker.Walk(ref _votes[seat]);
            walker.Walk(ref _calledIn[seat]);
            walker.Walk(ref _breaches[seat]);
            walker.Walk(ref _brokeAt[seat]);
        }
    }
}
