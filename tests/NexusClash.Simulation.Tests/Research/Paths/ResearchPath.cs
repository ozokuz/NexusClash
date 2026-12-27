using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Colonies;

namespace NexusClash.Simulation.Tests.Research.Paths;

/// <summary>
/// One of the three example paths of <c>docs/ideas/modes/research.md</c> and who plays it. What is about Glades and peoples is left out on a Map without them; their Needs count as met.
/// </summary>
/// <param name="Technologies">For each Tier what it studies there, in this order.</param>
/// <param name="Fighters">How many it has at most for each Tier.</param>
internal sealed record ResearchPath(string Name, DefinitionId Faction, string[][] Technologies, int[] Fighters)
{
    private static readonly DefinitionId _world = new("forest_world");
    private static readonly string[] _notEverywhere = ["envoys", "read_the_edge", "careful_hands", "tame_guardians", "waking_the_ruins"];

    /// <summary>What it can study in <paramref name="tier"/> in <paramref name="match"/>.</summary>
    public string[] OfferedIn(Match match, int tier) => [.. Technologies[tier].Where(id => !_notEverywhere.Contains(id) || match.ShownTo(SideId.Cyan).Contains(match.ResearchOf(SideId.Cyan)!.Tree.NumberOf(new DefinitionId(id))!.Value))];

    public IEnumerable<string> All => Technologies.SelectMany(each => each);

    /// <summary>The plan of its Faction, with a hall as soon as there are Planks, the sky from the second Tier and a test yard from the third, and people for them. A Capital goes on with the jobs of a Town.</summary>
    public ColonyPlan Plan()
    {
        var plan = ColonyPlan.Of(Faction, _world);
        // In a Town the studies ask for Parts, so those who make them and the Steel and Metal for them come first, right after those who feed everybody.
        ColonyPlan.Job[] Study(int people, ColonyPlan.Job[] jobs)
        {
            int fed = System.Math.Max(0, System.Array.FindIndex(jobs, job => job.Place == "bakery")) + 1;
            return
            [
                jobs[0], new("study_hall", people), new("observatory", 2), new("testing_range", 2), new("field_laboratory", 2), .. jobs[1..fed],
                new("coal", 2, 40), new("smelter", 3, 20, "metal"), new("steelworks", 4, 8, "steel"), new("parts_workshop", 2, 8, "parts"), .. jobs[fed..],
            ];
        }

        int saw = System.Array.FindIndex(plan.Builds[0], build => build.Building == "sawmill");
        // Those who don't live by power have none otherwise, and a Great Study Hall needs it. Parts are what the third Tier is paid with.
        ColonyPlan.Build[] power = plan.Builds.Any(builds => builds.Any(build => build.Building == "generator")) ? [] : [new("generator", 1, "generator_coal")];
        string[] first = ["steelworks", "parts_workshop"];
        return new ColonyPlan(
            [
                [.. plan.Builds[0][..(saw + 1)], new("study_hall"), .. plan.Builds[0][(saw + 1)..]],
                [new("study_hall", 2), .. plan.Builds[1], .. power, new("observatory")],
                [.. plan.Builds[2].Where(build => first.Contains(build.Building)), .. plan.Builds[2].Where(build => !first.Contains(build.Building)), new("testing_range")],
                [],
            ],
            [Study(2, plan.Jobs[0]), Study(5, plan.Jobs[1]), Study(5, plan.Jobs[2]), Study(5, plan.Jobs[2])],
            [.. plan.Lines, plan.Lines[^1]]);
    }

    public static readonly ResearchPath StormEaters = new("The Storm Eaters", new("elarans"),
        [
            ["storm_cellars", "ration_cards", "swing_crews", "field_camps", "waystations", "second_seam"],
            ["storm_catchers", "wind_and_water", "sounding_line", "blasting_powder"],
            ["storm_harvest", "common_store", "waking_the_ruins"],
            ["weather_engine"],
        ], [0, 0, 0, 0]);

    public static readonly ResearchPath LongFist = new("The Long Fist", new("clankers"),
        [
            ["border_stones", "waystations", "second_seam", "ration_cards", "standing_contracts", "field_camps"],
            ["standing_army", "convoys", "blasting_powder", "paid_ears", "sounding_line"],
            ["stretcher_teams", "letters_of_marque", "common_store"],
            ["everburning_furnace"],
        ], [0, 6, 12, 18]);

    public static readonly ResearchPath GoodNeighbour = new("The Good Neighbour", new("elarans"),
        [
            ["standing_contracts", "read_the_edge", "ration_cards", "waystations", "border_stones", "swing_crews", "field_camps"],
            ["envoys", "careful_hands", "paid_ears", "every_hand_carries", "citizen_levy"],
            ["free_port", "master_works", "tame_guardians", "stretcher_teams"],
            ["the_assembly"],
        ], [0, 0, 0, 0]);
}
