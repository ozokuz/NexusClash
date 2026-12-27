using System.Collections.Generic;
using System.Linq;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The board of an <see cref="EmptyRows"/>: a row for each row of crates that is left, in the order they burn, one for each thing to throw on the fire, and what everybody took.</summary>
public sealed partial class EmptyRowsBoard : RowsBoard
{
    protected override IEnumerable<EventRowText> RowsOf(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        if (mapEvent.Contest is not EmptyRowsView view || rules.Contest is not EmptyRows warehouse)
        {
            yield break;
        }

        int next = view.Rows.ToList().FindIndex(row => !row.IsBurnt);
        for (int i = next; i >= 0 && i < view.Rows.Count; i++)
        {
            CrateRowView row = view.Rows[i];
            int spot = i;
            string text = i == next ? $"burns in {view.Seconds} s" : string.Empty;
            yield return OfGood(match, row.Good, text, $"{row.Left} x {row.Amount}", isStrong: i == next, button: input == null || row.Left == 0 ? null
                : new EventRowButton("Carry", $"The selected Workers carry out a crate of {row.Amount} each and bring it home, trip after trip. When this row is empty they take the next.", () => input.DoAtEvent(new FetchWork(spot, row.Good))))
                with
            { IsDim = row.Left == 0 };
        }

        SideView? own = input == null ? null : match.LastView!.SideOf(match.LocalSide);
        foreach (DefinitionId bucket in own == null ? [] : warehouse.Buckets)
        {
            int has = own?.Goods?[bucket] ?? 0;
            yield return OfGood(match, bucket, $"you have {has}", $"+{warehouse.BucketSeconds} s", button: new EventRowButton(
                "Throw", $"The selected Workers throw {warehouse.BucketAmount} of it on the fire each time. That helps everybody.", () => input!.DoAtEvent(new BringWork(bucket)), has < warehouse.BucketAmount ? "You don't have enough of it." : string.Empty));
        }

        foreach (RowTaker taker in view.Taken)
        {
            yield return OfSide(taker.Side, taker.Buckets > 0 ? $"held the fire up {taker.Buckets} times" : string.Empty, $"{taker.Crates} crates");
        }
    }
}
