using System.Collections.Generic;
using System.Linq;
using NexusClash.MapEvents;
using NexusClash.MapEvents.Contests;
using NexusClash.Match;
using NexusClash.Peoples;
using NexusClash.Peoples.Wishes;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.MapEvents;

namespace NexusClash.Ui.Hud.Peoples;

/// <summary>A line about a people, and what a tooltip says besides.</summary>
public sealed record PeopleRow(EventRowText Text, string Tip = "");

/// <summary>All there is to read and to do about one neutral people. It goes by what its view has and by its texts, never by which people it is.</summary>
/// <param name="Input">Null for a viewer who can't give Orders.</param>
public sealed partial record PeopleRows(PeopleView View, NeutralPeopleDefinition Words, PeoplesRecord Rules, MatchController Match, HumanPlayerInput? Input)
{
    private LikingView? Own => View.Likings.FirstOrDefault(liking => liking.Side == Match.LocalSide && Match.ControlledSeat != null);

    public IEnumerable<PeopleRow> All() => [FlagRow(), .. Wishes(), .. Gifts(), .. Matters(), .. Envoys(), .. Sides(), .. Renown()];

    private PeopleRow FlagRow() => new(View.Flag is SideId holder
        ? new EventRowText("Flag", $"{SideNames.Of(holder)}'s, which is worth {Rules.FlagRenown} Renown while it flies", Side: holder, IsStrong: true)
        : new EventRowText("Flag", $"Nobody's. They fly the flag of whom they like best, from a liking of {Rules.FlagLiking} on. It is worth {Rules.FlagRenown} Renown"));

    private IEnumerable<PeopleRow> Wishes()
    {
        for (int i = 0; i < Words.Wishes.Length; i++)
        {
            PeopleWishDefinition wish = Words.Wishes[i];
            WishProgress? progress = Own is { } own && i < own.Wishes.Count ? own.Wishes[i] : null;
            yield return new PeopleRow(new EventRowText(i == 0 ? "They want" : "and", Words.Fill(wish.Text), progress is WishProgress known ? Value(known) : string.Empty, IsStrong: progress?.IsMet == true));
            if (Input != null && wish is BringGoodsDefinition bring && progress?.IsMet != true)
            {
                foreach (string good in bring.AnyOf)
                {
                    yield return BringRow(new DefinitionId(good), Input);
                    if (CartsRow(new DefinitionId(good), Input) is PeopleRow carts)
                    {
                        yield return carts;
                    }
                }
            }
        }
    }

    private static string Value(WishProgress progress) => progress.Want > 0 ? $"{progress.Have}/{progress.Want}" : progress.IsMet ? "kept" : progress.Have > 0 ? $"{progress.Have} there" : "no";

    private PeopleRow BringRow(DefinitionId good, HumanPlayerInput input)
    {
        string name = Match.Config.Goods.GetDisplayName(good);
        return new PeopleRow(new EventRowText(name, "by hand", Icon: Match.Config.GetGoodDefinition(good)?.Icon, Button: new EventRowButton(
            "Bring", $"The selected Workers carry {name} there from your nearest building that has some, trip after trip.", () => input.DoAtEvent(new BringWork(good, View.Id)))));
    }

    /// <summary>Only for who has a Cart.</summary>
    private PeopleRow? CartsRow(DefinitionId good, HumanPlayerInput input)
    {
        if (Match.LastView is not MatchView view || view.Carts?.Carts.Any(cart => cart.Side == Match.LocalSide) != true)
        {
            return null;
        }

        int most = Match.Definitions?.ModeOrDefault(Match.Config.Mode).Events?.Open?.MostCarts ?? 0;
        int count = view.Events?.Open?.Carts.FirstOrDefault(carts => carts.Side == Match.LocalSide && carts.Event == View.Id && carts.Good == good).Count ?? 0;
        int next = count < most ? count + 1 : 0;
        string name = Match.Config.Goods.GetDisplayName(good);
        return new PeopleRow(new EventRowText("Carts", count == 0 ? $"none bring {name}" : $"{count} bring {name}", Button: new EventRowButton(
            next > 0 ? "Add" : "Stop", $"Your Carts drive {name} there by road, one more with each press, from a Depot or HQ, for as long as it is wanted. At most {most} at once; another press then calls them off.",
            () => input.SendCartsToEvent(View.Id, good, next))));
    }

    private IEnumerable<PeopleRow> Gifts()
    {
        float nothingFor = Match.LastView?.Events?.Open?.NobodyComesFor ?? 0f;
        IEnumerable<PeopleRow> gifts = Words.Gifts.Select((gift, i) => new PeopleRow(new EventRowText(i == 0 ? "They give" : "and", Words.Fill(gift.Text), IsDim: View.Flag == null || nothingFor > 0f)));
        return nothingFor > 0f ? gifts.Append(new PeopleRow(new EventRowText("but", "nothing for now: word got around, and nobody comes or gives", PeopleText.Clock(nothingFor), IsStrong: true))) : gifts;
    }

    /// <summary>What is going on there now.</summary>
    private IEnumerable<PeopleRow> Matters()
    {
        if (View.Foreseen is DefinitionId next)
        {
            yield return new PeopleRow(new EventRowText("They saw", $"{MatchConfig.GetMapEventDisplayName(next)} comes after the next Map event", IsStrong: true));
        }

        if (View.River is RiverView river)
        {
            yield return new PeopleRow(new EventRowText("The river", river.IsBack ? "It is back, until this Storm is over" : river.CameIn > 0 ? $"It came in Storm {river.CameIn} and is gone for good"
                : river.ComesIn > 0 ? $"It comes back in Storm {river.ComesIn}" : "Nobody knows in which Storm it comes back", IsStrong: river.IsBack || river.ComesIn > 0));
        }

        foreach (PeopleRow row in (View.Truce is TruceView truce ? Truce(truce) : []).Concat(View.Stage is StageView stage ? Stage(stage) : []).Concat(View.Court is CourtView court ? Court(court) : []))
        {
            yield return row;
        }
    }

    private IEnumerable<PeopleRow> Truce(TruceView truce)
    {
        if (truce.Place != null)
        {
            yield return new PeopleRow(new EventRowText("They sit", truce.ComesIn > 0f ? "They are on their way" : "Nobody fights round them", PeopleText.Clock(truce.ComesIn > 0f ? truce.ComesIn : truce.LeavesIn), IsStrong: true));
        }
        else if (truce.IsReady && View.Flag is SideId holder)
        {
            yield return new PeopleRow(new EventRowText("Ready", $"They would stand up for {SideNames.Of(holder)}, once", Side: holder, Button: Input != null && holder == Match.LocalSide
                ? Asking("Send", "Click the place where they shall sit down.", "send them to sit down there") : null));
        }
    }

    private IEnumerable<PeopleRow> Stage(StageView stage)
    {
        if (stage.Host is SideId host)
        {
            string crowd = stage.Wanted > 0 ? $"{stage.Crowd}/{stage.Wanted} watch" : string.Empty;
            yield return new PeopleRow(new EventRowText("Plays for", $"{SideNames.Of(host)}{(stage.IsShow ? ", now" : string.Empty)}. They leave in {PeopleText.Cycles(stage.CyclesLeft)}", crowd, Side: host, IsStrong: stage.IsShow));
        }
        else if (Input != null)
        {
            bool waits = stage.Last == Match.LocalSide;
            yield return new PeopleRow(new EventRowText("Free", "They would come to a town that invites them", Button: Asking("Invite", "Click free ground in your town.", "have them move in there") with
            {
                Why = waits ? "They were with you just now. Others may ask first until the next cycle." : string.Empty,
            }));
        }
    }

    private EventRowButton Asking(string button, string body, string hint) =>
        new(button, body, () => Input!.AnswerAtEvent(View.Id, new FieldAnswerDefinition { Text = hint, Button = button, NeedsPlace = true }));

    private IEnumerable<PeopleRow> Court(CourtView court)
    {
        foreach (CaseView each in court.Cases)
        {
            bool isBlamed = each.Case.Offence.By == Match.LocalSide && Match.ControlledSeat != null;
            bool isOwn = each.Case.By == Match.LocalSide && Match.ControlledSeat != null;
            string price = $"{each.Case.Offence.Amount} {Match.Config.Goods.GetDisplayName(each.Case.Offence.Good)}";
            EventRowButton? button = Input == null ? null
                : isBlamed ? new EventRowButton("Settle", $"You pay {price} to {SideNames.Of(each.Case.By)} at once, and there is no verdict.", () => Say(CourtAnswer.Settle(each.Case.Id)))
                : isOwn ? new EventRowButton("Withdraw", "You take your complaint back, and nobody pays.", () => Say(CourtAnswer.Withdraw(each.Case.Id))) : null;
            yield return new PeopleRow(new EventRowText("Case", $"{SideNames.Of(each.Case.By)} says {SideNames.Of(each.Case.Offence.By)} {PeopleText.Offence(each.Case.Offence, Match.Config)}", $"in {PeopleText.Cycles(each.Cycles)}", Side: each.Case.Offence.By, Button: button));
        }

        foreach (CourtDebt debt in court.Debts)
        {
            yield return new PeopleRow(new EventRowText("Owes", $"{SideNames.Of(debt.From)} owes {SideNames.Of(debt.To)} {debt.Amount} {Match.Config.Goods.GetDisplayName(debt.Good)}", Side: debt.From));
        }

        foreach (Offence offence in court.Offences)
        {
            yield return new PeopleRow(new EventRowText("Offence", $"{SideNames.Of(offence.By)} {PeopleText.Offence(offence, Match.Config)} in cycle {offence.Cycle}", Side: offence.By, Button: Input == null ? null
                : new EventRowButton("Complain", "They hear one complaint from you in a cycle, after you brought what they ask for.", () => Say(CourtAnswer.Complain(offence.By, offence.Kind)))));
        }
    }

    private void Say(int answer) => Input!.AnswerAtEvent(View.Id, new FieldAnswerDefinition { Value = answer });

    private IEnumerable<PeopleRow> Sides()
    {
        foreach (LikingView liking in View.Likings)
        {
            bool isOwn = ReferenceEquals(liking, Own);
            string why = liking.Notes.Count == 0 ? string.Empty : $". {PeopleText.Why(liking.Notes[^1], Words, isOwn)}";
            yield return new PeopleRow(
                new EventRowText(SideNames.Of(liking.Side), $"{PeopleText.Feeling(liking, Rules.FlagLiking)}{why}", $"{liking.Liking}/{Rules.MostLiking}", Side: liking.Side, IsStrong: isOwn),
                PeopleText.History(liking, Words, isOwn));
        }
    }

    /// <summary>What everybody has of it, where a match can be won by it. It is the same for every people.</summary>
    private IEnumerable<PeopleRow> Renown()
    {
        if (Rules.Victory is not RenownVictoryRecord rule || Match.LastView?.Events?.Open is not OpenCountryView open)
        {
            yield break;
        }

        string why = $"Whoever has {rule.Renown} Renown or more, and more than every rival, for {(rule.Cycles == 1 ? "one whole Weather cycle" : $"{rule.Cycles} whole Weather cycles")} wins the match. It comes from flags and from Map events.";
        for (int i = 0; i < open.Renown.Count; i++)
        {
            var side = (SideId)i;
            int winsIn = i < open.WinsIn.Count ? open.WinsIn[i] : 0;
            yield return new PeopleRow(new EventRowText(i == 0 ? "Renown" : string.Empty, winsIn > 0 ? $"{SideNames.Of(side)} wins {PeopleText.WinsAt(winsIn)}" : SideNames.Of(side), $"{open.Renown[i]}/{rule.Renown}", Side: side, IsStrong: winsIn > 0), why);
        }
    }
}
