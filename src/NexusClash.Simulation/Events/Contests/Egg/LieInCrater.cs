using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests.Egg;

/// <summary>
/// The Egg lies in its crater. The Side with <paramref name="Crew"/> people at the ropes, and more there than any other, pulls it home, as slowly as it is, where everybody can see it. In place of that it can sell it to the Traders
/// for <paramref name="Payment"/>, which lies in the crater then. Nobody has to do either.
/// </summary>
/// <param name="RopeReach">How near the Egg one pulls, in metres.</param>
/// <param name="HomeReach">How near the HQ it is home, in metres.</param>
public sealed record LieInCrater(int Crew, float RopeReach, float HomeReach, GoodAmount Payment) : ContestRules
{
    /// <summary>The one spot there is.</summary>
    public const int Ropes = 0;

    /// <summary>The one answer there is.</summary>
    public const int Sell = 0;

    internal override IEnumerable<GoodAmount> Goods => [Payment];

    internal override Contest Create() => new LieInCraterContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Payment = Prize.Of(Payment, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null && Crew >= 1 && RopeReach > 0f && HomeReach > 0f && Payment.Amount >= 1, owner);
}

/// <summary>What became of the Egg: the phase, and the state of its own part, which is the only one. Its count is how many pull.</summary>
public enum EggPhase
{
    Lies = 0,
    Moves = 1,
    Home = 2,
    Sold = 3,

    /// <summary>Nobody pulls any more and its time is up: it hatches where it lies.</summary>
    LeftAlone = 4,
}

/// <summary>The Egg and the ropes round it. A Side's score is 1 for whoever took it.</summary>
internal sealed class LieInCraterContest(LieInCrater rules) : FieldContest, IHasSpots, ITakesChoices
{
    /// <summary>The event closed while it was on its way: it goes on for as long as somebody pulls.</summary>
    private bool _isLate;

    public bool TakesFighters => true;

    public override bool IsDecided => Phase >= (int)EggPhase.Home;

    /// <summary>Once it is on its way it goes on, whatever the hour.</summary>
    public override bool GoesOn => Phase == (int)EggPhase.Moves;

    public override void Open(IEventHost host)
    {
        host.StoryAs<EggStory>().Fall(host, host.Places[0]);
        Parts.Add(new FieldPart(host.Places[0], Good: rules.Payment.Good, Most: rules.Crew));
    }

    public OrderRejection MayGoTo(IEventHost host, SideId side, int spot) => spot == LieInCrater.Ropes && !IsDecided ? OrderRejection.None : OrderRejection.TooLateThere;

    public Vector3? PlaceFor(IEventHost host, EventPost post) => IsDecided ? null : host.PlaceOf(host.StoryAs<EggStory>().Unit);

    public OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point) =>
        IsDecided || choice != LieInCrater.Sell ? OrderRejection.NotAChoiceThere : Parts[0].Side != side ? OrderRejection.NotYoursToSay : OrderRejection.None;

    public void Choose(IEventHost host, SideId side, int choice, Vector3 point)
    {
        EggStory story = host.StoryAs<EggStory>();
        Vector3 place = host.PlaceOf(story.Unit) ?? Parts[0].Place;
        story.SellTo(host, side);
        story.Note(host.Event, StoryDeed.EggSold, side);
        host.Lay([rules.Payment], place);
        End(host, EggPhase.Sold, side);
    }

    public override void Tick(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        if (IsDecided)
        {
            return;
        }

        // Nobody pulls or sells one that somebody broke: there is only the shell where it fell.
        int crew = 0;
        Vector3? found = host.PlaceOf(story.Unit);
        Vector3 egg = found ?? Parts[0].Place;
        SideId? puller = found == null ? null : PullerAt(host, egg, out crew);
        SideId? before = Parts[0].Side;
        Parts[0] = Parts[0] with { Place = egg, Side = puller, Count = crew, State = puller != null ? (int)EggPhase.Moves : Phase };
        if (puller is not SideId side || host.HomeOf(side) is not Vector3 home)
        {
            if (before != null)
            {
                host.Direct(story.Unit, NeutralGoal.Stand(egg));
                Turn(host, EggPhase.Lies);
            }

            // Two that pull as hard as each other are still at it.
            if (_isLate && crew < rules.Crew)
            {
                LeaveAlone(host);
            }

            return;
        }

        if (UnitMover.FlatDistance(egg, home) <= rules.HomeReach)
        {
            story.ComeHome(side);
            story.Note(host.Event, StoryDeed.EggHauledHome, side);
            End(host, EggPhase.Home, side);
        }
        else if (before != side)
        {
            host.Direct(story.Unit, NeutralGoal.Stand(host.OpenPlaceNear(home)));
            Turn(host, EggPhase.Moves);
        }
    }

    /// <summary>The Side with enough people at the ropes, and more than any other. Two that pull as hard as each other get it nowhere.</summary>
    private SideId? PullerAt(IEventHost host, Vector3 egg, out int most)
    {
        (SideId? puller, most) = (null, 0);
        foreach (IGrouping<SideId, EventPost> crew in host.PostsAt(LieInCrater.Ropes).Where(post => host.PlaceOf(post.Unit) is Vector3 at && UnitMover.FlatDistance(at, egg) <= rules.RopeReach).GroupBy(post => post.Side))
        {
            int count = crew.Count();
            (puller, most) = count > most ? (crew.Key, count) : (count == most ? null : puller, most);
        }

        return most >= rules.Crew ? puller : null;
    }

    public override void Close(IEventHost host)
    {
        _isLate = GoesOn;
        if (!IsDecided && !_isLate)
        {
            LeaveAlone(host);
        }
    }

    private void LeaveAlone(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        story.LeaveAlone();
        story.Note(host.Event, StoryDeed.EggLeftAlone);
        Turn(host, EggPhase.LeftAlone);
    }

    private void Turn(IEventHost host, EggPhase phase)
    {
        Begin(host, (int)phase);
        Parts[0] = Parts[0] with { State = (int)phase };
    }

    private void End(IEventHost host, EggPhase phase, SideId side)
    {
        Turn(host, phase);
        Parts[0] = Parts[0] with { Side = side };
        Score(side, 1);
    }

    protected override void WalkMore(IStateWalker walker) => walker.Walk(ref _isLate);
}
