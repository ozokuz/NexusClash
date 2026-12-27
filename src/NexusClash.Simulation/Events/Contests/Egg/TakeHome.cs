using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests.Egg;

/// <summary>
/// The <paramref name="Mother"/> lands at the crater, looks at everybody for <paramref name="LookSeconds"/> and takes her child home. Then every Side that left it alone has <paramref name="Renown"/>, and may fetch <paramref name="Scales"/> from
/// there, <paramref name="PerTrip"/> at a time.
/// </summary>
public sealed record TakeHome(DefinitionId Mother, int LookSeconds, GoodAmount Scales, int PerTrip, int Renown) : ContestRules
{
    internal override IEnumerable<DefinitionId> Walkers => [Mother];

    internal override IEnumerable<GoodAmount> Goods => [Scales];

    internal override Contest Create() => new TakeHomeContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Scales = Prize.Of(Scales, perMille), Renown = Prize.Of(Renown, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null && LookSeconds >= 1 && Scales.Amount >= 1 && PerTrip >= 1 && Renown >= 0, owner);
}

/// <summary>Its parts are the mother, and then for each Side that may fetch some the scales that still lie there. A Side's score is what it fetched.</summary>
internal sealed class TakeHomeContest(TakeHome rules) : FieldContest, IHandsOut
{
    private const int LooksAround = 0;
    private const int Gone = 1;

    private EntityId _mother;

    public override bool IsDecided => Phase == Gone && Parts.Skip(1).All(part => part.Count == 0);

    public override void Open(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        _mother = host.SendOut(rules.Mother, story.Crater);
        Parts.Add(new FieldPart(story.Crater));
        Begin(host, LooksAround, rules.LookSeconds);
    }

    public override void Tick(IEventHost host)
    {
        if (Phase == LooksAround && IsPhaseOver(host))
        {
            Depart(host);
        }
    }

    public override void Close(IEventHost host)
    {
        if (Phase == LooksAround)
        {
            Depart(host);
        }
    }

    private void Depart(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        story.Note(host.Event, StoryDeed.MotherTookChildHome);
        story.End(host);
        host.SendAway(_mother);
        Begin(host, Gone);
        Parts[0] = Parts[0] with { State = Gone };
        foreach (SideId side in host.Sides.Where(side => !host.IsOut(side) && !story.Bold.Contains(side)))
        {
            Honour(host, side, rules.Renown);
            Parts.Add(new FieldPart(Parts[0].Place, Side: side, Good: rules.Scales.Good, Count: rules.Scales.Amount, Most: rules.Scales.Amount));
        }
    }

    public OrderRejection MayFetch(IEventHost host, SideId side, int spot) => Parts.Exists(part => part.Side == side && part.Count > 0) ? OrderRejection.None : OrderRejection.NothingLeftThere;

    public GoodAmount? HandOut(IEventHost host, SideId side, int spot)
    {
        int index = Parts.FindIndex(part => part.Side == side && part.Count > 0);
        if (index < 0)
        {
            return null;
        }

        int taken = SimMath.Min(rules.PerTrip, Parts[index].Count);
        Parts[index] = Parts[index] with { Count = Parts[index].Count - taken };
        Score(side, taken);
        return rules.Scales with { Amount = taken };
    }

    /// <summary>A Side that is out fetches nothing more, so nobody waits for it.</summary>
    public override void Leave(IEventHost host, SideId side)
    {
        int index = Parts.FindIndex(part => part.Side == side);
        if (index > 0 && host.IsOut(side))
        {
            Parts[index] = Parts[index] with { Count = 0 };
        }
    }

    protected override void WalkMore(IStateWalker walker) => walker.Walk(ref _mother);
}
