using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.MapEvents;
using NexusClash.MapEvents.Contests;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The board of every contest in open country: the phase, its parts, what one can say, what Carts bring and how the Sides stand. The words are in the event's <see cref="FieldContestDefinition"/>.</summary>
public sealed partial class FieldBoard : RowsBoard
{
    protected override IEnumerable<EventRowText> RowsOf(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        if (mapEvent.Contest is not FieldView view || MatchConfig.FindMapEvent(mapEvent.Event)?.Contest is not FieldContestDefinition words)
        {
            yield break;
        }

        string phase = words.PhaseText(view.Phase);
        if (phase.Length > 0)
        {
            yield return new EventRowText("Now", phase, view.Seconds > 0 ? $"{view.Seconds / 60}:{view.Seconds % 60:00}" : string.Empty, IsStrong: true);
        }

        for (int i = 0; i < view.Parts.Count; i++)
        {
            if (words.IsListed(view.Parts[i], i))
            {
                yield return OfPart(mapEvent, view, i, words, match, input);
            }
        }

        foreach (EventRowText row in input == null ? [] : AnswersOf(mapEvent, view, words, match, input).Concat(words.TakesGoods && HasCarts(match) ? CartsOf(mapEvent, words, view, match, input) : []))
        {
            yield return row;
        }

        foreach (FieldSide side in view.Sides)
        {
            string renown = side.Renown == 0 ? string.Empty : $"{side.Renown:+0;-0} Renown";
            string said = words.SaidText(side.Said);
            yield return OfSide(side.Side, string.Join(", ", new[] { said, renown }.Where(text => text.Length > 0)), words.PointsText.Length > 0 ? $"{side.Score} {(side.Score == 1 && words.PointsText.EndsWith('s') ? words.PointsText[..^1] : words.PointsText)}" : string.Empty, isStrong: side.Renown > 0);
        }
    }

    /// <summary>Only who has a Cart is asked for some.</summary>
    private static bool HasCarts(MatchController match) => match.LastView?.Carts?.Carts.Any(cart => cart.Side == match.LocalSide) == true;

    private static EventRowText OfPart(MapEventView mapEvent, FieldView view, int number, FieldContestDefinition words, MatchController match, HumanPlayerInput? input)
    {
        FieldPart part = view.Parts[number];
        string text = words.PartText(part, number, match);
        string value = words.ValueText(part, number);
        bool isDone = words.IsDone(part, number);
        EventRowButton? button = null;
        if (input != null && words.TakesAt(number) && part.Good is DefinitionId wanted && !isDone)
        {
            string name = match.Config.Goods.GetDisplayName(wanted);
            button = new EventRowButton("Bring", $"The selected Workers carry {name} there from your nearest building that has some, trip after trip.", () => input.DoAtEvent(new BringWork(wanted, mapEvent.Id)));
        }
        else if (input != null && part.Good is DefinitionId left && words.FetchesAt(part, number, match.LocalSide))
        {
            button = new EventRowButton("Fetch", $"The selected Workers go there and carry home the {match.Config.Goods.GetDisplayName(left)} that is yours.", () => input.DoAtEvent(new FetchWork(number, left) { At = mapEvent.Id }));
        }
        else if (input != null && words.DoesAt(number))
        {
            button = new EventRowButton("Send", $"The selected Units go there and {words.Does}.", () => input.DoAtEvent(new AttendWork(number, words.Does, TakesFighters: true) { At = mapEvent.Id }));
        }

        return new EventRowText(words.PartName(part, number, view.Parts.Count, match), text, value, part.Good is DefinitionId good ? match.Config.GetGoodDefinition(good)?.Icon : null, part.Side, isDone, button);
    }

    private static IEnumerable<EventRowText> AnswersOf(MapEventView mapEvent, FieldView view, FieldContestDefinition words, MatchController match, HumanPlayerInput input)
    {
        string Filled(string text) => DataText.Fill(text, words, prizePerMille: match.Config.PrizePerMille);
        return words.AnswersFor(view, match).Select(answer => new EventRowText(Filled(answer.Title), Filled(answer.Text), Button: new EventRowButton(
            answer.Button, Filled(answer.Hint), () => input.AnswerAtEvent(mapEvent.Id, answer))));
    }

    /// <summary>A row for each Good that a road could bring: one more Cart with each press, and none any more after the last.</summary>
    private static IEnumerable<EventRowText> CartsOf(MapEventView mapEvent, FieldContestDefinition words, FieldView view, MatchController match, HumanPlayerInput input)
    {
        int most = match.Definitions?.ModeOrDefault(match.Config.Mode).Events?.Open?.MostCarts ?? 0;
        foreach (DefinitionId good in view.Parts.Where((part, number) => part.Good != null && words.TakesAt(number) && (part.Most == 0 || part.Count < part.Most)).Select(part => part.Good!.Value).Distinct())
        {
            EventCartsView own = match.LastView!.Events!.Open!.Carts.FirstOrDefault(carts => carts.Side == match.LocalSide && carts.Event == mapEvent.Id && carts.Good == good);
            int more = own.Count < most ? own.Count + 1 : 0;
            string name = match.Config.Goods.GetDisplayName(good);
            yield return new EventRowText("Carts", own.Count == 0 ? $"none bring {name}" : $"{own.Count} bring {name}", Button: new EventRowButton(
                more > 0 ? "Add" : "Stop", $"Your Carts drive {name} there by road, one more with each press, from a Depot or HQ, for as long as it is wanted. At most {most} at once; another press then calls them off.",
                () => input.SendCartsToEvent(mapEvent.Id, good, more)));
        }
    }
}
