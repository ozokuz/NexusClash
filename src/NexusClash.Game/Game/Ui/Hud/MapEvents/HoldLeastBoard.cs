using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The board of a <see cref="HoldLeast"/>: the counted Good, and how much of it each Side has.</summary>
public sealed partial class HoldLeastBoard : RowsBoard
{
    protected override IEnumerable<EventRowText> RowsOf(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        if (mapEvent.Contest is not HoldLeastView { Good: DefinitionId good } view)
        {
            yield break;
        }

        yield return OfGood(match, good, "is counted");
        Dictionary<TeamId, int> teams = view.Sides.Where(each => each.Counts).GroupBy(each => match.TeamOf(each.Side)).ToDictionary(team => team.Key, team => team.Sum(each => each.Amount));
        foreach (CountedSide each in view.Sides)
        {
            int team = each.Counts ? teams[match.TeamOf(each.Side)] : 0;
            bool isEven = teams.Values.Distinct().Count() < 2;
            string standing = !each.Counts ? "doesn't count" : isEven ? string.Empty : team == teams.Values.Max() ? "has most" : team == teams.Values.Min() ? "has least" : string.Empty;
            yield return OfSide(each.Side, standing, $"{each.Amount}", each.Counts && !isEven && team == teams.Values.Max());
        }
    }
}
