using System.Collections.Generic;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The board of a <see cref="ShareWork"/>: how much of each Good is there, and how much of the work each Side did.</summary>
public sealed partial class ShareWorkBoard : RowsBoard
{
    protected override IEnumerable<EventRowText> RowsOf(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        if (mapEvent.Contest is not ShareWorkView view)
        {
            yield break;
        }

        SideView? own = input == null ? null : match.LastView!.SideOf(match.LocalSide);
        for (int i = 0; i < view.Needs.Count; i++)
        {
            WorkNeed need = view.Needs[i];
            int come = view.Come(i);
            bool isDone = come >= need.Amount;
            int has = own?.Goods?[need.Good] ?? 0;
            yield return OfGood(match, need.Good, isDone ? "all there" : own != null ? $"you have {has}" : string.Empty, $"{come}/{need.Amount}", isStrong: isDone, button: own == null || isDone ? null : new EventRowButton(
                "Give", "The selected Workers carry it there from your Stockpile, trip after trip. You don't get it back.", () => input!.DoAtEvent(new BringWork(need.Good, mapEvent.Id)), has == 0 ? "You have none of it." : string.Empty));
        }

        foreach (WorkGivenView side in view.Given)
        {
            yield return OfSide(side.Side, value: $"{side.PerMille / 10f:0.#}% of the work");
        }
    }
}
