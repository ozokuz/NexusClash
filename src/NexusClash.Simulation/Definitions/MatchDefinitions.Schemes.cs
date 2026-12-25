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

            CheckEffects(card);
            bool isOnBuilding = card.Target is CardTargetKind.RivalBuilding or CardTargetKind.OwnBuilding;
            if (scheme.Tell switch
            {
                TellPlace.Building => !isOnBuilding,
                TellPlace.Hq => card.Target != CardTargetKind.RivalSide,
                TellPlace.News => card.EffectOf<SpreadFalseNews>() == null,
                _ => isOnBuilding,
            })
            {
                throw new ArgumentException($"The Tell of Scheme \"{card.Id}\" is where nobody can find it.");
            }
        }
    }

    /// <summary>Each effect needs a target it can work on, and numbers it can work with.</summary>
    private static void CheckEffects(CardRecord card)
    {
        foreach (CardEffect effect in card.Effects)
        {
            bool isSound = effect switch
            {
                StopWork or GuardBuilding => card.Target is CardTargetKind.RivalBuilding or CardTargetKind.OwnBuilding,
                MovePrice price => card.Target == CardTargetKind.Good && price is { PerMille: >= 100 and <= 10_000, AfterPerMille: >= 100 and <= 10_000 },
                MoveSharePrice shares => card.Target is CardTargetKind.RivalSide or CardTargetKind.OwnSide && shares.PerMille is >= 1 and <= 10_000,
                SpreadFalseNews news => card.Target == (news.Kind == FalseNewsKind.ShipComing ? CardTargetKind.Good : CardTargetKind.RivalSide),
                ReadBooks => card.Target == CardTargetKind.RivalSide,
                HideTrades hidden => card.Target == CardTargetKind.OwnSide && hidden is { Trades: > 0, TellSeconds: >= 0 },
                SlowSources slowed => card.Target == CardTargetKind.World && slowed is { Goods.Count: > 0, PerMille: >= 0 and < 1000 },
                WorkThroughShocks => card.Target == CardTargetKind.OwnBuilding,
                _ => true,
            };
            if (!isSound)
            {
                throw new ArgumentException($"Card \"{card.Id}\" can't do this to its target: {effect}.");
            }
        }
    }
}
