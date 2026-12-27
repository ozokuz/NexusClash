using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Victory;

/// <summary>
/// The victory by Renown, which goes beside the rule of the Match mode: the Team of a Side that kept enough of it, and more than every rival, for long enough wins. The others are placed by the most Renown one of
/// their Sides has, and what they have stays where it is.
/// </summary>
public sealed class RenownVictory : IVictoryRule
{
    public void Evaluate(Match match, VictoryContext context)
    {
        if (match.Outcome.IsOver || context.Renowned.Count == 0)
        {
            return;
        }

        TeamId winner = match.TeamOf(context.Renowned[0]);
        IEnumerable<IGrouping<int, IGrouping<TeamId, SideId>>> others = MatchFormats.Sides(match.Settings.Format)
            .Where(side => !match.Outcome.IsDefeated(side))
            .GroupBy(match.TeamOf)
            .Where(team => team.Key != winner)
            .GroupBy(team => team.Max(match.RenownOf))
            .OrderBy(teams => teams.Key);
        foreach (IGrouping<int, IGrouping<TeamId, SideId>> teams in others.ToArray())
        {
            context.PlaceOut([.. teams.SelectMany(team => team)], MatchEndReason.Renown);
        }

        context.End(winner, MatchEndReason.Renown);
    }
}
