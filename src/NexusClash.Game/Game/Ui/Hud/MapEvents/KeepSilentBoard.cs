using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The board of a <see cref="KeepSilent"/>: the Good, who is still quiet, and the player's own sell line on it, which would ring the bell.</summary>
public sealed partial class KeepSilentBoard : RowsBoard
{
    protected override IEnumerable<EventRowText> RowsOf(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        if (mapEvent.Contest is not KeepSilentView { Good: DefinitionId good } view)
        {
            yield break;
        }

        string price = match.LastView?.Market?.Goods.FirstOrDefault(each => each.Good == good) is MarketGoodView shown ? CreditsText.Exact(shown.Price) : string.Empty;
        yield return OfGood(match, good, view.GraceSeconds > 0 ? $"may be sold for {view.GraceSeconds} s more" : "nobody may sell it", price, isStrong: true);
        foreach (SideView side in match.LastView!.Sides.Where(side => !side.IsDefeated))
        {
            yield return OfSide(side.Side, view.Sellers.Contains(side.Side) ? "sold it" : "quiet", isStrong: view.Sellers.Contains(side.Side));
        }

        if (input != null && match.LastView.SideOf(match.LocalSide)?.MarketLines?.FirstOrDefault(lines => lines.Good == good)?.Sell is SellLine line)
        {
            yield return new EventRowText("Your sell line", $"keeps {line.Keep}", string.Empty, IsStrong: true,
                Button: new EventRowButton("Stop", "Your line sells this Good by itself, and that rings the bell too. This takes the line away; set it again in the Market when it is over.", () => input.StopSelling(good)));
        }
    }
}
