using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks the Glades of the Match modes.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateGlades(MatchModeRecord mode)
    {
        if (mode.Glades is not GladesRecord glades)
        {
            return;
        }

        string owner = $"The Glades of Match mode \"{mode.Id}\"";
        if (glades.Camp == null == (glades.Survey == null))
        {
            throw new ArgumentException($"{owner} are answered from Camps or by Survey parties, one of the two.");
        }

        if (glades.Camp is GladeCampRecord camp)
        {
            RequireSane(camp is { MostAtWork: >= 1, StandsSeconds: >= 0 } && GetBuilding(camp.Building) is { Crew: not null, IsCamp: true } && mode.Stores != null, owner);
        }

        foreach (BuildingRecord building in Buildings)
        {
            building.Ruin?.RequireSane(building.Id.Value);
        }

        if (glades.Survey is GladeSurveyRecord survey)
        {
            RequireSane(
                mode.Economy != null && survey is { EverySeconds: >= 1, NoticeSeconds: >= 1, StaySeconds: >= 1, OpenSeconds: >= 0, TurnSeconds: >= 1, MostAnswers: >= 1, CartLoad: >= 1, QuietSeconds: >= 0, ClearBeforeBellSeconds: >= 0 }
                    && survey.FirstSeconds >= survey.NoticeSeconds,
                owner);
        }

        RequireSane(glades.MostAtLane >= 1 && glades.ListenSeconds >= 0 && glades.Sets.Select(set => set.Places.Use).Distinct().Count() == glades.Sets.Count, owner);
        if (glades.NamePrice is GoodAmount brought)
        {
            RequireGood(brought.Good, owner);
        }

        foreach (GladeSetRecord set in glades.Sets)
        {
            // Room for a Camp beside what stands in the middle.
            RequireSane(set.Places.IsSound && Enum.IsDefined(set.Danger) && set.Ring >= 1 && set.Few >= 0 && set.Many >= 0 && set.LeastOpenSeconds >= 0 && set.Places.Cells - (2 * set.Ring) >= 4, owner);
        }

        HashSet<DefinitionId> named = [];
        foreach (GladeCoverRecord cover in glades.Covers)
        {
            RequireSane(named.Add(cover.Id) && (cover.Openings.Count > 0 || cover.CarriesPeople) && (cover.HasGate || !cover.Openings.Any(opening => opening.IsAtGate)) && cover.Openings.Select(opening => opening.Id).Distinct().Count() == cover.Openings.Count, $"Cover \"{cover.Id}\"");
            foreach (GladeOpening opening in cover.Openings)
            {
                opening.RequireSane($"Cover \"{cover.Id}\"");
                if (opening.Price is GoodAmount price)
                {
                    RequireGood(price.Good, $"Cover \"{cover.Id}\"");
                }
            }
        }

        named.Clear();
        foreach (GladeRecord glade in glades.Catalogue)
        {
            string name = $"Glade \"{glade.Id}\" of Match mode \"{mode.Id}\"";
            RequireSane(named.Add(glade.Id) && Enum.IsDefined(glade.Danger) && glade.Choices.Count > 0 && glade.WidthCells >= 0 && glade.DepthCells >= 0, name);
            foreach (DefinitionId environment in glade.Environments)
            {
                EnvironmentOrDefault(environment);
            }

            HashSet<DefinitionId> choices = [];
            foreach (GladeChoiceRecord choice in glade.Choices)
            {
                RequireSane(choices.Add(choice.Id) && choice is { Crew: >= 0, Seconds: >= 0, Fighters: >= 0, FightersReach: >= 0f, Times: >= 1 }
                    && (glades.Camp == null || choice.BeatsCreatures || (choice.Seconds >= 1 && (choice.Fighters >= 1 || choice.Crew >= 1))), name);

                // Where nothing can be attacked, force is no answer.
                RequireSane(choice.IsPeaceful || (!mode.IsCombatOff && choice.Price.Count == 0), name);
                RequireSane(choice is { StormSeconds: >= 0, MostCrew: >= 0 } && (glades.Camp != null || choice is { KeepsCrew: false, NeedsStillness: false, StormSeconds: 0, NeedsSecondLane: false, MostCrew: 0 }), name);
                RequireSane((choice.StormSeconds == 0 || mode.Weather != null) && (!choice.NeedsStillness || glade.Clock != null) && (choice.MostCrew == 0 || choice.MostCrew >= choice.Crew), name);
                RequireSane(!choice.HoldsToClock || (glade.Clock != null && choice.IsPeaceful && glades.Camp != null), name);
                foreach (GladePriceRecord price in choice.Price)
                {
                    RequireSane(price.Amount >= 1 && price.Otherwise is null or { Amount: >= 1 }, name);
                    RequireGood(price.Good, name);
                    if (price.Otherwise is GoodAmount certain)
                    {
                        RequireGood(certain.Good, name);
                    }
                }

                // A cart holds one Good only.
                RequireSane(choice.LeastShare == 0 || (choice.LeastShare > 0 && glades.Survey != null && !choice.CanShare && choice.Price.Count == 1), name);
                RequireSane(glades.Survey == null || (choice.Price.Count <= 1 && choice.Price.All(price => price.Amount <= glades.Survey.CartLoad && !(price.Otherwise?.Amount > glades.Survey.CartLoad))), name);
            }

            // Every Side can answer it without fighting.
            RequireSane(glade.Choices.Any(choice => choice.IsPeaceful), name);
            RequireSane(glade.Clock is null || (glade.Clock is { Seconds: >= 0, WeatherCycles: >= 0 } clock && (glades.Survey != null || clock.Seconds + clock.WeatherCycles >= 1) && (!clock.AtStorm || mode.Weather != null) && clock.Leaves.All(choices.Contains)), name);
            foreach (EventEffect effect in glade.AllEffects)
            {
                effect.RequireSane(name, mode);
                foreach (BurdenRecord burden in effect.Burdens)
                {
                    burden.Relic?.RequireSane(name, mode);
                }

                RequireSane(effect.Units.All(unit => Units.Any(each => each.Id == unit && each.Hero == null)), name);
                foreach (GoodAmount good in effect.Goods)
                {
                    RequireGood(good.Good, name);
                }

                if (effect is Events.Effects.OpenWay { Gate: DefinitionId gate })
                {
                    RequireSane(GetBuilding(gate).Gate != null, name);
                }

                if (effect is Events.Effects.SettleInGlade settle)
                {
                    BuildingRecord building = GetBuilding(settle.Building);
                    RequireSane(building.WidthCells <= glade.WidthCells && building.DepthCells <= glade.DepthCells, name);
                }
            }
        }
    }

    /// <summary>The Glades and Covers of <paramref name="glades"/> that are in <paramref name="world"/>; all of them when it isn't known.</summary>
    private static GladesRecord? GladesIn(GladesRecord? glades, EnvironmentRecord? world) => glades == null || world == null ? glades : glades with
    {
        Covers = [.. glades.Covers.Where(cover => cover.Environments.Count == 0 || cover.Environments.Contains(world.Id))],
        Catalogue = [.. glades.Catalogue.Where(glade => glade.Environments.Count == 0 || glade.Environments.Contains(world.Id))],
    };

    /// <summary>What comes out of Glades and their Cover, and what a Choice costs where nobody has its first Good.</summary>
    private static IEnumerable<GoodAmount> GoodsOfGlades(GladesRecord? glades) => glades == null ? [] :
    [
        .. glades.Covers.SelectMany(cover => cover.Openings).Select(opening => opening.Gives).OfType<GoodAmount>(),
        .. glades.Catalogue.SelectMany(glade => glade.AllEffects).SelectMany(effect => effect.Goods),
        .. glades.Catalogue.SelectMany(glade => glade.Choices).SelectMany(choice => choice.Price).Select(price => price.Otherwise ?? new GoodAmount(price.Good, price.Amount)),
    ];

    /// <summary>What stands in Glades, whether anybody may build it elsewhere or not.</summary>
    private static IEnumerable<DefinitionId> BuildingsOfGlades(GladesRecord? glades) => glades == null ? [] :
    [
        .. glades.Camp is GladeCampRecord camp ? [camp.Building] : Array.Empty<DefinitionId>(),
        .. glades.Catalogue.SelectMany(glade => glade.AllEffects).SelectMany(effect => effect.Buildings),
    ];

    /// <summary>The creatures and people that come out of Glades.</summary>
    private static IEnumerable<DefinitionId> UnitsOfGlades(GladesRecord? glades) => glades == null ? [] : glades.Catalogue.SelectMany(glade => glade.AllEffects).SelectMany(effect => effect.Units);

    /// <summary><paramref name="glades"/> asking only for <paramref name="goods"/>.</summary>
    private static GladesRecord? GladesWith(GladesRecord? glades, HashSet<DefinitionId> goods) => glades == null ? null : glades with
    {
        NamePrice = glades.NamePrice is GoodAmount name && goods.Contains(name.Good) ? name : null,
        Covers = [.. glades.Covers.Select(cover => cover with { Openings = [.. cover.Openings.Where(opening => opening.Price is not GoodAmount price || goods.Contains(price.Good))] })],
        Catalogue = [.. glades.Catalogue.Select(glade => glade with { Choices = [.. glade.Choices.Select(choice => choice with { Price = [.. choice.Price.Select(price =>
            goods.Contains(price.Good) || price.Otherwise is not GoodAmount certain ? price : new GladePriceRecord(certain.Good, certain.Amount))] })] })],
    };

    private static void RequireSane(bool isSane, string owner)
    {
        if (!isSane)
        {
            throw new ArgumentException($"{owner} has a number that makes no sense.");
        }
    }
}
