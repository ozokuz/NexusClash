using System.Collections.Generic;
using System.Linq;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The board of a <see cref="PlantStakes"/>: a row for each stake with its Claims, who holds it, and a button that sends the selected Workers to one that isn't planted yet.</summary>
public sealed partial class PlantStakesBoard : RowsBoard
{
    protected override IEnumerable<EventRowText> RowsOf(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        ValueList<EventStakeView> stakes = mapEvent.Contest is PlantStakesView view ? view.Stakes : [];
        for (int i = 0; i < stakes.Count; i++)
        {
            EventStakeView stake = stakes[i];
            int spot = i;
            string held = !stake.IsPlanted ? "still to come" : stake.Holders.Count == 0 ? "nobody holds it" : string.Join(", ", stake.Holders.Select(side => SideNames.Of(side)));
            yield return new EventRowText($"Stake {i + 1}", held, stake.Claims == 1 ? "1 Claim" : $"{stake.Claims} Claims", IsStrong: stake.Holders.Count > 0,
                Button: input == null || stake.IsPlanted ? null
                    : new EventRowButton("Send", "The selected Workers go to this stake and stay. They have to be there when it is planted. A right-click on the place does the same.", () => input.DoAtEvent(new AttendWork(spot, string.Empty))));
        }
    }
}
