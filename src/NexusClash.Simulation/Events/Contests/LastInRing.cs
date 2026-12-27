using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// An arena of <paramref name="Radius"/> metres for Heroes only, open for <paramref name="RingSeconds"/>. Those in it fight only each other. One at the end of its health is thrown out alive, and uses no abilities for
/// <paramref name="SilentSeconds"/>. Whoever rings the bell or walks out is out as well. When Heroes of two Teams were in it, only one Team is left and at least <paramref name="LeastSeconds"/> have passed, it is over, else when
/// its time is up. The Team that is alone in it then has won: <paramref name="WinRenown"/> for each of its Sides in there. Every other Side that didn't leave gets <paramref name="StayRenown"/>. Both are worth as much more each time
/// nobody came.
/// </summary>
/// <param name="GraceSeconds">For how long one may be out of the ring before it has left it, in seconds: somebody may push it.</param>
/// <param name="ThrownBy">How far outside one lands that is thrown out, in metres.</param>
public sealed record LastInRing(float Radius, int RingSeconds, int LeastSeconds, int WinRenown, int StayRenown, int SilentSeconds, int GraceSeconds, float ThrownBy) : ContestRules
{
    /// <summary>The one thing to say here.</summary>
    public const int RingBell = 0;

    internal override Contest Create() => new LastInRingContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { WinRenown = Prize.Of(WinRenown, perMille), StayRenown = Prize.Of(StayRenown, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode is { Events.Open: not null, IsCombatOff: false } && Radius > 0f && RingSeconds >= 1 && LeastSeconds >= 0 && LeastSeconds < RingSeconds && WinRenown >= 0 && StayRenown >= 0 && SilentSeconds >= 0 && GraceSeconds >= 0 && ThrownBy > 0f, owner);
}

/// <summary>How far a <see cref="LastInRing"/> is.</summary>
public enum RingPhase
{
    On = 0,
    Over = 1,
}

/// <summary>What has become of the Hero of a Side in a <see cref="LastInRing"/>: what that Side said, in the view.</summary>
public enum HeroInRing
{
    Fights = 1,
    Beaten = 2,
    Left = 3,
}

/// <summary>Its one part is the ring: how many Heroes are in it, and whose alone it is. What a Side said tells how it stands.</summary>
internal sealed class LastInRingContest(LastInRing rules) : FieldContest, ITakesChoices
{
    private const int IsOn = (int)RingPhase.On;
    private const int IsOver = (int)RingPhase.Over;

    /// <summary>What has become of a Side: its Hero is in the ring, was beaten, or left.</summary>
    private const int Fights = (int)HeroInRing.Fights;
    private const int Beaten = (int)HeroInRing.Beaten;
    private const int Left = (int)HeroInRing.Left;

    private readonly List<EntityId> _heroes = [];
    private readonly List<SideId> _owners = [];

    /// <summary>When each was in the ring last.</summary>
    private readonly List<long> _seenAt = [];
    private readonly List<EntityId> _out = [];
    private long _openedAt;

    public override bool IsDecided => Phase == IsOver;

    public override void Open(IEventHost host)
    {
        Begin(host, IsOn, rules.RingSeconds);
        _openedAt = host.Tick;
        Parts.Add(new FieldPart(host.Places[0]));
        host.PutRing(host.Places[0], rules.Radius, isArena: true);
    }

    public override void Tick(IEventHost host)
    {
        if (Phase != IsOn)
        {
            return;
        }

        foreach (PersonNear person in host.PeopleNear(Parts[0].Place, rules.Radius).Where(person => person.IsHero && !_out.Contains(person.Unit)))
        {
            int index = _heroes.IndexOf(person.Unit);
            if (index < 0)
            {
                index = _heroes.Count;
                _heroes.Add(person.Unit);
                _owners.Add(person.Side);
                _seenAt.Add(host.Tick);
                Set(Of(person.Side) with { Score = 1, Said = Fights });
            }

            _seenAt[index] = host.Tick;
        }

        foreach (EntityId beaten in host.TakeBeaten())
        {
            Remove(host, _heroes.IndexOf(beaten), Beaten);
        }

        for (int i = _heroes.Count - 1; i >= 0; i--)
        {
            if (host.SideOf(_heroes[i]) != _owners[i] || host.Tick - _seenAt[i] > rules.GraceSeconds * TickRate.TicksPerSecond)
            {
                Remove(host, i, Left);
            }
        }

        TeamId[] teams = [.. _owners.Select(host.TeamOf).Distinct()];
        Parts[0] = Parts[0] with { Count = _heroes.Count, Side = teams.Length == 1 ? _owners[0] : null };
        bool isWon = teams.Length <= 1 && Sides.Select(side => host.TeamOf(side.Side)).Distinct().Count() > 1 && host.Tick - _openedAt >= rules.LeastSeconds * TickRate.TicksPerSecond;
        if (isWon || IsPhaseOver(host))
        {
            Finish(host, teams.Length == 1);
        }
    }

    /// <summary>The Hero at <paramref name="index"/> is out of it, for good.</summary>
    private void Remove(IEventHost host, int index, int why)
    {
        if (index < 0)
        {
            return;
        }

        (EntityId hero, SideId owner) = (_heroes[index], _owners[index]);
        _heroes.RemoveAt(index);
        _owners.RemoveAt(index);
        _seenAt.RemoveAt(index);
        _out.Add(hero);
        host.ThrowOut(hero, Parts[0].Place, rules.Radius + rules.ThrownBy, why == Beaten ? rules.SilentSeconds : 0);
        if (!_owners.Contains(owner))
        {
            Set(Of(owner) with { Said = why });
        }
    }

    private void Finish(IEventHost host, bool isWon)
    {
        Begin(host, IsOver);
        int times = 1 + host.TimesUnanswered;
        foreach (FieldSide side in Sides.ToArray())
        {
            bool wins = isWon && side.Said == Fights;
            Set(side with { Score = wins ? 2 : 1 });
            Honour(host, side.Side, times * (wins ? rules.WinRenown : side.Said == Left ? 0 : rules.StayRenown));
        }
    }

    public OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point) =>
        choice != LastInRing.RingBell ? OrderRejection.NotAChoiceThere : _owners.Contains(side) ? OrderRejection.None : OrderRejection.NobodyThere;

    public void Choose(IEventHost host, SideId side, int choice, Vector3 point)
    {
        for (int i = _heroes.Count - 1; i >= 0; i--)
        {
            if (_owners[i] == side)
            {
                Remove(host, i, Left);
            }
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
        WalkIds(walker, _heroes);
        WalkIds(walker, _out);
        Match.WalkList<SideId>(walker, _owners, owner =>
        {
            int side = (int)owner;
            walker.Walk(ref side);
            return (SideId)side;
        });
        Match.WalkList<long>(walker, _seenAt, at =>
        {
            walker.Walk(ref at);
            return at;
        });
        walker.Walk(ref _openedAt);
    }
}
