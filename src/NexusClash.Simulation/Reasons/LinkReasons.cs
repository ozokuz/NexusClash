using System.Collections.Immutable;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Links;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Reasons;

/// <summary>What keeps a hoist, a balloon or a pipe from bringing a Good over to where it lacks. Where one leads from the one place to the other, that comes before haulers and circles.</summary>
internal static class LinkReasons
{
    public static ImmutableArray<ReasonRule> Rules { get; } = [ReasonRule.OfGood(QuestionKind.NotCarried, ByLink)];

    private static Answer? ByLink(ReasonSearch search, Question question, DefinitionId wanted)
    {
        foreach (GoodsLink link in search.Match.Links)
        {
            if (link.Side == search.Side && (Over(search, link, question, wanted, link.A, link.B) ?? Over(search, link, question, wanted, link.B, link.A)) is Answer answer)
            {
                return answer;
            }
        }

        return null;
    }

    private static Answer? Over(ReasonSearch search, GoodsLink link, Question question, DefinitionId wanted, EntityId from, EntityId to)
    {
        LocalStores stores = search.Stores;
        ReasonStep step = new(ReasonKind.LinkBrings, from) { Other = to, Good = question.Good };
        if (link.Kind == LinkKind.Pipe)
        {
            EntityId host = to == link.A ? link.HostA : link.HostB;
            return host != question.At || (link.Good != null && link.Good != wanted) ? null
                : TroubleOf(search, link, step) ?? new Answer(step, Weight: StandstillWeight.Passing);
        }

        if (!stores.IsServedFrom(question.At, to) || (from != question.From && !stores.IsServedFrom(question.From, from)))
        {
            return null;
        }

        if (stores.At(from)?.OnShelf is not GoodsStore gives || stores.At(to)?.OnShelf is not GoodsStore takes)
        {
            return TroubleOf(search, link, step);
        }

        int good = stores.IndexOf(wanted);
        return takes.Fetchable(good) > 0 ? null
            : takes.LimitOf(good) == 0 ? new Answer(step with { Kind = ReasonKind.LinkLacksGood }) { Helps = [MatchOrder.StockShelf(search.Side, to, wanted, true)] }
            : TroubleOf(search, link, step)
                ?? (gives.Fetchable(good) == 0 && from != question.From && link.Load == null
                    ? new Answer(step with { Kind = ReasonKind.GoesByLink }, question with { At = from })
                    : new Answer(step, Weight: StandstillWeight.Passing));
    }

    private static Answer? TroubleOf(ReasonSearch search, GoodsLink link, ReasonStep step) => search.Match.WhyIdle(link) switch
    {
        LinkTrouble.Grounded => new Answer(step with { Kind = ReasonKind.BalloonGrounded }, Weight: StandstillWeight.Passing),
        LinkTrouble.ShotDown => new Answer(step with { Kind = ReasonKind.BalloonShotDown, Amount = (int)TickRate.SecondsOf(link.TicksDown) }, Weight: StandstillWeight.Mild),
        LinkTrouble.BeingDug => new Answer(step with { Kind = ReasonKind.PipeBeingDug, Amount = (int)TickRate.SecondsOf(search.Match.DigTicksOf(link) - link.Dug) }, Weight: StandstillWeight.Mild),
        LinkTrouble.NoGood => new Answer(step with { Kind = ReasonKind.PipeWithoutGood }) { Helps = [step.Good is DefinitionId good ? MatchOrder.StockShelf(search.Side, link.A, good, true) : null] },
        LinkTrouble.EndClosed => new Answer(step with { Kind = ReasonKind.LinkEndClosed }),
        _ => null,
    };
}
