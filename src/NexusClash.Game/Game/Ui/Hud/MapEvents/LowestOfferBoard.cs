using System;
using System.Collections.Generic;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The board of a <see cref="LowestOffer"/>: who asks for least and how long that can still change, how much of each wanted Good is there, and the player's own offer.</summary>
public sealed partial class LowestOfferBoard : RowsBoard
{
    [Export] private BidRow _bid = null!;

    public BidRow Bid => _bid;

    public override void Show(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        base.Show(mapEvent, rules, match, input);
        var view = mapEvent.Contest as LowestOfferView;
        UiKit.SetActive(_bid, input != null && view is { IsDelivering: false });
        if (input != null && view is { IsDelivering: false })
        {
            int most = (int)Math.Max(1L, view.MostNext.Whole);
            bool leads = view.Side is SideId side && match.TeamOf(side) == match.TeamOf(match.LocalSide);
            _bid.Show(new BidTerms("Ask for", 1, most, most, "Offer", $"You do it all for this many Credits. Everybody sees it. The next offer has to be {CreditsText.Whole(view.MostNext)} or less.",
                leads ? "Your Team asks for the least now." : string.Empty, input.BidAtEvent));
        }
    }

    protected override IEnumerable<EventRowText> RowsOf(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        if (mapEvent.Contest is not LowestOfferView view)
        {
            yield break;
        }

        string clock = $"{view.SecondsLeft / 60}:{view.SecondsLeft % 60:00}";
        yield return view.Side is not SideId side ? new EventRowText("No offer yet", $"offers end in {clock}", $"at most {CreditsText.Whole(view.MostNext)}")
            : OfSide(side, view.IsDelivering ? $"has {clock} to bring it" : $"asks for least, for {clock}", CreditsText.Whole(view.Price), isStrong: true);
        bool isOurs = view.IsDelivering && view.Side is SideId winner && match.TeamOf(winner) == match.TeamOf(match.LocalSide);
        foreach (WantedView want in view.Wants)
        {
            DefinitionId good = want.Good;
            bool isDone = want.Brought >= want.Amount;
            yield return OfGood(match, good, isDone ? "all there" : string.Empty, view.IsDelivering ? $"{want.Brought}/{want.Amount}" : $"{want.Amount}", isStrong: isDone,
                button: input == null || !isOurs || isDone ? null
                    : new EventRowButton("Send", "The selected Workers carry it there from your Stockpile, trip after trip. A right-click on the table does the same for what is missing.", () => input.DoAtEvent(new BringWork(good))));
        }
    }
}
