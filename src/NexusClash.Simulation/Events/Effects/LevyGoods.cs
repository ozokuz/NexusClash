using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// Whoever came last loses <paramref name="PerMille"/> thousandths of what it has of each Good the event was about, partners each of their own, and whoever came first gets it in even parts. Nothing moves when all did equally well.
/// </summary>
public sealed record LevyGoods(int PerMille) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        int last = result.Standings.Max(standing => standing.Rank);
        SideId[] first = [.. result.Standings.Where(standing => standing.Rank == 1).Select(standing => standing.Side)];
        if (last == 1)
        {
            return;
        }

        foreach (DefinitionId good in result.Goods)
        {
            int taken = 0;
            foreach (ContestStanding standing in result.Standings.Where(standing => standing.Rank == last))
            {
                taken += host.TakeGoods(standing.Side, good, host.AmountOf(standing.Side, good) * PerMille / 1000);
            }

            for (int i = 0; i < first.Length; i++)
            {
                // What doesn't divide goes to the first of them, one each.
                int part = (taken / first.Length) + (i < taken % first.Length ? 1 : 0);
                if (part > 0)
                {
                    host.GiveGoods(first[i], good, part);
                }
            }
        }
    }

    internal override EventEffect WithPrize(int perMille) => new LevyGoods(SimMath.Min(1000, Prize.Of(PerMille, perMille)));

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(PerMille is >= 1 and <= 1000, owner);
}
