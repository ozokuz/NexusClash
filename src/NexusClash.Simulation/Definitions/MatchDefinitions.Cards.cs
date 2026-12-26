using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what holds for every card, whatever it came from.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>Refuses two cards with one id among those of <paramref name="mode"/> and of every Environment: they are all looked up by it in one place.</summary>
    private void RequireCardNamesApart(MatchModeRecord mode)
    {
        if (mode.Economy is not EconomyRecord economy)
        {
            return;
        }

        HashSet<DefinitionId> named = [];
        IEnumerable<CardRecord> cards = (economy.Schemes?.Catalogue ?? []).Select(scheme => scheme.Card)
            .Concat(economy.Patents?.Catalogue ?? [])
            .Concat(economy.Shocks is ShocksRecord shocks ? [shocks.Cover] : [])
            .Concat(Environments.SelectMany(environment => environment.Shocks).SelectMany(shock => shock.AllCards()).Select(each => each.Card))
            .Concat((mode.Events?.Catalogue ?? []).SelectMany(each => each.Rewards.Concat(each.Unanswered)).SelectMany(effect => effect.Cards))
            .Concat((mode.Glades?.Catalogue ?? []).SelectMany(glade => glade.AllEffects).SelectMany(effect => effect.Cards));
        foreach (CardRecord card in cards)
        {
            if (!named.Add(card.Id))
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" and the Environments have two cards named \"{card.Id}\".");
            }
        }
    }
}
