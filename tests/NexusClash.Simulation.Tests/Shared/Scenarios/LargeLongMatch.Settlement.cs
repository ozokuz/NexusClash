using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>What the same Capitals use of Survival, Exploration and Statecraft: a border, posts, cellars, rations, catchers or Lee Walls, a dome, fields of stormweed, a camp, two of the wounded and a Sounding Line. Nobody calls a levy: with all Workers in arms no work would be left to measure.</summary>
internal static partial class LargeLongMatch
{
    private static readonly string[] _settled = ["ration_cards", "storm_cellars", "field_camps", "sounding_line", "standing_contracts", "border_stones", "storm_harvest", "great_dome", "stretcher_teams"];

    private static void AddSettlement(Match match, SideId side, bool isEven)
    {
        match.StageTechnologies(side, [.. _settled.Append(isEven ? "storm_catchers" : "lee_walls").Append(isEven ? "standing_army" : "citizen_levy").Select(id => new DefinitionId(id))]);
        match.Submit(side, MatchOrder.ChooseRations(side, 0));
        match.Submit(side, MatchOrder.DigCellar(side, match.StartingHqOf(side)));
        ScenarioStaging.AddNearHq(match, side, new("field_camp"), finished: true, Reach);
        for (int i = 0; i < 6; i++)
        {
            ScenarioStaging.AddNearHq(match, side, new("border_stone"), finished: true, Reach, from: 30f);
        }

        ScenarioStaging.AddNearHq(match, side, new("great_dome"), finished: true, Reach);
        for (int i = 0; i < 3; i++)
        {
            ScenarioStaging.AddNearHq(match, side, new("stormweed_field"), finished: true, Reach);
        }

        EntityId line = ScenarioStaging.AddNearHq(match, side, new("sounding_line"), finished: true, Reach);
        EntityId[] crew = [.. Enumerable.Range(0, 2).Select(i => match.SpawnUnit(side, WorkerOf(match, side), match.GetBuilding(line).Position + new Vector3(3f, 0f, i)))];
        match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.Crew, side, crew, line));
        for (int i = 0; i < 2; i++)
        {
            match.StageHurt(match.SpawnUnit(side, WorkerOf(match, side), match.GetBuilding(line).Position + new Vector3(-3f, 0f, i)), 0);
        }

        if (isEven)
        {
            ScenarioStaging.AddNearHq(match, side, new("storm_basin"), finished: true, Reach);
            EntityId depot = ScenarioStaging.AddNearHq(match, side, new("front_depot"), finished: true, Reach);
            for (int i = 0; i < 6; i++)
            {
                match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.TakePost, side, [], depot));
            }
        }
        else
        {
            ScenarioStaging.AddNearHq(match, side, new("lee_wall"), finished: true, Reach);
        }
    }
}
