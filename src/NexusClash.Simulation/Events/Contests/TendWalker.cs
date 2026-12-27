using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Something old that walks to whoever is kindest to it. Sides bring it any of the <paramref name="Gifts"/>, and <paramref name="ListenSeconds"/> into each Calm it sets out for the home of the one that brought most since it last
/// walked, and rests <paramref name="Near"/> metres before it. Wherever it rests, every Deposit of <paramref name="Grows"/> within <paramref name="Radius"/> gets back <paramref name="PerMille"/> of what it held at first, and there is
/// a new one if there was none. After <paramref name="Stops"/> it takes root, and leaves <paramref name="Grove"/> Deposits of it and one of <paramref name="Under"/>. It walks in Calms only. Nobody has to like it: whoever fells
/// it has the <paramref name="Felled"/> on the ground, and it never goes to somebody who struck it since it last walked.
/// </summary>
/// <param name="PerTrip">How much one brings at a time.</param>
public sealed record TendWalker(
    DefinitionId Walker, ValueList<DefinitionId> Gifts, int PerTrip, int ListenSeconds, int Stops, float Near, DefinitionId Grows, float Radius, int PerMille, DefinitionId Under, int Grove, GoodAmounts Felled) : ContestRules
{
    internal override IEnumerable<DefinitionId> Walkers => [Walker];

    internal override IEnumerable<GoodAmount> Goods => [.. Felled, new(Grows, 1), new(Under, 1)];

    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => Gifts.Any(goods.Contains);

    internal override Contest Create() => new TendWalkerContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Felled = Prize.Of(Felled, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode is { Events.Open: not null, Weather: not null } && Gifts.Count > 0 && PerTrip >= 1 && ListenSeconds >= 1 && Stops >= 1 && Near > 0f && Radius > 0f && PerMille is >= 1 and <= 1000 && Grove >= 0, owner);
}

/// <summary>What the walker does: the phase, and the state of its own part, which is the first. The others are what it likes.</summary>
public enum WalkerPhase
{
    Rests = 0,
    Walks = 1,
    Rooted = 2,
    Felled = 3,
}

/// <summary>A Side's score is all it brought, and what it said is what it brought since the last walk.</summary>
internal sealed class TendWalkerContest(TendWalker rules) : FieldContest, ITakesDeliveries
{
    /// <summary>How near its goal it is there, in metres.</summary>
    private const float Arrival = 2f;

    private EntityId _walker;
    private int _stops;
    private bool _hasWalked;

    /// <summary>The last Side that struck it since it last walked; neutral for nobody.</summary>
    private int _shunned = (int)SideId.Neutral;

    public override bool IsDecided => Phase >= (int)WalkerPhase.Rooted;

    /// <summary>Once somebody was kind to it, it goes on through the next Calms.</summary>
    public override bool GoesOn => !IsDecided && (Sides.Count > 0 || _stops > 0);

    public int PerTrip => rules.PerTrip;

    public override void Open(IEventHost host)
    {
        _walker = host.SendOut(rules.Walker, host.Places[0]);
        Parts.Add(new FieldPart(host.PlaceOf(_walker) ?? host.Places[0], Most: rules.Stops));
        Parts.AddRange(rules.Gifts.Select(gift => new FieldPart(host.Places[0], Good: gift)));
        Turn(host, WalkerPhase.Rests, rules.ListenSeconds);
    }

    private void Turn(IEventHost host, WalkerPhase phase, int seconds = 0)
    {
        Begin(host, (int)phase, seconds);
        Parts[0] = Parts[0] with { State = (int)phase };
    }

    public bool Wants(IEventHost host, DefinitionId good) => !IsDecided && rules.Gifts.Contains(good);

    /// <summary>It is a very big tree.</summary>
    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => Wants(host, good) ? int.MaxValue / 2 : 0;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        int at = Parts.FindIndex(part => part.Good == good);
        Parts[at] = Parts[at] with { Count = Parts[at].Count + amount };
        Set(Of(side) with { Score = Of(side).Score + amount, Said = SimMath.Max(0, Of(side).Said) + amount });
    }

    public override void Tick(IEventHost host)
    {
        if (IsDecided)
        {
            return;
        }

        SideId? foe = host.AttackerOf(_walker) is EntityId by ? host.SideOf(by) : null;
        if (host.PlaceOf(_walker) is not Vector3 place)
        {
            host.Lay(rules.Felled, Parts[0].Place);
            Parts[0] = Parts[0] with { Side = foe };
            Turn(host, WalkerPhase.Felled);
            return;
        }

        _shunned = foe is SideId feared ? (int)feared : _shunned;
        Parts[0] = Parts[0] with { Place = place };
        bool isCalm = host.Sky is null or WeatherPhase.Calm;
        if (Phase == (int)WalkerPhase.Walks)
        {
            if (!isCalm || UnitMover.FlatDistance(place, Way[^1]) <= Arrival)
            {
                Rest(host, place);
            }
        }
        else if (!isCalm)
        {
            // It listens anew in the next Calm.
            _hasWalked = false;
            Begin(host, (int)WalkerPhase.Rests, rules.ListenSeconds);
        }
        else if (!_hasWalked && IsPhaseOver(host))
        {
            SetOut(host, place);
        }
    }

    private void SetOut(IEventHost host, Vector3 place)
    {
        _hasWalked = true;
        FieldSide best = Sides.Where(side => side.Said > 0 && (int)side.Side != _shunned && !host.IsOut(side.Side)).OrderByDescending(side => side.Said).ThenBy(side => side.Side).FirstOrDefault();
        if (best.Said <= 0 || host.HomeOf(best.Side) is not Vector3 home)
        {
            // Nobody called it. It stays, and that is a rest too, once anybody ever did.
            Begin(host, (int)WalkerPhase.Rests);
            if (Sides.Count > 0)
            {
                Rest(host, place);
            }

            return;
        }

        foreach (FieldSide side in Sides.ToArray())
        {
            Set(side with { Said = 0 });
        }

        _shunned = (int)SideId.Neutral;
        Vector3 away = place - home;
        float far = SimMath.Max(0.1f, UnitMover.FlatDistance(place, home));
        Vector3 goal = far <= rules.Near ? place : host.OpenPlaceNear(home + (away * (rules.Near / far)));
        Way.Clear();
        Way.AddRange([place, goal]);
        host.Direct(_walker, NeutralGoal.WalkRoute([goal], loops: false));
        Parts[0] = Parts[0] with { Side = best.Side };
        Turn(host, WalkerPhase.Walks);
    }

    private void Rest(IEventHost host, Vector3 place)
    {
        host.Direct(_walker, NeutralGoal.Stand(place));
        Way.Clear();
        _stops++;
        if (host.RefillDeposits(rules.Grows, place, rules.Radius, rules.PerMille) == 0)
        {
            host.PutDeposit(rules.Grows, place);
        }

        Parts[0] = Parts[0] with { Count = _stops };
        if (_stops < rules.Stops)
        {
            Turn(host, WalkerPhase.Rests);
            return;
        }

        TakeRoot(host, place);
    }

    private void TakeRoot(IEventHost host, Vector3 place)
    {
        for (int i = 0; i < rules.Grove; i++)
        {
            host.PutDeposit(rules.Grows, place);
        }

        host.PutDeposit(rules.Under, place);
        Turn(host, WalkerPhase.Rooted);
    }

    /// <summary>Nobody was kind to it: it takes root where it stands, for anybody.</summary>
    public override void Close(IEventHost host)
    {
        if (!IsDecided && !GoesOn)
        {
            TakeRoot(host, Parts[0].Place);
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
        walker.Walk(ref _walker);
        walker.Walk(ref _stops);
        walker.Walk(ref _hasWalked);
        walker.Walk(ref _shunned);
    }
}
