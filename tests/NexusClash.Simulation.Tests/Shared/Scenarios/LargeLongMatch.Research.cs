using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>The same Capitals with research (#190, #191, #192, #193): every Side studies, and uses what it knows of Industry and Logistics. Half of them go each way at a fork.</summary>
internal static partial class LargeLongMatch
{
    private static readonly DefinitionId _mill = new("sawmill");
    private static readonly DefinitionId _pit = new("deep_pit");
    private static readonly DefinitionId _wheel = new("great_wheel");

    private const int Mills = 3;
    private const float Reach = 70f;

    /// <summary>The first of all is still to be studied.</summary>
    private const string Studied = "second_seam";
    private static readonly string[] _known = ["swing_crews", "waystations", "rough_tracks", "common_store", "rush_order"];

    private static void AddResearch(Match match, SideId side, bool isWanted)
    {
        if (!isWanted)
        {
            return;
        }

        bool isEven = (int)side % 2 == 0;
        match.StageTechnologies(side, [.. _known.Append(isEven ? "wind_and_water" : "boiler_houses").Append(isEven ? "convoys" : "every_hand_carries").Select(id => new DefinitionId(id))]);
        EntityId hall = ScenarioStaging.AddNearHq(match, side, new("study_hall"), finished: true, Reach);
        match.Submit(side, MatchOrder.Study(side, hall, new(Studied)));
        AddPit(match, side);
        AddLearning(match, side, hall);

        if (isEven)
        {
            AddWheel(match, side);
        }
        else
        {
            AddBoiler(match, side);
        }

        ScenarioStaging.AddNearHq(match, side, new("common_store"), finished: true, Reach);
        for (int i = 0; i < 4; i++)
        {
            EntityId post = ScenarioStaging.AddNearHq(match, side, new("waystation"), finished: true, Reach, from: 10f * (i + 1));
            match.Submit(side, MatchOrder.StockShelf(side, post, ShippedGoods.Wood, true));
        }

        ShareACrew(match, side);
        AddSettlement(match, side, isEven);
        AddWorks(match, side, isEven);
        AddStatecraft(match, side, isEven);
        if (isEven)
        {
            foreach (CartLine line in match.Fleet!.Lines.Where(line => match.GetBuilding(line.From).Side == side))
            {
                match.Submit(side, MatchOrder.SetConvoy(side, line.Id, match.Fleet.Rules.Convoy!.Departures[0]));
            }
        }

        if (side == SideId.Cyan)
        {
            // Only one, as it leaves everything else of its Side alone.
            match.Submit(side, MatchOrder.Rush(side, ScenarioStaging.AddNearHq(match, side, new("steelworks"), finished: false, Reach)));
        }
    }

    /// <summary>Everything else that a Side learns from (#191), at work: a paper being written, an open dome, a test, an expedition, and a vault with papers of its own.</summary>
    private static void AddLearning(Match match, SideId side, EntityId hall)
    {
        DefinitionId[] papers = [.. _known.Select(id => MatchDefinitions.PaperOn(new DefinitionId(id)))];
        match.Submit(side, MatchOrder.CopyPaper(side, hall, new DefinitionId(_known[0])));
        ScenarioStaging.AddNearHq(match, side, new("observatory"), finished: true, Reach);
        EntityId range = ScenarioStaging.AddNearHq(match, side, new("testing_range"), finished: true, Reach);
        match.Submit(side, MatchOrder.Study(side, range, new(Studied)));
        TestRecord test = match.Definitions.GetBuilding(new("testing_range")).Study!.Tests[0];
        match.StageGoods(range, StoreRole.InTray, [new GoodAmount(test.Good, test.Amount)]);
        EntityId vault = ScenarioStaging.AddNearHq(match, side, new("archive_vault"), finished: true, Reach);
        match.StageGoods(vault, StoreRole.InTray, [.. papers.Select(paper => new GoodAmount(paper, 1))]);
        EntityId laboratory = ScenarioStaging.AddNearHq(match, side, new("field_laboratory"), finished: true, Reach);
        match.StageStrangePlace(StrangePlaceKind.EmptyDeposit, match.GetBuilding(laboratory).Position + new Vector3(3f, 0f, 0f));
    }

    /// <summary>Has two buildings that stand close enough to each other share their crew, or their power where no people work.</summary>
    private static void ShareACrew(Match match, SideId side)
    {
        ShareCrews rule = match.Mode.Research!.Technologies.SelectMany(technology => technology.Effects).OfType<ShareCrews>().First();
        BuildingState[] own = [.. match.Buildings.Where(building => building.Side == side)];
        (BuildingState one, BuildingState other) = own.SelectMany(one => own, (one, other) => (one, other)).First(pair => match.CanShareCrew(pair.one, pair.other, rule));
        match.Submit(side, MatchOrder.ShareCrew(side, one.Id, other.Id));
    }

    /// <summary>A pit over the nearest Deposit that it may dig out and that nothing stands beside, with props for its roof and a Generator of its own.</summary>
    private static void AddPit(Match match, SideId side)
    {
        DefinitionId[] goods = [.. match.Definitions.RecipesOf(_pit).SelectMany(recipe => recipe.Outputs).Select(output => output.Good)];
        Vector3 hq = match.GetBuilding(match.StartingHqOf(side)).Position;
        DepositState deposit = match.Deposits
            .Where(deposit => goods.Contains(deposit.Good) && !deposit.IsDepleted && !match.Buildings.Any(building => Vector3.Distance(building.Position, deposit.Position) < 6f))
            .MinBy(deposit => Vector3.Distance(deposit.Position, hq))!;
        match.ExtractFromDeposit(deposit.Id, deposit.RemainingYield);
        EntityId pit = match.AddBuilding(side, _pit, deposit.Position);
        match.StageGoods(pit, StoreRole.InTray, [new GoodAmount(new("planks"), 4)]);
        match.AddBuilding(side, new("pylon"), deposit.Position + new Vector3(3.5f, 0f, 3.5f));
        EntityId generator = match.AddBuilding(side, new("generator"), deposit.Position + new Vector3(5f, 0f, 0f));
        match.StageGoods(generator, StoreRole.InTray, match.ActiveRecipeOf(match.GetBuilding(generator))!.Inputs.Times(50));
    }

    private static void AddBoiler(Match match, SideId side)
    {
        EntityId boiler = ScenarioStaging.AddNearHq(match, side, new("boiler_house"), finished: true, Reach);
        match.StageGoods(boiler, StoreRole.InTray, [new GoodAmount(new("coal"), 50)]);
        match.Submit(side, MatchOrder.SetPressure(side, boiler, true));
    }

    /// <summary>A wheel at the first place near the HQ where something turns it, and mills with wood that touch it.</summary>
    private static void AddWheel(Match match, SideId side)
    {
        BuildingRecord wheel = match.Definitions.GetBuilding(_wheel);
        BuildingRecord mill = match.Definitions.GetBuilding(_mill);
        Vector2 size = new(wheel.WidthCells, wheel.DepthCells);
        EntityId at = ScenarioStaging.AddNearHq(match, side, _wheel, finished: true, Reach);
        Vector3 middle = match.GetBuilding(at).Position;
        float x = (size.X + mill.WidthCells) / 2f;
        float z = (size.Y + mill.DepthCells) / 2f;
        Vector3[] beside = [new(x, 0f, 0f), new(-x, 0f, 0f), new(0f, 0f, z), new(0f, 0f, -z)];
        foreach (Vector3 offset in beside.Take(Mills))
        {
            // No Depot may be close enough to bring them any.
            match.StageGoods(match.AddBuilding(side, _mill, middle + offset), StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 200)]);
        }
    }
}
