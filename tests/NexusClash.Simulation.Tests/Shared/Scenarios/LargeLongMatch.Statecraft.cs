using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>What the same Capitals do about each other (#193): a port or letters of marque, a table with a vote, and a colony with a Tier of its own. Nobody has an ear anywhere, as nobody sees a rival's buildings yet.</summary>
internal static partial class LargeLongMatch
{
    private static readonly string[] _statecraft = ["the_assembly", "daughter_colony"];

    private static void AddStatecraft(Match match, SideId side, bool isEven)
    {
        match.StageTechnologies(side, [.. _statecraft.Append(isEven ? "free_port" : "letters_of_marque").Select(id => new DefinitionId(id))]);
        EntityId table = ScenarioStaging.AddNearHq(match, side, new("assembly_table"), finished: true, Reach);
        if (isEven)
        {
            match.Submit(side, MatchOrder.SetPort(side, ScenarioStaging.AddNearHq(match, side, new("market_post"), finished: true, Reach), opens: true));
            EntityId second = ScenarioStaging.AddNearHq(match, side, match.FactionOf(side).Hq, finished: true, Reach, from: 40f);
            match.Submit(side, MatchOrder.FoundColony(side, second, new DefinitionId("boiler_houses")));
            match.Submit(side, MatchOrder.StartUpgrade(side, second));
        }

        if (side == SideId.Cyan)
        {
            // One vote at a time, for all.
            match.Submit(side, MatchOrder.CallAssembly(side, table, new DefinitionId("safe_roads")));
        }
    }
}
