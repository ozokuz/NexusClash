using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.MapEvents;
using NexusClash.MapEvents.Contests;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The board of a <see cref="SealedBid"/>: a row for each test with what it said and which rivals did it, one for each thing the lot can be, and the player's hidden bid.</summary>
public sealed partial class SealedBidBoard : RowsBoard
{
    [Export] private BidRow _bid = null!;

    public BidRow Bid => _bid;

    public override void Show(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        base.Show(mapEvent, rules, match, input);
        UiKit.SetActive(_bid, input != null);
        if (input == null || mapEvent.Contest is not SealedBidView view || rules.Contest is not SealedBid sealedBid)
        {
            return;
        }

        BidView own = view.Bids.FirstOrDefault(bid => bid.Side == match.LocalSide);
        bool hasBid = view.Bids.Any(bid => bid.Side == match.LocalSide);
        int has = (int)Math.Max(0L, match.LastView?.SideOf(match.LocalSide)?.Books?.Credits.Whole ?? 0L);
        string partner = view.Bids.Where(bid => bid.Side != match.LocalSide).Select(bid => $", {SideNames.Of(bid.Side)} {CreditsText.Whole(bid.Price)}").FirstOrDefault() ?? string.Empty;
        _bid.Show(new BidTerms(
            hasBid ? $"You bid {CreditsText.Whole(own.Price)}{partner}" : $"No bid yet{partner}", 0, has, hasBid ? (int)own.Price.Whole : Math.Min(has, Math.Max(sealedBid.LeastBid, 100)), "Bid",
            $"Only your Team sees it. You can change it until the end, and 0 takes it back. If you don't win you still pay half. At least {sealedBid.LeastBid} Credits.",
            view.IsThere ? string.Empty : "A Worker of yours has to stand at the crate.", input.BidAtEvent));
    }

    protected override IEnumerable<EventRowText> RowsOf(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        if (mapEvent.Contest is not SealedBidView view || rules.Contest is not SealedBid sealedBid || MatchConfig.FindMapEvent(mapEvent.Event)?.Contest is not SealedBidDefinition words)
        {
            yield break;
        }

        SideId own = match.LocalSide;
        for (int i = 0; i < sealedBid.Tests; i++)
        {
            int test = i;
            TestView[] done = [.. view.Tests.Where(each => each.Test == test)];
            bool? says = done.Select(each => each.Says).FirstOrDefault(each => each != null);
            int seconds = done.Where(each => match.TeamOf(each.Side) == match.TeamOf(own)).Select(each => each.Seconds).DefaultIfEmpty().Max();
            string rivals = string.Join(", ", done.Where(each => each.Seconds >= sealedBid.TestSeconds && match.TeamOf(each.Side) != match.TeamOf(own)).Select(each => SideNames.Of(each.Side)));
            string text = says is bool yes ? $"It {(yes ? words.Yes[test] : words.No[test])}." : seconds > 0 ? $"{seconds} of {sealedBid.TestSeconds} s" : $"takes {sealedBid.TestSeconds} s";
            yield return new EventRowText(words.TestNames[test], text, rivals.Length > 0 ? $"done: {rivals}" : string.Empty, IsStrong: says != null,
                Button: input == null ? null : new EventRowButton("Send", $"The selected Workers go there and stay. Your Side does one test at a time. Everybody sees that you did it, but not what it said.",
                    () => input.DoAtEvent(new AttendWork(test, string.Empty))));
        }

        foreach (LotContent content in sealedBid.Contents)
        {
            string signs = string.Join(", ", Enumerable.Range(0, sealedBid.Tests).Where(content.Shows).Select(test => words.Yes[test]));
            bool isRight = view.Content is int known && sealedBid.Contents[known] == content;
            yield return OfGood(match, content.Good, signs, isRight ? $"{content.Amount} inside" : $"{content.Amount}", isRight) with { IsDim = !view.CanBe(content) || (view.Content != null && !isRight) };
        }
    }
}
