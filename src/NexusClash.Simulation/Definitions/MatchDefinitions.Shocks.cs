using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks the shocks of the Environments and the rules a Match mode has for them.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>How much earlier than everybody the building that shows forecasts the earliest does so, in seconds; 0 without one.</summary>
    public int EarliestForecastSeconds => Buildings.Count == 0 ? 0 : Buildings.Max(building => building.ForecastSeconds);

    private void ValidateShockRules(MatchModeRecord mode)
    {
        if (mode.Economy?.Shocks is not ShocksRecord rules)
        {
            return;
        }

        if (!rules.Times.IsSound || rules.HardPerMille is < 0 or > 1000 || rules.ReadCredits < 0 || rules.ClearBeforeBellSeconds < 0 || rules.CoverPrices.Count == 0
            || rules.CoverPrices.Any(price => price.Amount < 1) || rules.Times.FirstAtSeconds < rules.Times.NoticeSeconds + EarliestForecastSeconds
            || rules.Times.EverySeconds <= rules.Times.NoticeSeconds + EarliestForecastSeconds)
        {
            throw new ArgumentException($"the shocks of Match mode \"{mode.Id}\" have a number that makes no sense, or come before anybody can be told.");
        }

        if (rules.Cover.Target != CardTargetKind.OwnBuilding || rules.Cover.EffectOf<WorkThroughShocks>() == null || rules.Cover.NoticeSeconds != 0 || rules.Cover.Seconds != 0)
        {
            throw new ArgumentException($"the Cover of Match mode \"{mode.Id}\" has to keep a building at work from the start until the shock is over.");
        }

        foreach (EnvironmentRecord environment in Environments)
        {
            if (environment.Shocks.SelectMany(shock => shock.AllCards()).Any(card => card.Card.Id == rules.Cover.Id || mode.Economy.Schemes?.Find(card.Card.Id) != null))
            {
                throw new ArgumentException($"Environment \"{environment.Id}\" has a shock with a card that Match mode \"{mode.Id}\" has under the same id.");
            }

            foreach (ShockRecord shock in environment.Shocks)
            {
                if (shock.AllCards().Any(card => card.Card.NoticeSeconds + card.Card.Seconds > rules.Times.StaySeconds))
                {
                    throw new ArgumentException($"Shock \"{shock.Id}\" has a card that works longer than shocks last in Match mode \"{mode.Id}\".");
                }
            }
        }
    }

    private static void ValidateShocks(EnvironmentRecord environment)
    {
        HashSet<DefinitionId> named = [];
        foreach (ShockRecord shock in environment.Shocks)
        {
            if (!named.Add(shock.Id) || shock.Mild.Count == 0 || shock.Hard.Count == 0)
            {
                throw new ArgumentException($"Shock \"{shock.Id}\" of Environment \"{environment.Id}\" is there twice, or does nothing when it is mild or hard.");
            }

            foreach (ShockCardRecord each in shock.AllCards())
            {
                CardRecord card = each.Card;
                if (!named.Add(card.Id) || card.Effects.Count == 0 || card.Seconds < 1 || card.NoticeSeconds < 0 || card.AfterSeconds < 0
                    || card.Target != (each.Goods.Count > 0 ? CardTargetKind.Good : CardTargetKind.World))
                {
                    throw new ArgumentException($"Card \"{card.Id}\" of shock \"{shock.Id}\" is there twice, does nothing, never ends, or is on neither the world nor a Good.");
                }

                RequireSaneEffects(card);
            }
        }
    }
}
