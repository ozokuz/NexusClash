using System.Collections.Generic;
using System.Linq;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The board of a <see cref="LeadBeasts"/>: how many follow each Side and are home, what the player's own brought, and a row for each food to go and feed them.</summary>
public sealed partial class LeadBeastsBoard : RowsBoard
{
    protected override IEnumerable<EventRowText> RowsOf(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        if (mapEvent.Contest is not LeadBeastsView view || rules.Contest is not LeadBeasts lead)
        {
            yield break;
        }

        int free = view.Beasts.Count(beast => !beast.Unit.IsNone && beast.Side == null);
        yield return new EventRowText("Hungry", "follow nobody", $"{free}", IsStrong: free > 0);
        foreach (SideView side in match.LastView!.Sides.Where(side => !side.IsDefeated))
        {
            int home = view.Beasts.Count(beast => beast.IsHome && beast.Side == side.Side);
            yield return OfSide(side.Side, $"{view.Beasts.Count(beast => !beast.Unit.IsNone && beast.Side == side.Side)} follow", $"{home} home", isStrong: home > 0);
        }

        string loads = string.Join(", ", view.Beasts.Where(beast => beast is { IsHome: true, Load: not null, Side: SideId side } && (input == null || match.TeamOf(side) == match.TeamOf(match.LocalSide)))
            .GroupBy(beast => beast.Load!.Value).Select(load => $"{load.Count() * lead.Load} {match.Config.Goods.GetDisplayName(load.Key)}"));
        if (loads.Length > 0)
        {
            yield return new EventRowText("Brought", loads);
        }

        for (int i = 0; input != null && i < lead.Foods.Count; i++)
        {
            int food = i;
            int has = match.LastView.SideOf(match.LocalSide)?.Goods?[lead.Foods[i]] ?? 0;
            yield return OfGood(match, lead.Foods[i], $"you have {has}", string.Empty, button: new EventRowButton(
                "Feed", $"Each selected Worker walks to another beast, feeds it {lead.Meal} of this and goes with it. A beast that follows a rival only comes for a better food: the ones above are better.",
                () => input.DoAtEvent(new FeedWork(Food: food)), has < lead.Meal ? "You don't have enough of it." : string.Empty));
        }
    }
}
