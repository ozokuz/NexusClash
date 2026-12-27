using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Something under the ground that likes traffic. <paramref name="WarnSeconds"/> after the Call, and every <paramref name="EverySeconds"/> from then on, it comes up under the road that most Carts drive on and eats
/// <paramref name="Cells"/> cells of it, with every Cart there. After <paramref name="MostMeals"/> it is full and leaves. <paramref name="Drums"/> war drums drive it away: at each stand <paramref name="Crew"/> people of one
/// Team, for <paramref name="BeatSeconds"/> all at once, and of two Teams at least. Whoever has the drummers gets <paramref name="DrumRenown"/>, and the last hole has <paramref name="OreCount"/> Deposits of <paramref name="Ore"/>.
/// </summary>
/// <param name="DrumsApart">How far from one another drums stand where the Map has too few places, in metres.</param>
/// <param name="UpSeconds">For how long it is to be seen after a meal, in seconds.</param>
public sealed record EatRoads(int WarnSeconds, int EverySeconds, int Cells, int MostMeals, int Drums, float DrumsApart, int Crew, int BeatSeconds, int DrumRenown, DefinitionId Ore, int OreCount, int UpSeconds) : ContestRules
{
    internal override IEnumerable<GoodAmount> Goods => [new(Ore, 1)];

    internal override bool CanOpen(IEventHost host) => host.BusiestRoad(1).Count > 0;

    public override bool AsksForHelp => true;

    internal override Contest Create() => new EatRoadsContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { DrumRenown = Prize.Of(DrumRenown, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode is { Events.Open: not null, Roads: not null, Carts: not null } && WarnSeconds >= 1 && EverySeconds >= 1 && Cells >= 1 && MostMeals >= 1 && Drums >= 2 && DrumsApart > 0f && Crew >= 1 && BeatSeconds >= 1 && DrumRenown >= 0 && OreCount >= 0 && UpSeconds >= 0, owner);
}

/// <summary>What the creature of an <see cref="EatRoads"/> does.</summary>
public enum EaterPhase
{
    /// <summary>It still can be driven out.</summary>
    Creeps = 0,

    DrivenOut = 1,

    /// <summary>It ate enough and left.</summary>
    Full = 2,
}

/// <summary>What is to be seen of it where it comes up: the state of the first part.</summary>
public enum HoleState
{
    Below = 0,
    Up = 1,
    Left = 2,
}

/// <summary>Its first part is the hole, the others are the drums: of each, who beats it and with how many. The way shows which road it goes for.</summary>
internal sealed class EatRoadsContest(EatRoads rules) : FieldContest, IHasSpots, IAsksForHelp
{
    private const int Creeps = (int)EaterPhase.Creeps;
    private const int DrivenOut = (int)EaterPhase.DrivenOut;
    private const int Full = (int)EaterPhase.Full;

    /// <summary>The states of the hole.</summary>
    private const int Below = (int)HoleState.Below;
    private const int Up = (int)HoleState.Up;
    private const int Left = (int)HoleState.Left;

    private const int Beats = 1;

    /// <summary>How often it looks for the busiest road, in seconds: a look costs time, and it is no tuning.</summary>
    private const int LookSeconds = 5;

    private int _meals;
    private int _beaten;
    private long _upUntil;

    public override bool IsDecided => Phase != Creeps;

    public bool NeedsHelp => Phase == Creeps;

    public bool TakesFighters => true;

    public override void Open(IEventHost host)
    {
        Begin(host, Creeps, rules.WarnSeconds);
        Parts.Add(new FieldPart(host.Places[0]));
        for (int i = 0; i < rules.Drums; i++)
        {
            Vector3 place = host.Places[i % host.Places.Count];
            float turn = (i - (i % host.Places.Count)) * 2.1f;
            Vector3 spot = i < host.Places.Count ? place : place + (SimMath.Direction(turn) * rules.DrumsApart);
            Parts.Add(new FieldPart(host.OpenPlaceNear(spot), Most: rules.Crew));
        }

        Look(host);
    }

    public OrderRejection MayGoTo(IEventHost host, SideId side, int spot) => spot >= 1 && spot < Parts.Count ? OrderRejection.None : OrderRejection.NothingLeftThere;

    public Vector3? PlaceFor(IEventHost host, EventPost post) => Phase == Creeps ? Parts[post.Spot].Place : null;

    public override void Tick(IEventHost host)
    {
        if (Phase != Creeps || host.Tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        if (Parts[0].State == Up && host.Tick >= _upUntil)
        {
            Parts[0] = Parts[0] with { State = Below };
        }

        if (IsPhaseOver(host))
        {
            Eat(host);
        }
        else if (host.Tick % (LookSeconds * TickRate.TicksPerSecond) == 0)
        {
            Look(host);
        }

        _beaten = AreAllBeaten(host) ? _beaten + 1 : 0;
        if (_beaten >= rules.BeatSeconds)
        {
            DriveOut(host);
        }
    }

    private void Look(IEventHost host)
    {
        IReadOnlyList<Vector3> road = host.BusiestRoad(rules.Cells);
        if (road.Count > 0)
        {
            Way.Clear();
            Way.AddRange(road);
            Parts[0] = Parts[0].State == Below ? Parts[0] with { Place = road[road.Count / 2] } : Parts[0];
        }
    }

    private void Eat(IEventHost host)
    {
        Look(host);
        int carts = Way.Count == 0 ? 0 : host.EatRoad(Way);
        Parts[0] = Parts[0] with { Place = Way.Count > 0 ? Way[Way.Count / 2] : Parts[0].Place, State = Up, Count = Parts[0].Count + carts };
        _upUntil = host.Tick + (rules.UpSeconds * TickRate.TicksPerSecond);
        _meals++;
        Begin(host, _meals >= rules.MostMeals ? Full : Creeps, rules.EverySeconds);
        Way.Clear();
    }

    private bool AreAllBeaten(IEventHost host)
    {
        HashSet<TeamId> teams = [];
        bool all = true;
        for (int drum = 1; drum < Parts.Count; drum++)
        {
            EventPost[] there = [.. host.PostsAt(drum).Where(post => post.IsThere)];
            foreach (SideId side in there.Select(post => post.Side).Distinct())
            {
                Score(side, 1);
            }

            IGrouping<TeamId, EventPost>? crew = there.GroupBy(post => host.TeamOf(post.Side)).OrderByDescending(team => team.Count()).FirstOrDefault();
            int count = crew?.Count() ?? 0;
            Parts[drum] = Parts[drum] with { Count = SimMath.Min(count, rules.Crew), State = count >= rules.Crew ? Beats : 0, Side = crew?.GroupBy(post => post.Side).OrderByDescending(side => side.Count()).First().Key };
            all &= count >= rules.Crew;
            if (crew != null)
            {
                teams.Add(crew.Key);
            }
        }

        return all && teams.Count >= 2;
    }

    private void DriveOut(IEventHost host)
    {
        Begin(host, DrivenOut);
        foreach (FieldPart drum in Parts.Skip(1).ToArray())
        {
            Honour(host, drum.Side!.Value, rules.DrumRenown);
        }

        for (int i = 0; i < rules.OreCount; i++)
        {
            host.PutDeposit(rules.Ore, Parts[0].Place);
        }

        Parts[0] = Parts[0] with { State = Left };
    }

    protected override void WalkMore(IStateWalker walker)
    {
        walker.Walk(ref _meals);
        walker.Walk(ref _beaten);
        walker.Walk(ref _upUntil);
    }
}
