using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>The technologies of Match modes and Factions, and the buildings to study them in.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateResearch(MatchModeRecord mode)
    {
        if (mode.Research is not ResearchRecord research)
        {
            return;
        }

        string owner = $"The research of Match mode \"{mode.Id}\"";
        if (mode.Stores == null || mode.Tiers is not TiersRecord tiers || research.AnnouncedFromTier < 0)
        {
            throw new ArgumentException($"{owner} needs Tiers, and trays for what is used up.");
        }

        foreach (FactionRecord faction in Factions)
        {
            string both = $"{owner} for Faction \"{faction.Id}\"";
            TechnologyRecord[] all = [.. research.Technologies, .. faction.Technologies];
            if (all.Length > TechnologySet.Most || all.Select(technology => technology.Id).Distinct().Count() != all.Length)
            {
                throw new ArgumentException($"{both} has more than {TechnologySet.Most} technologies, or two with one id.");
            }

            HashSet<DefinitionId> before = [];
            foreach (TechnologyRecord technology in all)
            {
                ValidateTechnology(technology, all, before, tiers, both);
                before.Add(technology.Id);
            }

            FactionPlace[] places = [.. faction.Technologies.Select(own => own.Place)];
            if (research.Technologies.Any(shared => shared.Place != FactionPlace.None || shared.Swaps != null)
                || places.Contains(FactionPlace.None) || places.Distinct().Count() != places.Length
                || faction.Technologies.Any(own => (own.Place == FactionPlace.Swap) != (own.Swaps != null) || (own.Swaps is DefinitionId swapped && research.Technologies.All(shared => shared.Id != swapped))))
            {
                throw new ArgumentException($"{both} has a technology without a place of its own, two in one place, or a Swap for none of everybody's.");
            }
        }
    }

    private void ValidateTechnology(TechnologyRecord technology, TechnologyRecord[] all, HashSet<DefinitionId> before, TiersRecord tiers, string owner)
    {
        string named = $"{owner} has \"{technology.Id}\"";
        if (!Enum.IsDefined(technology.Branch) || technology.Tier < 0 || technology.Tier >= tiers.Steps.Count || technology.Knowledge <= 0 || technology.Effects.Count == 0)
        {
            throw new ArgumentException($"{named} in no branch or Tier, for no Knowledge, or without an effect.");
        }

        if (!technology.Needs.All(before.Contains))
        {
            throw new ArgumentException($"{named}, which needs one that isn't listed before it.");
        }

        if (technology.ForkPartner is DefinitionId partner && !all.Any(other => other.Id == partner && other.Id != technology.Id && other.ForkPartner == technology.Id))
        {
            throw new ArgumentException($"{named} at a fork with \"{partner}\", which doesn't say so too.");
        }

        RequireGoods(technology.Goods, named);
        foreach (CardEffect effect in technology.Effects)
        {
            effect.RequireSane(named, CardTargetKind.OwnSide);
            RequireOpenable(effect is OpenContent open ? open.Content : [], named);
        }
    }

    private static void ValidateStudy(BuildingRecord building)
    {
        if (building.Study is StudyRecord study && (!(study.KnowledgePerMinute > 0f) || building.IsAutomaticFactory || building.IsProductionBuilding || building.DepotRoom > 0))
        {
            throw new ArgumentException($"building \"{building.Id}\" gives no Knowledge to those who study in it, or makes or stores something as well.");
        }
    }

    private static IEnumerable<GoodAmount> GoodsStudied(ResearchRecord? research, FactionRecord faction) =>
        research == null ? [] : research.Technologies.Concat(faction.Technologies).SelectMany(technology => technology.Goods);

    /// <summary><paramref name="technologies"/> opening only what a match holds. One that would open nothing else stays, as the others keep their numbers, but is of no use there.</summary>
    private static ValueList<TechnologyRecord> TrimTechnologies(ValueList<TechnologyRecord> technologies, Func<DefinitionId, bool> isHeld) =>
    [
        .. technologies.Select(technology => technology with
        {
            Effects = [.. technology.Effects.Select(effect => effect is OpenContent open ? new OpenContent([.. open.Content.Where(isHeld)]) : effect)],
        }),
    ];

    private static ValueList<TechnologyRecord> WithGoodsIn(ValueList<TechnologyRecord> technologies, ValueList<CostSwap> swaps) =>
        [.. technologies.Select(technology => technology with { Goods = CostSwap.In(technology.Goods, swaps) })];
}
