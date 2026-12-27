using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// <paramref name="Pieces"/> of <paramref name="Good"/> in the open, which break if one goes on too long. Every Worker there cuts one every <paramref name="CutSeconds"/>, and they lie in heaps of <paramref name="Heap"/> beside it,
/// one row for each Side. At a number of cuts from <paramref name="BreaksFrom"/> to <paramref name="BreaksTo"/> that nobody knows, all that is left is dust. If somebody cut and then nobody is there for
/// <paramref name="QuietSeconds"/>, it settles before that: a Deposit of it with <paramref name="Yield"/> for the rest of the match.
/// </summary>
public sealed record CutSeam(DefinitionId Good, int Pieces, int CutSeconds, int Heap, int BreaksFrom, int BreaksTo, int QuietSeconds, int Yield) : ContestRules
{
    /// <summary>What the Host makes of its prize, in thousandths: it is counted out only once it is known how much it is.</summary>
    public int PrizePerMille { get; init; } = 1000;

    internal override IEnumerable<GoodAmount> Goods => [new(Good, 1)];

    internal override Contest Create() => new CutSeamContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { PrizePerMille = perMille };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Events?.Open != null && CutSeconds >= 1 && Heap >= 1 && BreaksFrom >= 1 && BreaksTo >= BreaksFrom && Pieces >= BreaksTo && QuietSeconds >= 1 && Yield >= 0, owner);
}

/// <summary>What becomes of the seam: the phase, and the state of its part.</summary>
public enum SeamPhase
{
    Hums = 0,
    Dust = 1,
    Settled = 2,
    Sank = 3,
}

/// <summary>The number at which it breaks never leaves the Host: only the cuts are to be seen.</summary>
internal sealed class CutSeamContest(CutSeam rules) : FieldContest, IHasSpots
{
    /// <summary>How far from the middle the heaps lie, in metres.</summary>
    private const float HeapsAt = 3.5f;

    private readonly int[] _worked = new int[(int)SideId.Neutral];

    /// <summary>What each Side cut and doesn't lie there yet.</summary>
    private readonly int[] _held = new int[(int)SideId.Neutral];
    private int _breaksAt;
    private int _quietFor;

    public override bool IsDecided => Phase != (int)SeamPhase.Hums;

    public override void Open(IEventHost host)
    {
        _breaksAt = host.Random.Next(rules.BreaksFrom, rules.BreaksTo + 1);
        Parts.Add(new FieldPart(host.Places[0], Good: rules.Good, Most: rules.Pieces));
    }

    public OrderRejection MayGoTo(IEventHost host, SideId side, int spot) => spot == 0 && !IsDecided ? OrderRejection.None : OrderRejection.NothingLeftThere;

    public Vector3? PlaceFor(IEventHost host, EventPost post) => IsDecided ? null : Parts[0].Place;

    public override void Tick(IEventHost host)
    {
        if (IsDecided || host.Tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        EventPost[] there = [.. host.PostsAt(0).Where(post => post.IsThere)];
        foreach (SideId side in host.Sides)
        {
            int workers = there.Count(post => post.Side == side);
            _worked[(int)side] += workers;
            while (_worked[(int)side] >= rules.CutSeconds && !IsDecided)
            {
                _worked[(int)side] -= rules.CutSeconds;
                Cut(host, side);
            }

            if (workers == 0)
            {
                LayDown(host, side);
            }
        }

        _quietFor = there.Length > 0 || Parts[0].Count == 0 ? 0 : _quietFor + 1;
        if (_quietFor >= rules.QuietSeconds && !IsDecided)
        {
            End(host, SeamPhase.Settled);
            host.PutDeposit(rules.Good, Parts[0].Place, rules.Yield);
        }
    }

    private void Cut(IEventHost host, SideId side)
    {
        Score(side, 1);
        Parts[0] = Parts[0] with { Count = Parts[0].Count + 1 };
        if (++_held[(int)side] >= rules.Heap)
        {
            LayDown(host, side);
        }

        if (Parts[0].Count >= _breaksAt)
        {
            End(host, SeamPhase.Dust);
        }
    }

    private void LayDown(IEventHost host, SideId side)
    {
        if (_held[(int)side] > 0)
        {
            float turn = (float)((((int)side * 1.1f) + (Of(side).Score * 0.03f)) % (2f * SimMath.Pi));
            host.Lay([new GoodAmount(rules.Good, Prize.Of(_held[(int)side], rules.PrizePerMille))], host.OpenPlaceNear(Parts[0].Place + (new Vector3((float)SimMath.Cos(turn), 0f, (float)SimMath.Sin(turn)) * HeapsAt)));
            _held[(int)side] = 0;
        }
    }

    private void End(IEventHost host, SeamPhase phase)
    {
        foreach (SideId side in host.Sides)
        {
            LayDown(host, side);
        }

        Begin(host, (int)phase);
        Parts[0] = Parts[0] with { State = (int)phase };
    }

    public override void Close(IEventHost host)
    {
        if (!IsDecided)
        {
            End(host, SeamPhase.Sank);
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
        walker.Walk(ref _breaksAt);
        walker.Walk(ref _quietFor);
        for (int i = 0; i < _worked.Length; i++)
        {
            walker.Walk(ref _worked[i]);
            walker.Walk(ref _held[i]);
        }
    }
}
