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
            if (!named.Add(card.Id) || scheme.Credits < 1 || scheme.BuyOffCredits < 0 || card.NoticeSeconds < 0 || card.Seconds < 0 || card.AfterSeconds < 0 || scheme.OpenBooksSeconds < 0 || !Enum.IsDefined(scheme.Tell) || card.Effects.Count == 0 || !Enum.IsDefined(card.Target))
            {
                throw new ArgumentException($"Scheme \"{card.Id}\" of Match mode \"{mode.Id}\" is there twice, does nothing or has a number that makes no sense.");
            }

            if (card.Seconds == 0 && card.EffectOf<GuardBuilding>() == null && card.EffectOf<HideTrades>() == null)
            {
                throw new ArgumentException($"Scheme \"{card.Id}\" would hurt its target for good.");
            }

            if (card.NoticeSeconds == 0 && card.EffectOf<TakeHeldScheme>() != null)
            {
                throw new ArgumentException($"Scheme \"{card.Id}\" would take what its victim holds before that can use it.");
            }

            RequireSaneEffects(card);
            bool isOnBuilding = card.Target is CardTargetKind.RivalBuilding or CardTargetKind.OwnBuilding or CardTargetKind.RivalPlace;
            if (scheme.Tell switch
            {
                TellPlace.Building => !isOnBuilding,
                TellPlace.Hq => card.Target != CardTargetKind.RivalSide,
                TellPlace.Ground => card.Target != CardTargetKind.Ground,
                TellPlace.None => card.Target is not (CardTargetKind.OwnBuilding or CardTargetKind.OwnSide or CardTargetKind.AnySide),
                TellPlace.News => card.EffectOf<SpreadFalseNews>() == null,
                _ => isOnBuilding || card.Target == CardTargetKind.Ground,
            })
            {
                throw new ArgumentException($"The Tell of Scheme \"{card.Id}\" is where nobody can find it.");
            }
        }

        RequireNoPaidAccidents(schemes);
    }

    /// <summary>
    /// Refuses an insurance that pays more than it and the cheapest Scheme to close a building cost together. Two players could agree on an accident as often as the stall has both, and make Credits out of nothing. Either may be the
    /// one that pays least when it buys.
    /// </summary>
    private static void RequireNoPaidAccidents(SchemesRecord schemes)
    {
        foreach (SchemeRecord insurance in schemes.Catalogue)
        {
            foreach (SchemeRecord closing in schemes.Catalogue)
            {
                if (insurance.Card.EffectOf<InsureClosings>() is InsureClosings paid && closing.Card.Target == CardTargetKind.RivalBuilding && closing.Card.EffectOf<StopWork>() != null
                    && paid.Credits * 1000L > (insurance.Credits + closing.Credits) * (long)SimMath.Min(1000, schemes.PoorestPerMille))
                {
                    throw new ArgumentException($"Scheme \"{insurance.Id}\" pays more than it and \"{closing.Id}\" cost together.");
                }
            }
        }
    }

    private static void RequireSaneEffects(CardRecord card)
    {
        foreach (CardEffect effect in card.Effects)
        {
            effect.RequireSane($"Card \"{card.Id}\"", card.Target);
        }
    }
}
