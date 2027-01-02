using System;
using System.Collections.Generic;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The rule for what the world does to buildings in places it chooses itself (ADR 0054): in one Storm every player loses one, or nobody does, and the buildings are of about the same worth. Whoever places
/// something asks three things. How many players would it hit if nothing were balanced? Then <see cref="HitsEverybody"/> says whether all of them lose one. Which could be hit, for each player? Then <see cref="OneEach"/>
/// takes one for each. Where it finds none, or the answer was no, what is placed has to keep away from everybody's.
/// </summary>
internal static class EvenLoss
{
    /// <summary>The dearest of the buildings that are hit together costs at most so many times as much as the cheapest.</summary>
    public const float MostUneven = 1.5f;

    /// <summary>True when everybody is to lose one where chance alone would have hit <paramref name="hit"/> of <paramref name="players"/>: so often that nobody loses one more often than by chance alone.</summary>
    public static bool HitsEverybody(int hit, int players, MatchRandom random) => hit > 0 && random.Next(0, players) < hit;

    /// <summary>One of what is <paramref name="offered"/> for each player, in their order, of about the same <paramref name="worth"/>; null when there are none.</summary>
    /// <param name="goTogether">Whether two of different players may be taken at once.</param>
    public static List<T>? OneEach<T>(IReadOnlyList<IReadOnlyList<T>> offered, Func<T, float> worth, Func<T, T, bool> goTogether, MatchRandom random)
    {
        List<(int Player, T Each)> all = [];
        for (int player = 0; player < offered.Count; player++)
        {
            if (offered[player].Count == 0)
            {
                return null;
            }

            foreach (T each in offered[player])
            {
                all.Add((player, each));
            }
        }

        // Any of them may be the cheapest of those that are hit, so that it isn't always the same kind of building.
        int first = all.Count == 0 ? 0 : random.Next(0, all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            (int player, T cheapest) = all[(first + i) % all.Count];
            if (With(player, cheapest) is { } found)
            {
                return found;
            }
        }

        return null;

        List<T>? With(int whose, T cheapest)
        {
            float least = worth(cheapest);
            List<T> taken = [cheapest];
            List<T> inOrder = [];
            for (int player = 0; player < offered.Count; player++)
            {
                if (player == whose)
                {
                    inOrder.Add(cheapest);
                    continue;
                }

                (bool isFound, T best) = (false, cheapest);
                foreach (T each in offered[player])
                {
                    if (worth(each) >= least && worth(each) <= least * MostUneven && (!isFound || worth(each) < worth(best)) && taken.TrueForAll(other => goTogether(other, each)))
                    {
                        (isFound, best) = (true, each);
                    }
                }

                if (!isFound)
                {
                    return null;
                }

                taken.Add(best);
                inOrder.Add(best);
            }

            return inOrder;
        }
    }
}
