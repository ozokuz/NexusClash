using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Victory;

/// <summary>
/// The buyout victory rule: a Side is Defeated when it is bought out or surrenders, and what was bought stays on the Map. Losing an HQ changes nothing. The last Team standing wins.
/// At the Closing Bell the Team whose Sides are worth the most wins, and the others are placed by their Worth; two Teams worth the same share the first place in a Draw.
/// </summary>
public sealed class BuyoutVictory : IVictoryRule
{
    public void Evaluate(Match match, VictoryContext context)
    {
        if (match.Outcome.IsOver)
        {
            return;
        }

        context.Defeat(context.Surrenders, MatchEndReason.Surrendered);
        context.PlaceOut(context.BoughtOut, MatchEndReason.BoughtOut);
        if (HqDestructionVictory.TryFindLastTeamStanding(match, out TeamId? standing))
        {
            context.End(standing, context.BoughtOut.Count > 0 ? MatchEndReason.BoughtOut : MatchEndReason.Surrendered);
        }
        else if (context.IsClosingBell)
        {
            Close(match, context);
        }
    }

    private static void Close(Match match, VictoryContext context)
    {
        List<IGrouping<long, IGrouping<TeamId, SideId>>> byWorth =
        [
            .. MatchFormats.Sides(match.Settings.Format)
                .Where(side => !match.Outcome.IsDefeated(side))
                .GroupBy(match.TeamOf)
                .GroupBy(team => team.Sum(side => match.WorthOf(side)!.Value.Worth.Hundredths))
                .OrderBy(teams => teams.Key),
        ];
        foreach (IGrouping<long, IGrouping<TeamId, SideId>> teams in byWorth.SkipLast(1))
        {
            context.PlaceOut([.. teams.SelectMany(team => team)], MatchEndReason.ClosingBell);
        }

        context.End(byWorth[^1].Count() == 1 ? byWorth[^1].Single().Key : null, MatchEndReason.ClosingBell);
    }
}
