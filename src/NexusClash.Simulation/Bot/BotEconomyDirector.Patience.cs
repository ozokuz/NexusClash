using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot;

/// <summary>What a Bot does for the patience all Sides share (<see cref="PatienceRecord"/>).</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>Below how much patience it gives what it has plenty of.</summary>
    private const int CaresBelow = 60;

    /// <summary>Below how much it stops digging for what it has plenty of.</summary>
    private const int DigsLessBelow = 25;

    /// <summary>How many times what it gives it has to have.</summary>
    private const int CareReserve = 4;

    /// <summary>How much of a Good is plenty of it.</summary>
    private const int PlentyOfGood = 60;

    public static void TickPatience(BotWorld w)
    {
        if (w.Match.Patience is not < CaresBelow)
        {
            return;
        }

        foreach (PatienceCare care in w.Match.Environment.Patience!.Cares)
        {
            if (w.Stockpile[care.Good] >= care.Amount * CareReserve)
            {
                w.Submit(MatchOrder.GivePatience(w.Side, care.Good));
                return;
            }
        }
    }

    /// <summary>
    /// True when it leaves <paramref name="good"/> in the ground for the sake of patience. It goes on digging what it is short of, and all of it when the worst would cost it nothing: everybody has a place inside and none of its
    /// buildings stands where the Storm shakes them down.
    /// </summary>
    private static bool LeavesInPeace(BotWorld w, DefinitionId good) =>
        w.Match.Patience is < DigsLessBelow && w.Stockpile[good] >= PlentyOfGood && w.Match.Environment.Patience!.Takes.Any(take => take.Good == good)
            && (w.Match.Weather == null || SparePlaces(w, isPlanned: false) < 0 || w.Buildings.Any(building => building.IsAlive && w.Match.IsOnShakyEdge(building.Position)));
}
