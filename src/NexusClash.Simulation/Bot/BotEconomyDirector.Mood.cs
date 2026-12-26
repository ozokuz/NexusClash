using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// One simple rule that keeps a Bot out of one Walkout after another: it grants a wish as soon as it has all of it. It puts nothing on a shelf, so its people
/// never get used to anything (#133).
/// </summary>
internal sealed partial class BotEconomyDirector
{
    public static void TickMood(BotWorld w)
    {
        if (w.Match.MoodOf(w.Side) is { IsWalkout: true, IsPromised: false } && w.Match.WishOf(w.Side) is GoodAmount wish && w.Stockpile[wish.Good] >= wish.Amount)
        {
            w.Submit(MatchOrder.AnswerWish(w.Side, isGranted: true));
        }
    }
}
