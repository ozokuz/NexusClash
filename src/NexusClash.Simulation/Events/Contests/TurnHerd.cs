using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// A herd of <paramref name="Count"/> neutral <paramref name="Beast"/> that comes in at the edge and eats: the field or the Deposit of <paramref name="Food"/> nearest to it is bare after <paramref name="EatSeconds"/>, and it goes on
/// to the next, until it had <paramref name="SharePerMille"/> of all there were at the Call. Nothing grows on a bare field for <paramref name="BareSeconds"/>, which rests it: a tired one gives everything again afterwards.
/// A line of <paramref name="Line"/> Workers of one Side at the herd turns it: that Side says where to, up to <paramref name="DriveMetres"/> away, once every <paramref name="DriveSeconds"/>. A herd that ate in the colony of a Side,
/// within <paramref name="HomeRadius"/> of its HQ, is caught there once that Side's line stands behind it for <paramref name="CatchSeconds"/>, which leaves the <paramref name="Catch"/>. A beast that is killed leaves <paramref name="Carcass"/>.
/// </summary>
public sealed record TurnHerd(
    DefinitionId Beast, int Count, DefinitionId Food, int EatSeconds, int SharePerMille, int BareSeconds, int Line, float DriveMetres, int DriveSeconds, float HomeRadius, int CatchSeconds, GoodAmounts Catch, GoodAmounts Carcass) : ContestRules
{
    /// <summary>The answer that sends it to a place.</summary>
    public const int Drive = 0;

    /// <summary>The only spot: the herd itself.</summary>
    public const int Herd = 0;

    internal override IEnumerable<DefinitionId> Walkers => [Beast];

    internal override IEnumerable<GoodAmount> Goods => [.. Catch, .. Carcass];

    internal override bool CanOpen(IEventHost host) => host.FieldsThatGrow.Count + host.DepositsOf(Food).Count > 0;

    internal override Contest Create() => new TurnHerdContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Catch = Prize.Of(Catch, perMille), Carcass = Prize.Of(Carcass, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Events?.Open != null && Count >= 1 && EatSeconds >= 1 && SharePerMille is >= 1 and <= 1000 && BareSeconds >= 1 && Line >= 1 && DriveMetres > 0f && DriveSeconds >= 1 && HomeRadius > 0f && CatchSeconds >= 1, owner);
}

/// <summary>What the herd does: the phase, and the state of its own part, which is the first. The others are what it ate bare.</summary>
public enum HerdPhase
{
    Roams = 0,
    Eats = 1,
    Runs = 2,
    Caught = 3,
    Gone = 4,
}

/// <summary>The herd as it goes from one field to the next, and the Workers who stand in line to turn or catch it.</summary>
internal sealed class TurnHerdContest(TurnHerd rules) : FieldContest, IHasSpots, ITakesChoices
{
    private const float Arrival = 2.5f;

    /// <summary>How long it runs at most when it can't get to where it is driven, in seconds.</summary>
    private const int RunSeconds = 40;

    /// <summary>How far the beasts of the herd stand from its middle, in metres.</summary>
    private const float Spread = 1.4f;

    private readonly List<EntityId> _beasts = [];

    /// <summary>The field or Deposit it goes for.</summary>
    private EntityId _meal;
    private long _drivenAt;
    private int _heldFor;

    /// <summary>True as long as it stands where it ate last.</summary>
    private bool _isFed;

    public override bool IsDecided => Phase >= (int)HerdPhase.Caught;

    public override void Open(IEventHost host)
    {
        Vector3 edge = host.WayAcross(host.Places[0])[0];
        for (int i = 0; i < rules.Count; i++)
        {
            _beasts.Add(host.SendOut(rules.Beast, edge + OffsetOf(i)));
        }

        int all = host.FieldsThatGrow.Count + host.DepositsOf(rules.Food).Count;
        Parts.Add(new FieldPart(host.PlaceOf(_beasts[0]) ?? edge, Most: SimMath.Max(1, all * rules.SharePerMille / 1000)));
        _drivenAt = -rules.DriveSeconds * (long)TickRate.TicksPerSecond;
        SeekFood(host);
    }

    private static Vector3 OffsetOf(int number)
    {
        float turn = number * 2.4f;
        return number == 0 ? default : new Vector3((float)SimMath.Cos(turn), 0f, (float)SimMath.Sin(turn)) * Spread;
    }

    private void Turn(IEventHost host, HerdPhase phase, int seconds = 0)
    {
        Begin(host, (int)phase, seconds);
        Parts[0] = Parts[0] with { State = (int)phase };
    }

    private void Send(IEventHost host, Vector3 to)
    {
        Way.Clear();
        Way.AddRange([Parts[0].Place, to]);
        for (int i = 0; i < _beasts.Count; i++)
        {
            host.Direct(_beasts[i], NeutralGoal.WalkRoute([host.OpenPlaceNear(to + OffsetOf(i))], loops: false));
        }
    }

    private void SeekFood(IEventHost host)
    {
        (EntityId meal, Vector3 at)[] food = [.. host.FieldsThatGrow.Select(field => (field.Building, field.Place)), .. host.DepositsOf(rules.Food)];
        if (food.Length == 0 || Parts[0].Count >= Parts[0].Most)
        {
            Turn(host, HerdPhase.Gone);
            return;
        }

        (_meal, Vector3 place) = food.OrderBy(each => UnitMover.FlatDistance(each.at, Parts[0].Place)).ThenBy(each => each.meal).First();
        _isFed = false;
        Turn(host, HerdPhase.Roams);
        Send(host, host.OpenPlaceNear(place));
    }

    public override void Tick(IEventHost host)
    {
        if (IsDecided)
        {
            return;
        }

        CountHerd(host);
        if (_beasts.Count == 0)
        {
            Turn(host, HerdPhase.Gone);
            return;
        }

        bool isThere = Way.Count > 0 && UnitMover.FlatDistance(Parts[0].Place, Way[^1]) <= Arrival;
        switch ((HerdPhase)Phase)
        {
            case HerdPhase.Roams when isThere:
                Turn(host, HerdPhase.Eats, rules.EatSeconds);
                break;
            case HerdPhase.Eats when IsPhaseOver(host) && !_isFed:
                Eat(host);
                break;
            case HerdPhase.Eats when IsPhaseOver(host):
            case HerdPhase.Runs when isThere || IsPhaseOver(host):
                SeekFood(host);
                break;
        }

        if (host.Tick % TickRate.TicksPerSecond == 0 && !IsDecided)
        {
            LookBehind(host);
        }
    }

    private void CountHerd(IEventHost host)
    {
        for (int i = _beasts.Count - 1; i >= 0; i--)
        {
            if (host.PlaceOf(_beasts[i]) == null)
            {
                host.Lay(rules.Carcass, Parts[0].Place + OffsetOf(i));
                _beasts.RemoveAt(i);
            }
        }

        if (_beasts.Count > 0)
        {
            Parts[0] = Parts[0] with { Place = host.PlaceOf(_beasts[0])!.Value };
        }
    }

    /// <summary>It stays a while where it ate: long enough for somebody to close in on it.</summary>
    private void Eat(IEventHost host)
    {
        if (host.FieldsThatGrow.Any(field => field.Building == _meal))
        {
            host.SpoilField(_meal, rules.BareSeconds);
        }
        else
        {
            host.StripDeposit(_meal);
        }

        _isFed = true;
        Parts.Add(new FieldPart(Way[^1], State: (int)HerdPhase.Eats));
        Parts[0] = Parts[0] with { Count = Parts[0].Count + 1 };
        Begin(host, (int)HerdPhase.Eats, rules.EatSeconds);
    }

    private void LookBehind(IEventHost host)
    {
        SideId? catcher = _isFed && Phase == (int)HerdPhase.Eats ? host.Sides.Where(side => HasLine(host, side) && host.HomeOf(side) is Vector3 home && UnitMover.FlatDistance(home, Parts[0].Place) <= rules.HomeRadius).Cast<SideId?>().FirstOrDefault() : null;
        _heldFor = catcher == null ? 0 : _heldFor + 1;
        if (catcher is SideId side && _heldFor >= rules.CatchSeconds)
        {
            Score(side, 1);
            Parts[0] = Parts[0] with { Side = side };
            host.Lay(rules.Catch, Parts[0].Place);
            Turn(host, HerdPhase.Caught);
        }
    }

    private bool HasLine(IEventHost host, SideId side) => host.PostsAt(TurnHerd.Herd).Count(post => post.IsThere && post.Side == side) >= rules.Line;

    public OrderRejection MayGoTo(IEventHost host, SideId side, int spot) => spot == TurnHerd.Herd && !IsDecided ? OrderRejection.None : OrderRejection.NothingLeftThere;

    public Vector3? PlaceFor(IEventHost host, EventPost post) => IsDecided ? null : Parts[0].Place;

    public OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point) =>
        choice != TurnHerd.Drive || IsDecided || host.Tick < _drivenAt + (rules.DriveSeconds * TickRate.TicksPerSecond) ? OrderRejection.NotAChoiceThere
        : !HasLine(host, side) ? OrderRejection.NotYoursToSay
        : !host.IsOnMap(point) ? OrderRejection.DestinationUnreachable
        : OrderRejection.None;

    public void Choose(IEventHost host, SideId side, int choice, Vector3 point)
    {
        Vector3 from = Parts[0].Place;
        float far = UnitMover.FlatDistance(from, point);
        Vector3 to = far <= rules.DriveMetres ? point : from + ((point - from) * (rules.DriveMetres / far));
        _drivenAt = host.Tick;
        _isFed = false;
        Score(side, 1);
        Parts[0] = Parts[0] with { Side = side };
        Turn(host, HerdPhase.Runs, RunSeconds);
        Send(host, host.OpenPlaceNear(host.OnGround(to)));
    }

    protected override void WalkMore(IStateWalker walker)
    {
        WalkIds(walker, _beasts);
        walker.Walk(ref _meal);
        walker.Walk(ref _drivenAt);
        walker.Walk(ref _heldFor);
        walker.Walk(ref _isFed);
    }
}
