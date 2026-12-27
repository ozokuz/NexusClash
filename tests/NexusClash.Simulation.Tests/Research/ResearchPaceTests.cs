using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Tests.Research.Paths;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>
/// How much of the tree a Side can have at most, by the shipped numbers. It does nothing but study from the first minute, lacks nothing, is a Settlement, a Town and a Capital as early as the pages want
/// anybody to be, and learns from everything there is: as many halls as it may have, the sky, tests, and every strange place of the Map, as if the way there and back took no time.
/// </summary>
[Trait("Category", "Soak")]
public sealed class ResearchPaceTests(ITestOutputHelper output)
{
    /// <summary>When <c>docs/ideas/modes/long-combined.md</c> has a Side reach each Tier, in minutes.</summary>
    public static readonly int[] TierMinutes = [0, 20, 50, 90];

    /// <summary>
    /// The page has a Side that also has to live finish about 20 in two hours. One that only studies stays near that: it must be able to have them, and even half an hour later
    /// it lacks a third of the tree.
    /// </summary>
    private const int FewestInTwoHours = 20;

    private const int MostInTwoHours = 25;

    private const int Minutes = 150;

    [Fact]
    public void NobodyFinishesTheTreeHoweverMuchTheyStudy()
    {
        StagedMatch staged = ScenarioBuilder.OnGeneratedMap(1).WithMapSettings(TestMapSettings.Default with { ElevationLevels = 1, ElevationCoverage = 25, ObstacleDensity = 15 }).WithChangedDefinitions(shipped => ResearchPlay.Changed(WithoutPower(shipped)))
            .InMode(LargeLongMatch.Mode).InWorld(new("forest_world")).WithFactions(TestFactions.Clankers, TestFactions.Clankers).WithoutFogOfWar().Build();
        Match match = staged.Match;
        SideResearch research = match.ResearchOf(SideId.Cyan)!;
        List<(int Minute, DefinitionId Technology)> learned = [];
        int found = 0;
        for (int second = 0; second < Minutes * 60; second++)
        {
            if (Array.IndexOf(TierMinutes, second / 60) is >= 0 and int tier && second % 60 == 0 && tier > 0)
            {
                match.StageTier(SideId.Cyan, tier);
            }

            Learn(match, research, isLooking: second % 10 == 0, ref found);
            TechnologySet before = research.Known;
            staged.RunFor(1f);
            learned.AddRange(Numbers(research).Where(number => research.Known.Contains(number) && !before.Contains(number)).Select(number => (second / 60, research.Tree[number].Id)));
        }

        foreach (int minute in new[] { 20, 50, 90, 120, Minutes })
        {
            output.WriteLine($"After {minute} minutes: {learned.Count(each => each.Minute < minute)} technologies.");
        }

        output.WriteLine($"{found} samples. {string.Join(", ", learned.Select(each => $"{each.Technology} {each.Minute}"))}");
        Assert.InRange(learned.Count(each => each.Minute < 120), FewestInTwoHours, MostInTwoHours);
        Assert.True(learned.Count * 3 <= research.Tree.Technologies.Count * 2, $"{learned.Count} of {research.Tree.Technologies.Count} technologies are learned.");
    }

    /// <summary>Power and batteries are two of the things this Side doesn't lack. A Glade whose Relic gives power, or whose guardian lives on it, has no place in such a mode.</summary>
    private static MatchDefinitions WithoutPower(MatchDefinitions shipped) => shipped.With(modes: [.. shipped.Modes.Select(mode => mode.Id == LargeLongMatch.Mode ? mode with
    {
        Power = null,
        Batteries = null,
        Glades = mode.Glades! with { Catalogue = [.. mode.Glades.Catalogue.Where(glade => !IsAboutPower(glade))] },
    } : mode)]);

    private static bool IsAboutPower(GladeRecord glade) => glade.AllEffects.SelectMany(effect => effect.Burdens).Any(burden => burden.Relic?.PowerOf<GivePower>() != null)
        || glade.AllEffects.Any(effect => effect is KeepGuardian { Power: > 0 });

    private static void Learn(Match match, SideResearch research, bool isLooking, ref int found)
    {
        if (isLooking)
        {
            Prepare(match, research);
        }

        foreach (BuildingState building in match.Buildings.Where(building => building.Side == SideId.Cyan))
        {
            building.Conditions.Mend();
            building.Repair(building.MaxHp);
        }

        BuildingState[] halls = [.. Own(match, "study_hall")];
        foreach (BuildingState desk in halls.Concat(Own(match, "testing_range")))
        {
            Bring(match, desk, match.GoodsStudyWaitsFor(desk));
        }

        if (isLooking)
        {
            SendLaboratories(match);
        }

        BringSamples(match, halls, ref found);
    }

    private static void Prepare(Match match, SideResearch research)
    {
        foreach (string id in new[] { "study_hall", "observatory", "testing_range", "archive_vault" })
        {
            BuildingRecord record = match.Definitions.GetBuilding(new(id));
            int most = record.MaxPerSide > 0 ? record.MaxPerSide : 6;
            if (match.MayMake(SideId.Cyan, record.Id, isBuilding: true).IsAllowed && Own(match, id).Count() < most)
            {
                Stand(match, record.Id);
            }
        }

        // The cheapest first, for the most of them.
        foreach (int number in Numbers(research).OrderBy(research.PriceOf).ThenBy(number => number))
        {
            match.Submit(SideId.Cyan, MatchOrder.QueueStudy(SideId.Cyan, research.Tree[number].Id));
        }

        foreach (BuildingState hall in Own(match, "study_hall"))
        {
            if (match.MayMake(SideId.Cyan, BuildRights.GreatStudyHall, isBuilding: false).IsAllowed && !hall.Works.IsBigger)
            {
                hall.Works.Begin(UpgradeKind.Bigger, 1);
            }
        }

        foreach (BuildingState range in Own(match, "testing_range").ToArray())
        {
            match.Submit(SideId.Cyan, MatchOrder.SetTest(SideId.Cyan, range.Id, Best(match, range)));
        }

        foreach (BuildingState observatory in Own(match, "observatory").ToArray())
        {
            match.Submit(SideId.Cyan, MatchOrder.SetDome(SideId.Cyan, observatory.Id, isOpen: true));
        }
    }

    /// <summary>Finished as near to the HQ as it goes, for an observatory on High ground.</summary>
    private static void Stand(Match match, DefinitionId building)
    {
        Vector3 hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        Vector3 spot = Enumerable.Range(0, 121 * 121).Select(i => hq + new Vector3((i % 121) - 60, 0f, (i / 121) - 60)).OrderBy(at => Vector3.Distance(at, hq)).First(at => match.CheckPlacement(SideId.Cyan, building, at).IsValid);
        match.AddBuilding(SideId.Cyan, building, spot);
    }

    private static IEnumerable<int> Numbers(SideResearch research) => Enumerable.Range(0, research.Tree.Technologies.Count);

    private static DefinitionId Best(Match match, BuildingState range) => match.Definitions.GetBuilding(range.Definition).Study!.Tests.Where(test => match.Definitions.HasGood(test.Good)).MaxBy(test => (float)test.Knowledge / test.Seconds)!.Good;

    /// <summary>A tent with its crew at every strange place, and what they find is at a desk at once.</summary>
    private static void SendLaboratories(Match match)
    {
        DefinitionId laboratory = new("field_laboratory");
        BuildingState[] tents = [.. Own(match, laboratory.Value)];
        foreach (StrangePlace place in match.StrangePlaces.Where(place => !place.IsTaken && !tents.Any(tent => Near(tent, place.Position))).ToArray())
        {
            Vector3 spot = Enumerable.Range(0, 81).Select(i => place.Position + new Vector3((i % 9) - 4, 0f, (i / 9) - 4)).OrderBy(at => Vector3.Distance(at, place.Position))
                .FirstOrDefault(at => match.CheckPlacement(SideId.Cyan, laboratory, at).IsValid && Vector3.Distance(at, place.Position) < 4f);
            if (spot != default)
            {
                EntityId tent = match.AddBuilding(SideId.Cyan, laboratory, spot);
                EntityId[] crew = [.. Enumerable.Range(0, 2).Select(_ => match.SpawnUnit(SideId.Cyan, match.FactionOf(SideId.Cyan).OpeningUnits[0].Unit, spot))];
                match.Submit(SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, crew, tent));
            }
        }
    }

    private static void BringSamples(Match match, BuildingState[] halls, ref int found)
    {
        DefinitionId sample = match.Mode.Research!.Samples!.Good;
        foreach (BuildingState tent in Own(match, "field_laboratory").ToArray())
        {
            BuildingStores at = match.Stores!.At(tent.Id)!;
            BuildingState? desk = halls.FirstOrDefault(hall => match.Stores.HeldIn(match.Stores.At(hall.Id)!.InTray!)[sample] == 0 && match.StudiesAt(hall).Count > 0);
            if (match.Stores.HeldIn(at.OutTray!)[sample] > 0 && desk != null)
            {
                found++;
                match.Stores.Stage(at, at.OutTray!, sample, -1);
                match.StageGoods(desk.Id, StoreRole.InTray, [new GoodAmount(sample, 1)]);
            }
        }
    }

    private static void Bring(Match match, BuildingState desk, GoodAmounts goods)
    {
        if (goods.Count > 0)
        {
            match.StageGoods(desk.Id, StoreRole.InTray, goods);
        }
    }

    private static bool Near(BuildingState tent, Vector3 place) => Vector3.Distance(tent.Position with { Y = 0f }, place with { Y = 0f }) < 5f;

    private static IEnumerable<BuildingState> Own(Match match, string id) => match.Buildings.Where(building => building.Side == SideId.Cyan && building.IsAlive && building.Definition == new DefinitionId(id));
}
