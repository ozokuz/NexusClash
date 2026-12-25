using System;
using System.Collections.Generic;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what a Match mode says about cards and the Back Market.</summary>
public sealed partial class MatchDefinitions
{
    private static void ValidateSchemes(MatchModeRecord mode)
    {
        if (mode.Economy?.Schemes is not SchemesRecord schemes)
        {
            return;
        }

        if (schemes.Offers < 1 || schemes.MostHeld < 1 || schemes.RefillSeconds < 0 || schemes.RichestPerMille < 0 || schemes.PoorestPerMille < 0
            || schemes.BuildingRestSeconds < 0 || schemes.SameSchemeRestSeconds < 0 || schemes.Catalogue.Count == 0)
        {
            throw new ArgumentException($"the Back Market of Match mode \"{mode.Id}\" has a number that makes no sense, or nothing to sell.");
        }

        HashSet<DefinitionId> named = [];
        foreach (SchemeRecord scheme in schemes.Catalogue)
        {
            CardRecord card = scheme.Card;
            if (!named.Add(card.Id) || scheme.Credits < 1 || scheme.BuyOffCredits < 0 || card.NoticeSeconds < 0 || card.Seconds < 0 || card.Effects.Count == 0 || !Enum.IsDefined(card.Target))
            {
                throw new ArgumentException($"Scheme \"{card.Id}\" of Match mode \"{mode.Id}\" is there twice, does nothing or has a number that makes no sense.");
            }

            if (card.Seconds == 0 && card.EffectOf<StopWork>() != null)
            {
                throw new ArgumentException($"Scheme \"{card.Id}\" would stop a building for good.");
            }
        }
    }
}
