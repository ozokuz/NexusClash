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

            HashSet<DefinitionId> choices = [.. glade.Choices.Select(choice => choice.Id)];
            ValidateChoices(mode, glades, glade.Choices, glade.Clock != null, name);

            // Every Side can answer it without fighting.
            RequireSane(glade.Choices.Any(choice => choice.IsPeaceful), name);
            RequireSane(glade.Clock is null || (glade.Clock is { Seconds: >= 0, WeatherCycles: >= 0 } clock && (glades.Survey != null || clock.Seconds + clock.WeatherCycles >= 1) && (!clock.AtStorm || mode.Weather != null) && clock.Leaves.All(choices.Contains)), name);
            ValidateEffects(mode, glade.AllEffects, glade, name);
        }

        ValidateParts(mode, glades);
    }

    /// <summary>The Glades, Covers and parts of <paramref name="glades"/> that are in <paramref name="world"/>, all of them when it isn't known, with the Choices of the Factions in <paramref name="played"/>.</summary>
    private static GladesRecord? GladesIn(GladesRecord? glades, EnvironmentRecord? world, IReadOnlySet<DefinitionId> played)
    {
        if (glades == null)
        {
            return null;
        }

        bool IsThere(ValueList<DefinitionId> environments) => world == null || environments.Count == 0 || environments.Contains(world.Id);
        ValueList<T> Local<T>(ValueList<T> parts)
            where T : GladePartRecord => [.. parts.Where(part => IsThere(part.Environments))];
        return glades with
        {
            Covers = [.. glades.Covers.Where(cover => IsThere(cover.Environments))],
            Catalogue = [.. glades.Catalogue.Where(glade => IsThere(glade.Environments)).Select(glade =>
                glade.Choices.All(choice => choice.Faction is not DefinitionId faction || played.Contains(faction)) ? glade : glade with { Choices = [.. glade.Choices.Where(choice => choice.Faction is not DefinitionId faction || played.Contains(faction))] })],
            Parts = glades.Parts is GladePartsRecord parts ? parts with { Twists = Local(parts.Twists), Tenants = Local(parts.Tenants), Grounds = Local(parts.Grounds), Prizes = Local(parts.Prizes) } : null,
        };
    }

    /// <summary>What comes out of Glades and their Cover, and what a Choice costs where nobody has its first Good.</summary>
    private static IEnumerable<GoodAmount> GoodsOfGlades(GladesRecord? glades) => glades == null ? [] :
    [
        .. glades.Covers.SelectMany(cover => cover.Openings).Select(opening => opening.Gives).OfType<GoodAmount>(),
        .. glades.EveryEffect.SelectMany(effect => effect.Goods),
        .. glades.EveryChoice.SelectMany(choice => choice.Price).Select(price => price.Otherwise ?? new GoodAmount(price.Good, price.Amount)),
    ];

    /// <summary>What stands in Glades, whether anybody may build it elsewhere or not.</summary>
    private static IEnumerable<DefinitionId> BuildingsOfGlades(GladesRecord? glades) => glades == null ? [] :
    [
        .. glades.Camp is GladeCampRecord camp ? [camp.Building] : Array.Empty<DefinitionId>(),
        .. glades.EveryEffect.SelectMany(effect => effect.Buildings),
    ];

    /// <summary>The creatures and people that come out of Glades.</summary>
    private static IEnumerable<DefinitionId> UnitsOfGlades(GladesRecord? glades) => glades == null ? [] : glades.EveryEffect.SelectMany(effect => effect.Units);

    /// <summary><paramref name="glades"/> asking only for <paramref name="goods"/>.</summary>
    private static GladesRecord? GladesWith(GladesRecord? glades, HashSet<DefinitionId> goods) => glades == null ? null : glades with
    {
        NamePrice = glades.NamePrice is GoodAmount name && goods.Contains(name.Good) ? name : null,
        Covers = [.. glades.Covers.Select(cover => cover with { Openings = [.. cover.Openings.Where(opening => opening.Price is not GoodAmount price || goods.Contains(price.Good))] })],
        Catalogue = [.. glades.Catalogue.Select(glade => glade with { Choices = AskingFor(glade.Choices, goods) })],
        Parts = glades.Parts is GladePartsRecord parts ? parts with { Tenants = [.. parts.Tenants.Select(tenant => tenant with { Choices = AskingFor(tenant.Choices, goods) })] } : null,
    };

    private static ValueList<GladeChoiceRecord> AskingFor(ValueList<GladeChoiceRecord> choices, HashSet<DefinitionId> goods) => [.. choices.Select(choice => choice with { Price = [.. choice.Price.Select(price =>
        (goods.Contains(price.Good) || price.Otherwise is not GoodAmount certain ? price : price with { Good = certain.Good, Amount = certain.Amount, Otherwise = null })
            with { Scarcest = [.. price.Scarcest.Where(goods.Contains)] })] })];

    private static void RequireSane(bool isSane, string owner)
    {
        if (!isSane)
        {
            throw new ArgumentException($"{owner} has a number that makes no sense.");
        }
    }
}
