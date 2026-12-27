using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Hold a place: <paramref name="Walker"/> goes from place to place of the event and plants a stake at each, the first after <paramref name="LeadSeconds"/>, and waits <paramref name="WaitSeconds"/> before she goes on.
/// Whoever has a Worker there as she plants it holds the stake for as long as that one stays. A place later on her way is worth more: <paramref name="Claims"/> has the Claims of each.
/// With no last place that is fair for everyone every stake is worth the same. It is over when she has waited at the last. One that finds no way for <paramref name="LongestLegSeconds"/> plants the next from where she is.
/// </summary>
public sealed record PlantStakes(ValueList<int> Claims, int LeadSeconds, int WaitSeconds, int LongestLegSeconds, DefinitionId Walker) : ContestRules
{
    internal override IEnumerable<DefinitionId> Walkers => [Walker];

    internal override Contest Create() => new PlantStakesContest(this);

    internal override bool Suits(EconomyRecord economy) => economy.Land != null;

    internal override void RequireSane(string owner, MatchModeRecord mode) =>
        Require(mode.Economy?.Land != null && Claims.Count > 0 && Claims.All(each => each >= 1) && LeadSeconds >= 0 && WaitSeconds >= 0 && LongestLegSeconds >= 1, owner);
}

/// <summary>A stake as everybody sees it.</summary>
/// <param name="Holders">The Sides that hold it, each once.</param>
public sealed record EventStakeView(int Claims, bool IsPlanted, ValueList<SideId> Holders);

/// <summary>How a <see cref="PlantStakes"/> stands, stake by stake as she comes to them.</summary>
public sealed record PlantStakesView(ValueList<EventStakeView> Stakes) : ContestView
{
    internal static PlantStakesView Walk(IStateWalker walker, PlantStakesView? view) => new(walker.WalkAll(view?.Stakes, stake =>
    {
        int claims = stake?.Claims ?? 0;
        bool isPlanted = stake?.IsPlanted ?? false;
        walker.Walk(ref claims);
        walker.Walk(ref isPlanted);
        return new EventStakeView(claims, isPlanted, walker.WalkAll(stake?.Holders, side =>
        {
            walker.Walk(ref side);
            return side;
        }));
    }));
}

/// <summary>Plays a <see cref="PlantStakes"/>.</summary>
internal sealed class PlantStakesContest(PlantStakes rules) : Contest, IHasSpots
{
    private const float ArrivalReach = 2.5f;

    /// <summary>For each stake that is planted, the Workers that hold it.</summary>
    private readonly List<List<EntityId>> _planted = [];
    private EntityId _surveyor;
    private int _places;
    private bool _isEqual;

    /// <summary>When she goes on, or when she plants the first; and by when she plants wherever she is.</summary>
    private long _until;
    private bool _isWalking;

    public override bool IsDecided => _planted.Count == _places && _isWalking;

    public override void Open(IEventHost host)
    {
        _places = host.Places.Count;
        _isEqual = !host.EndsFair;
        _surveyor = host.SendOut(rules.Walker, host.Places[0]);
        _until = host.Tick + (rules.LeadSeconds * TickRate.TicksPerSecond);
    }

    public override void Tick(IEventHost host)
    {
        for (int i = 0; i < _planted.Count; i++)
        {
            IReadOnlyList<EventPost> posts = host.PostsAt(i);
            _planted[i].RemoveAll(unit => !posts.Any(post => post.Unit == unit));
        }

        if (_planted.Count == _places)
        {
            _isWalking |= host.Tick >= _until;
            return;
        }

        Vector3 next = host.Places[_planted.Count];
        if (_planted.Count == 0)
        {
            if (host.Tick >= _until)
            {
                Plant(host);
            }
        }
        else if (_isWalking)
        {
            if (host.Tick >= _until || (host.PlaceOf(_surveyor) is Vector3 at && Movement.UnitMover.FlatDistance(at, next) <= ArrivalReach))
            {
                Plant(host);
            }
        }
        else if (host.Tick >= _until)
        {
            _isWalking = true;
            _until = host.Tick + (rules.LongestLegSeconds * TickRate.TicksPerSecond);
            host.Direct(_surveyor, NeutralGoal.Stand(next));
        }
    }

    private void Plant(IEventHost host)
    {
        _planted.Add([.. host.PostsAt(_planted.Count).Where(post => post.IsThere).Select(post => post.Unit)]);
        _isWalking = false;
        _until = host.Tick + (rules.WaitSeconds * TickRate.TicksPerSecond);
    }

    public OrderRejection MayGoTo(IEventHost host, SideId side, int spot) =>
        spot < 0 || spot >= _places ? OrderRejection.InvalidOrder : spot < _planted.Count ? OrderRejection.TooLateThere : OrderRejection.None;

    /// <summary>One that comes too late for its stake has nothing to do there.</summary>
    public Vector3? PlaceFor(IEventHost host, EventPost post) => post.Spot < _planted.Count && !_planted[post.Spot].Contains(post.Unit) ? null : host.Places[post.Spot];

    public override ContestResult Result(IEventHost host)
    {
        Dictionary<SideId, int> scores = [];
        List<HeldStake> stakes = [];
        for (int i = 0; i < _places; i++)
        {
            ValueList<SideId> holders = HoldersOf(host, i);
            stakes.Add(new HeldStake(holders, ClaimsOf(i)));
            foreach (SideId side in holders)
            {
                scores[side] = scores.GetValueOrDefault(side) + 1;
            }
        }

        return new ContestResult(ContestResult.Rank(host, scores)) { Stakes = stakes };
    }

    /// <summary>Everybody sees all of it.</summary>
    public override ContestView View(IEventHost host, SideId? seat) =>
        new PlantStakesView([.. Enumerable.Range(0, _places).Select(i => new EventStakeView(ClaimsOf(i), i < _planted.Count, HoldersOf(host, i)))]);

    public override void Walk(IStateWalker walker)
    {
        walker.Walk(ref _surveyor);
        walker.Walk(ref _places);
        walker.Walk(ref _isEqual);
        walker.Walk(ref _until);
        walker.Walk(ref _isWalking);
        Match.WalkList<List<EntityId>>(walker, _planted, holders =>
        {
            holders ??= [];
            Match.WalkList<EntityId>(walker, holders, unit =>
            {
                walker.Walk(ref unit);
                return unit;
            });
            return holders;
        });
    }

    /// <summary>With fewer places than there are numbers, it is the last numbers that count.</summary>
    private int ClaimsOf(int stake)
    {
        int[] claims = [.. Enumerable.Range(0, _places).Select(i => rules.Claims[SimMath.Max(0, rules.Claims.Count - _places + i)])];
        return _isEqual ? (claims.Sum() + _places - 1) / _places : claims[stake];
    }

    private ValueList<SideId> HoldersOf(IEventHost host, int stake) => stake >= _planted.Count ? []
        : [.. host.PostsAt(stake).Where(post => _planted[stake].Contains(post.Unit)).Select(post => post.Side).Distinct().Order()];
}
