using System.Collections.Generic;
using System.Linq;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The board of a <see cref="ShowInSecret"/>: who has shown something, and the finest Goods the player could show.</summary>
public sealed partial class ShowInSecretBoard : RowsBoard
{
    private const int MostChoices = 6;

    /// <summary>The Goods <paramref name="match"/>'s player has enough of to show, the one that normally costs most first.</summary>
    public static IEnumerable<GoodRecord> ChoicesOf(MatchController match, int amount) => match.LastView?.SideOf(match.LocalSide)?.Goods is not { } goods ? []
        : MarketGood.AllOf(match).Select(good => good.Good).Where(good => goods[good.Id] >= amount).OrderByDescending(good => good.Price);

    protected override IEnumerable<EventRowText> RowsOf(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        if (mapEvent.Contest is not ShowInSecretView view || rules.Contest is not ShowInSecret show)
        {
            yield break;
        }

        foreach (SideView side in match.LastView!.Sides.Where(side => !side.IsDefeated))
        {
            ShownCrate crate = view.Crates.FirstOrDefault(each => each.Side == side.Side);
            bool hasShown = view.Crates.Any(each => each.Side == side.Side);
            yield return OfSide(side.Side, !hasShown ? "nothing yet" : crate.Good is DefinitionId good ? $"shows {match.Config.Goods.GetDisplayName(good)}" : "under a cloth", isStrong: hasShown);
        }

        if (input == null || view.Crates.Any(crate => crate.Side == match.LocalSide))
        {
            yield break;
        }

        foreach (GoodRecord good in ChoicesOf(match, show.Amount).Take(MostChoices))
        {
            DefinitionId id = good.Id;
            yield return OfGood(match, id, "normally", $"{good.Price}", button: new EventRowButton("Show", $"A selected Worker takes {show.Amount} there under a cloth. The first crate that arrives is the one you show.",
                () => input.DoAtEvent(new BringWork(id))));
        }
    }
}
