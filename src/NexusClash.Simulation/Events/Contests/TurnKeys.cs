using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Two locks, <paramref name="Apart"/> metres from each other inside a ring of white stones of <paramref name="StonesRadius"/> metres. Whoever has somebody at a lock may turn its key, and says with that whether it shares or
/// grabs; nobody sees which until the door is open. A key springs back after <paramref name="WindowSeconds"/>. When both are turned at once by Sides of two Teams the door opens: two that share get half of the crates each, one
/// that grabs gets all but <paramref name="LeftForOther"/>, and two that grab get <paramref name="BothGrab"/> each while the rest stays behind the door.
/// </summary>
/// <param name="Crates">What is in each crate; a vault with more crates begins again from the first.</param>
/// <param name="Count">How many crates there are the first time.</param>
/// <param name="MoreEachTime">How many more there are each time nobody opened it.</param>
public sealed record TurnKeys(float Apart, float StonesRadius, int WindowSeconds, GoodAmounts Crates, int Count, int MoreEachTime, int LeftForOther, int BothGrab) : ContestRules
{
    /// <summary>The two levers.</summary>
    public const int Share = 0;
    public const int Grab = 1;

    internal override IEnumerable<GoodAmount> Goods => Crates;

    internal override Contest Create() => new TurnKeysContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Crates = Prize.Of(Crates, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Events?.Open != null && Apart > 0f && StonesRadius > Apart * 0.5f && WindowSeconds >= 1 && Crates.Count > 0 && Count >= 2 && Count % 2 == 0 && MoreEachTime % 2 == 0 && LeftForOther >= 0 && LeftForOther < Count
        && BothGrab >= 0 && BothGrab * 2 <= Count, owner);
}

/// <summary>Whether the vault of a <see cref="TurnKeys"/> is open.</summary>
public enum VaultPhase
{
    Shut = 0,
    Open = 1,
}

/// <summary>Its parts are the two locks: state 1 while the key is turned, by the Side of the part.</summary>
internal sealed class TurnKeysContest(TurnKeys rules) : FieldContest, IHasSpots, ITakesChoices
{
    private const int Shut = (int)VaultPhase.Shut;
    private const int IsOpen = (int)VaultPhase.Open;
    private const int Turned = 1;

    private readonly List<long> _turnedAt = [];
    private readonly List<int> _levers = [];
    private int _count;

    public override bool IsDecided => Phase == IsOpen;

    public bool TakesFighters => true;

    public override void Open(IEventHost host)
    {
        Vector3 middle = host.Places[0];
        Vector3 aside = Vector3.Normalize((host.Sides.Select(host.HomeOf).FirstOrDefault(home => home != null) ?? (middle + Vector3.UnitX)) with { Y = middle.Y } - middle) * (rules.Apart * 0.5f);
        foreach (Vector3 lockAt in new[] { middle + aside, middle - aside })
        {
            Parts.Add(new FieldPart(host.OpenPlaceNear(lockAt)));
            _turnedAt.Add(0);
            _levers.Add(0);
        }

        _count = rules.Count + (host.TimesUnanswered * rules.MoreEachTime);
        host.PutRing(middle, rules.StonesRadius, isArena: false);
    }

    public OrderRejection MayGoTo(IEventHost host, SideId side, int spot) => spot >= 0 && spot < Parts.Count ? OrderRejection.None : OrderRejection.NothingLeftThere;

    public Vector3? PlaceFor(IEventHost host, EventPost post) => Phase == Shut ? Parts[post.Spot].Place : null;

    public OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point) =>
        choice is not (TurnKeys.Share or TurnKeys.Grab) ? OrderRejection.NotAChoiceThere : LockOf(host, side) < 0 ? OrderRejection.NobodyThere : OrderRejection.None;

    public void Choose(IEventHost host, SideId side, int choice, Vector3 point)
    {
        int at = LockOf(host, side);
        Parts[at] = Parts[at] with { State = Turned, Side = side };
        (_turnedAt[at], _levers[at]) = (host.Tick, choice);
        if (Parts.TrueForAll(part => part.State == Turned) && host.TeamOf(Parts[0].Side!.Value) != host.TeamOf(Parts[1].Side!.Value))
        {
            OpenDoor(host);
        }
    }

    /// <summary>The first lock at which somebody of <paramref name="side"/> stands and whose key no other Side holds; negative without one.</summary>
    private int LockOf(IEventHost host, SideId side)
    {
        for (int i = 0; i < Parts.Count; i++)
        {
            if ((Parts[i].Side is not SideId other || other == side) && host.PostsAt(i).Any(post => post.Side == side && post.IsThere))
            {
                return i;
            }
        }

        return -1;
    }

    public override void Tick(IEventHost host)
    {
        for (int i = 0; i < Parts.Count; i++)
        {
            if (Parts[i].State == Turned && host.Tick - _turnedAt[i] >= rules.WindowSeconds * TickRate.TicksPerSecond)
            {
                Parts[i] = Parts[i] with { State = 0, Side = null };
            }
        }
    }

    private void OpenDoor(IEventHost host)
    {
        Begin(host, IsOpen);
        bool[] grabs = [.. _levers.Select(lever => lever == TurnKeys.Grab)];
        int next = 0;
        for (int i = 0; i < Parts.Count; i++)
        {
            int crates = grabs[0] == grabs[1] ? (grabs[0] ? rules.BothGrab : _count / 2) : grabs[i] ? _count - rules.LeftForOther : rules.LeftForOther;
            for (int crate = 0; crate < crates; crate++, next++)
            {
                host.Lay([rules.Crates[next % rules.Crates.Count]], Parts[i].Place + new Vector3(crate * 0.7f, 0f, 0.7f));
            }

            SideId side = Parts[i].Side!.Value;
            Score(side, crates);
            Set(Of(side) with { Said = _levers[i] });
        }
    }

    /// <summary>Both did it together, whatever each took.</summary>
    public override ContestResult Result(IEventHost host) =>
        new([.. Phase == IsOpen ? Sides.OrderByDescending(side => side.Score).ThenBy(side => side.Side).Select(side => new ContestStanding(side.Side, side.Score, 1)) : []]);

    protected override void WalkMore(IStateWalker walker)
    {
        walker.Walk(ref _count);
        Match.WalkList<long>(walker, _turnedAt, at =>
        {
            walker.Walk(ref at);
            return at;
        });
        Match.WalkList<int>(walker, _levers, lever =>
        {
            walker.Walk(ref lever);
            return lever;
        });
    }
}
