using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events.Contests.Egg;

/// <summary>
/// The Traders would like to be rid of the Egg: the first Side to bring them <paramref name="Price"/> has it, and after <paramref name="CheaperAfterSeconds"/> the first to have brought half of that. What anybody else brought lies there again at the end.
/// </summary>
public sealed record BuyBack(GoodAmount Price, int CheaperAfterSeconds, int PerTrip) : ContestRules
{
    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => goods.Contains(Price.Good);

    internal override Contest Create() => new BuyBackContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null && Price.Amount >= 2 && CheaperAfterSeconds >= 1 && PerTrip >= 1, owner);
}

/// <summary>What the price in a <see cref="BuyBack"/> is.</summary>
public enum EggPricePhase
{
    Dear = 0,
    Cheap = 1,
    Over = 2,
}

/// <summary>Its part is the camp, with the price in place of what it wants. A Side's score is what it brought.</summary>
internal sealed class BuyBackContest(BuyBack rules) : FieldContest, ITakesDeliveries
{
    private const int Dear = (int)EggPricePhase.Dear;
    private const int Cheap = (int)EggPricePhase.Cheap;
    private const int Over = (int)EggPricePhase.Over;

    public int PerTrip => rules.PerTrip;

    public override bool IsDecided => Phase == Over;

    private int Price => Parts[0].Most;

    public override void Open(IEventHost host)
    {
        Parts.Add(new FieldPart(host.Places[0], Good: rules.Price.Good, Most: rules.Price.Amount));
        Begin(host, Dear, rules.CheaperAfterSeconds);
    }

    public bool Wants(IEventHost host, DefinitionId good) => good == rules.Price.Good;

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => IsDecided ? 0 : Price - Of(side).Score;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount) => Score(side, amount);

    public override void Tick(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        if (story.Fate != EggFate.Sold)
        {
            // Nobody who had it is left, and the Traders put it back.
            End(host);
            return;
        }

        if (Phase == Dear && IsPhaseOver(host))
        {
            Begin(host, Cheap);
            Parts[0] = Parts[0] with { Most = (rules.Price.Amount + 1) / 2 };
        }

        // The Side that brought most when the price fell comes first.
        if (Sides.Where(side => side.Score >= Price && !host.IsOut(side.Side)).OrderByDescending(side => side.Score).FirstOrDefault() is { Score: > 0 } buyer && host.HomeOf(buyer.Side) is System.Numerics.Vector3 home)
        {
            story.BuyBack(host, buyer.Side, home);
            story.Note(host.Event, StoryDeed.EggBoughtBack, buyer.Side);
            Parts[0] = Parts[0] with { Side = buyer.Side };
            if (buyer.Score > Price)
            {
                host.Lay([rules.Price with { Amount = buyer.Score - Price }], Parts[0].Place);
            }

            Set(buyer with { Score = Price });
            End(host);
        }
    }

    public override void Close(IEventHost host)
    {
        if (!IsDecided)
        {
            host.StoryAs<EggStory>().Note(host.Event, StoryDeed.NobodyBoughtEgg);
            End(host);
        }
    }

    private void End(IEventHost host)
    {
        int left = Sides.Where(side => side.Side != Parts[0].Side).Sum(side => side.Score);
        if (left > 0)
        {
            host.Lay([rules.Price with { Amount = left }], Parts[0].Place);
        }

        Sides.RemoveAll(side => side.Side != Parts[0].Side);
        Begin(host, Over);
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}
