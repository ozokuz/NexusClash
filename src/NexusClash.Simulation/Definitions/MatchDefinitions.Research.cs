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
        if (research.Samples is SampleRecord samples)
        {
            RequireGood(samples.Good, owner);
            if (samples.Knowledge <= 0 || samples.Room <= 0)
            {
                throw new ArgumentException($"{owner} has samples that are worth nothing or fit nowhere.");
            }
        }

        if (mode.Stores == null || mode.Tiers == null || research.AnnouncedFromTier < 0)
        {
            throw new ArgumentException($"{owner} needs Tiers, and trays for what is used up.");
        }

        if (research.Hearsay is HearsayRecord hearsay && (hearsay.Seconds <= 0 || hearsay.Sides <= 0 || hearsay.PerMille <= 0 || hearsay.PerMille * hearsay.Sides >= 1000)
            || research.OldAfterTiers < 0 || (research.OldAfterTiers > 0 && research.OldSpeedPerMille <= 1000))
        {
            throw new ArgumentException($"{owner} makes nothing cheaper by Hearsay, or gives it away, or is no faster with what is old.");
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
                ValidateTechnology(technology, all, before, mode, both);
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

    private void ValidateTechnology(TechnologyRecord technology, TechnologyRecord[] all, HashSet<DefinitionId> before, MatchModeRecord mode, string owner)
    {
        string named = $"{owner} has \"{technology.Id}\"";
        if (!Enum.IsDefined(technology.Branch) || technology.Tier < 0 || technology.Tier >= mode.Tiers!.Steps.Count || technology.Knowledge is <= 0 or > ushort.MaxValue || technology.Effects.Count == 0)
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

        if (technology.Breakthrough.Count > 0 && ((mode.Research!.BreakthroughPerMille is <= 0 or >= 1000) || !technology.Breakthrough.All(IsSane)))
        {
            throw new ArgumentException($"{named} with a Breakthrough that makes nothing cheaper, or a deed without a kind, an amount or a time that make sense.");
        }

        RequireGoods(technology.Goods, named);
        foreach (CardEffect effect in technology.Effects)
        {
            effect.RequireSane(named, CardTargetKind.OwnSide);
            RequireOpenable(effect is OpenContent open ? open.Content : [], named);
        }
    }

    /// <summary>A Good it names may be missing here: then the match has none of it, and nobody can do that there.</summary>
    private static bool IsSane(DeedRecord deed) =>
        deed.Kind != DeedKind.None && Enum.IsDefined(deed.Kind) && Enum.IsDefined(deed.Tally) && Enum.IsDefined(deed.Span) && deed is { Amount: > 0, Goal: <= ushort.MaxValue } && deed.SecondsApart >= 0
        && (deed.Seconds > 0) == (deed.Span is DeedSpan.Within or DeedSpan.Held);

    private void ValidateStudy(BuildingRecord building)
    {
        string named = $"building \"{building.Id}\"";
        if (building is { Sky: { OmenKnowledge: < 0 } or { StormKnowledge: < 0 } or { HitPerMille: < 0 or > 1000 } or { HitHarm: < 0 or > 100 } } or { Archive.Knowledge: < 0 }
            or { Expedition: { Reach: not > 0f } or { Seconds: <= 0 } or { PackSeconds: < 0 } or { CarrySpeed: not > 0f } })
        {
            throw new ArgumentException($"{named} learns or keeps less than nothing.");
        }

        RequireGoods(building.Study?.Greater?.Cost ?? [], named);
        if (building.Study is { Greater: { Places: <= 0 } or { Desks: <= 0 } or { KnowledgePerMinute: not > 0f } or { Seconds: <= 0 } or { ComfortSeconds: <= 0 } or { DullPerMille: < 0 or > 1000 } }
            || building.Study?.Tests.Any(test => test.Amount <= 0 || test.Seconds <= 0 || test.Knowledge <= 0) == true)
        {
            throw new ArgumentException($"{named} has no room when it is greater, or tests nothing.");
        }

        RequireGoods([.. building.Study?.Tests.Select(test => new GoodAmount(test.Good, test.Amount)) ?? []], named);
        if (building.Study is StudyRecord study && (study.KnowledgePerMinute < 0f || building.IsAutomaticFactory || building.IsProductionBuilding || building.DepotRoom > 0))
        {
            throw new ArgumentException($"{named} gives no Knowledge to those who study in it, or makes or stores something as well.");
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
