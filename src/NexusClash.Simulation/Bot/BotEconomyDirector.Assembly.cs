using System.Linq;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Statecraft;

namespace NexusClash.Simulation.Bot;

/// <summary>How a Bot votes: against whoever wronged it and against what would cost it something, for the rest. It calls no votes itself (#136).</summary>
internal sealed partial class BotEconomyDirector
{
    public static void TickAssembly(BotWorld w)
    {
        if (w.Match.Assembly is { Open: Motion open } assembly && assembly.VoteOf(w.Side) == null)
        {
            w.Submit(MatchOrder.Vote(w.Side, IsForIt(w, open)));
        }
    }

    private static bool IsForIt(BotWorld w, Motion motion)
    {
        if (motion.Named == w.Side || w.Match.BearsGrudge(w.Side, motion.By) || w.Match.Distrusts(w.Side, motion.By))
        {
            return false;
        }

        // It doesn't give up somebody it trades with.
        if (motion.Named is SideId named && !w.Match.BearsGrudge(w.Side, named) && w.Match.Dealings?.Of(w.Side, named).Kept > 0)
        {
            return false;
        }

        foreach (CardEffect effect in w.Match.RecordOf(motion).Effects)
        {
            bool isBad = effect switch
            {
                LimitCarts limit => w.Match.Fleet?.Carts.Count(cart => cart.Side == w.Side) > limit.Most,
                ShareTables => w.Match.FoodOf(w.Side) != null && !IsShortOfFood(w),
                _ => false,
            };
            if (isBad)
            {
                return false;
            }
        }

        return true;
    }
}
