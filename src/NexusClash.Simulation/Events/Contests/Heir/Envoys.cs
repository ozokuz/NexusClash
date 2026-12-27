using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Events.Contests.Heir;

/// <summary>Who comes for the Heir at last: <paramref name="Count"/> envoys of the old empire, on foot from the edge of the Map. They are there within <paramref name="Reach"/> metres.</summary>
public sealed record EnvoyParty(DefinitionId Envoy, int Count, float Reach)
{
    internal bool IsSane => Count >= 1 && Reach > 0f;
}

/// <summary>The last step of the Heir's story, in which everybody learns whether they were real. What that means depends on what was done.</summary>
public abstract record EnvoyRules(EnvoyParty Party) : ContestRules
{
    internal sealed override IEnumerable<DefinitionId> Walkers => [Party.Envoy];

    private protected abstract bool AreNumbersSane { get; }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null && Party.IsSane && AreNumbersSane, owner);
}

/// <summary>To a ruler. Real: each supporter gets <paramref name="Renown"/>, and the taxes stay. A fraud: the taxes end, supporters pay back <paramref name="PayBackTimes"/> times what they got, and those who said so share it.</summary>
public sealed record JudgeRuler(EnvoyParty Party, int Renown, int PayBackTimes) : EnvoyRules(Party)
{
    internal override Contest Create() => new JudgeRulerContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Renown = Prize.Of(Renown, perMille) };

    private protected override bool AreNumbersSane => Renown >= 0 && PayBackTimes >= 1;
}

/// <summary>To a guest. Real: the host gets back all it spent on them, and <paramref name="Renown"/>. A fraud: they are gone in the morning with <paramref name="Savings"/> of the host's, and leave the hen.</summary>
public sealed record RewardHost(EnvoyParty Party, int Renown, GoodAmount Savings) : EnvoyRules(Party)
{
    internal override Contest Create() => new RewardHostContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Renown = Prize.Of(Renown, perMille) };

    private protected override bool AreNumbersSane => Renown >= 0 && Savings.Amount >= 1;
}

/// <summary>To the keeper of a shop. Real: they are insulted by everyone, and nobody comes to trade for <paramref name="Cycles"/> Weather cycles (<see cref="IEventHost.KeepAway"/>). A fraud: they retire, and each Side finds a crown. It is paper.</summary>
public sealed record InsultEnvoys(EnvoyParty Party, int Cycles) : EnvoyRules(Party)
{
    internal override Contest Create() => new InsultEnvoysContest(this);

    private protected override bool AreNumbersSane => Cycles >= 1;
}

/// <summary>What envoys do, and what they said.</summary>
public enum EnvoyPhase
{
    OnTheirWay = 0,
    KnowThem = 1,
    KnowNobody = 2,
}

/// <summary>Its part is the first envoy, and where they go. The phase says what they said.</summary>
internal abstract class EnvoyContest(EnvoyParty party) : FieldContest
{
    private const int OnTheirWay = (int)EnvoyPhase.OnTheirWay;
    private const int KnowThem = (int)EnvoyPhase.KnowThem;
    private const int KnowNobody = (int)EnvoyPhase.KnowNobody;

    /// <summary>How far apart they walk, in metres.</summary>
    private const float Spacing = 1.4f;

    private readonly List<EntityId> _envoys = [];

    public override bool IsDecided => Phase != OnTheirWay;

    protected Vector3 Goal => Way[^1];

    protected virtual Vector3 GoalOf(IEventHost host, HeirStory story) => story.PlaceOfHeir(host) ?? host.Places[0];

    public override void Open(IEventHost host)
    {
        Vector3 goal = GoalOf(host, host.StoryAs<HeirStory>());
        Vector3 from = host.WayAcross(host.Places[0])[0];
        Way.AddRange([from, goal]);
        for (int i = 0; i < party.Count; i++)
        {
            EntityId envoy = host.SendOut(party.Envoy, from + new Vector3(i * Spacing, 0f, 0f));
            host.Direct(envoy, NeutralGoal.Stand(host.OpenPlaceNear(goal + new Vector3(i * Spacing, 0f, 1f))));
            _envoys.Add(envoy);
        }

        Parts.Add(new FieldPart(from, Side: host.StoryAs<HeirStory>().Owner));
    }

    public override void Tick(IEventHost host)
    {
        Vector3? first = _envoys.Select(host.PlaceOf).FirstOrDefault(place => place != null);
        Parts[0] = Parts[0] with { Place = first ?? Goal };
        if (!IsDecided && (first == null || UnitMover.FlatDistance(Parts[0].Place, Goal) <= party.Reach))
        {
            Close(host);
        }
    }

    /// <summary>They say it when they are there, or from afar when they were slower than the clock.</summary>
    public override void Close(IEventHost host)
    {
        if (IsDecided)
        {
            return;
        }

        HeirStory story = host.StoryAs<HeirStory>();
        Begin(host, story.IsReal ? KnowThem : KnowNobody);
        story.Judge();
        story.Note(host.Event, story.IsReal ? StoryDeed.HeirWasReal : StoryDeed.HeirWasFraud);
        Say(host, story);
    }

    protected abstract void Say(IEventHost host, HeirStory story);

    /// <summary>Whoever got something of it, or had to give, was there.</summary>
    public override ContestResult Result(IEventHost host) => new(ContestResult.Rank(host, Sides.ToDictionary(side => side.Side, side => SimMath.Max(0, side.Score))));

    protected sealed override void WalkMore(IStateWalker walker) => WalkIds(walker, _envoys);
}

/// <summary>A Side's score is the crates it got or gave back, below 0.</summary>
internal sealed class JudgeRulerContest(JudgeRuler rules) : EnvoyContest(rules.Party)
{
    protected override void Say(IEventHost host, HeirStory story)
    {
        if (story.IsReal)
        {
            foreach (SideId side in story.Supporters.Where(side => !host.IsOut(side)))
            {
                Score(side, story.TaxGotBy(side));
                Honour(host, side, rules.Renown);
            }

            return;
        }

        foreach ((SideId side, int crates) in story.PayBack(host, rules.PayBackTimes))
        {
            Score(side, crates);
        }

        story.Vanish(host, leavesHen: false);
    }
}

/// <summary>The score of the host is what it got or lost, below 0.</summary>
internal sealed class RewardHostContest(RewardHost rules) : EnvoyContest(rules.Party)
{
    /// <summary>How far before an HQ what they pay lies, in metres.</summary>
    private const float BeforeHq = 5f;

    protected override Vector3 GoalOf(IEventHost host, HeirStory story) => story.Owner is SideId owner && host.HomeOf(owner) is Vector3 home ? home : base.GoalOf(host, story);

    protected override void Say(IEventHost host, HeirStory story)
    {
        if (story.Owner is not SideId owner)
        {
            // Their host left the match on the last day. Nobody is there to be paid or robbed.
            story.Vanish(host, leavesHen: !story.IsReal);
            return;
        }

        if (story.IsReal)
        {
            host.Lay([.. story.Spent], host.OpenPlaceNear((host.HomeOf(owner) ?? Goal) + new Vector3(0f, 0f, BeforeHq)));
            Score(owner, story.Spent.Sum(each => each.Amount));
            Honour(host, owner, rules.Renown);
            story.Note(host.Event, StoryDeed.EnvoysPaidHost, owner);
        }
        else
        {
            Score(owner, -host.TakeGoods(owner, rules.Savings.Good, rules.Savings.Amount));
            story.Note(host.Event, StoryDeed.HeirLeftInTheNight, owner);
        }

        story.Vanish(host, leavesHen: !story.IsReal);
    }
}

/// <summary>Nobody did anything, and nobody has a score.</summary>
internal sealed class InsultEnvoysContest(InsultEnvoys rules) : EnvoyContest(rules.Party)
{
    protected override void Say(IEventHost host, HeirStory story)
    {
        if (story.IsReal)
        {
            host.KeepAway(rules.Cycles);
            story.Note(host.Event, StoryDeed.EnvoysInsulted);
        }
        else
        {
            story.LeaveCrowns();
            story.Note(host.Event, StoryDeed.HeirRetired);
        }

        story.Vanish(host, leavesHen: false);
    }
}
