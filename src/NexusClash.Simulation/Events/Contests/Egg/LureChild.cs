using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events.Contests.Egg;

/// <summary>The child hatches in the town the Egg was hauled to. It moves in with whoever brings most <paramref name="Food"/> to the place of the event, at least <paramref name="Least"/>; its owner keeps it with as much as the best of the others.</summary>
public sealed record LureChild(DefinitionId Food, int Least, int PerTrip) : ContestRules
{
    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => goods.Contains(Food);

    internal override Contest Create() => new LureChildContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null && Least >= 1 && PerTrip >= 1, owner);
}

/// <summary>Its part is the heap of food, with whoever would get the child now. A Side's score is what it brought.</summary>
internal sealed class LureChildContest(LureChild rules) : FieldContest, ITakesDeliveries
{
    private const int Over = 1;

    public int PerTrip => rules.PerTrip;

    public override bool IsDecided => Phase == Over;

    public override void Open(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        story.Hatch(host);
        Parts.Add(new FieldPart(host.Places[0], Good: rules.Food, Most: rules.Least, Side: story.Owner));
    }

    public bool Wants(IEventHost host, DefinitionId good) => good == rules.Food;

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => IsDecided || host.StoryAs<EggStory>().Owner == null ? 0 : rules.PerTrip;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        Score(side, amount);
        Parts[0] = Parts[0] with { Side = BestOf(host), Count = Of(BestOf(host)).Score };
    }

    private SideId BestOf(IEventHost host)
    {
        SideId best = host.StoryAs<EggStory>().Owner!.Value;
        foreach (FieldSide side in Sides)
        {
            best = side.Score >= rules.Least && side.Score > Of(best).Score && !host.IsOut(side.Side) ? side.Side : best;
        }

        return best;
    }

    public override void Tick(IEventHost host)
    {
        if (host.StoryAs<EggStory>().Owner == null)
        {
            // Whoever had it is out, and it is on its way back to the crater.
            Begin(host, Over);
        }
    }

    public override void Close(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        if (story.Owner is not SideId owner)
        {
            return;
        }

        SideId best = BestOf(host);
        if (best != owner)
        {
            story.FollowTo(host, best);
        }

        story.Note(host.Event, best != owner ? StoryDeed.ChildLuredAway : StoryDeed.ChildStayed, best);
        Begin(host, Over);
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}
