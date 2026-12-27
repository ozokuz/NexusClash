using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.MapEvents;

namespace NexusClash.Ui.Hud.Peoples;

/// <summary>Who speaks for whom at a settlement, what for, and what it takes to send somebody.</summary>
public sealed partial record PeopleRows
{
    private bool KnowsEnvoys => Match.ControlledSeat != null && Match.EffectOf<SendEnvoys>(Match.LocalSide) != null;

    private IEnumerable<PeopleRow> Envoys()
    {
        if (View.Envoy is EnvoyView envoy)
        {
            yield return new PeopleRow(
                new EventRowText("Envoy", $"{SideNames.Of(envoy.Side)}'s, who brought {envoy.Amount} {Match.Config.Goods.GetDisplayName(envoy.Good)}", envoy.FavoursLeft > 0 ? "can ask a favour" : string.Empty, Side: envoy.Side),
                "They like that Side a little more when it is about their flag. A richer gift from another sends the envoy home.");
        }

        foreach (FavourView favour in View.Favours)
        {
            yield return new PeopleRow(new EventRowText("Favour", PeopleText.Favour(favour), $"for {PeopleText.Cycles(favour.Cycles)}", Side: favour.For));
        }

        if (Input == null || !KnowsEnvoys)
        {
            yield break;
        }

        foreach (PeopleRow row in View.Envoy?.Side == Match.LocalSide ? Favours(Input, View.Envoy) : Gifts(Input, Match.EffectOf<SendEnvoys>(Match.LocalSide)!))
        {
            yield return row;
        }
    }

    private IEnumerable<PeopleRow> Favours(HumanPlayerInput input, EnvoyView envoy)
    {
        if (envoy.FavoursLeft == 0)
        {
            yield break;
        }

        yield return new PeopleRow(new EventRowText("Ask for", "shelter: in this cycle's Storm your Units are dry there", Button: new EventRowButton("Ask", "All your Units close to the settlement are dry until the Storm is over.", () => input.AskFavour(View, FavourKind.Shelter))));
        yield return new PeopleRow(new EventRowText("or", "a guide: you see who comes and goes at every settlement", Button: new EventRowButton("Ask", "You see what moves near all settlements in this Weather cycle and the next.", () => input.AskFavour(View, FavourKind.Guide))));
        foreach (LikingView rival in View.Likings.Where(liking => !Match.AreAllies(liking.Side, Match.LocalSide)))
        {
            string name = SideNames.Of(rival.Side);
            yield return new PeopleRow(new EventRowText("or", $"a gate that is shut to {name}", Side: rival.Side, Button: new EventRowButton(
                "Ask", $"They take nothing from {name} in this Weather cycle and the next, and like it no more for them.", () => input.AskFavour(View, FavourKind.Gate, rival.Side))));
        }
    }

    /// <summary>A row for each gift the Side has enough of, or one that says what it takes.</summary>
    private IEnumerable<PeopleRow> Gifts(HumanPlayerInput input, SendEnvoys rule)
    {
        int amount = System.Math.Max(rule.Gift, (View.Envoy?.Amount ?? 0) + 1);
        GoodAmounts? stock = Match.LastView?.SideOf(Match.LocalSide)?.Goods;
        DefinitionId[] goods = [.. rule.Goods.Where(good => stock is GoodAmounts held && held[good] >= amount)];
        if (goods.Length == 0)
        {
            yield return new PeopleRow(new EventRowText("Your envoy", $"needs a gift of {amount}: {string.Join(", ", rule.Goods.Where(good => Match.Definitions?.HasGood(good) == true).Select(good => Match.Config.Goods.GetDisplayName(good)))}"));
        }

        foreach (DefinitionId good in goods)
        {
            string name = Match.Config.Goods.GetDisplayName(good);
            yield return new PeopleRow(new EventRowText(good == goods[0] ? "Your envoy" : "or", $"takes them {amount} {name}", Icon: Match.Config.GetGoodDefinition(good)?.Icon, Button: new EventRowButton(
                "Send", $"The selected Worker who is nearest takes {amount} {name} there and stays, for as long as you give no other Order.", () => input.SendEnvoy(View, new GoodAmount(good, amount)),
                Own?.LastGift == good ? "They got that from you last time." : string.Empty)));
        }
    }
}
