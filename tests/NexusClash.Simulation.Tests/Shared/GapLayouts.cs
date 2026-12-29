using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>The one-cell gap between flush buildings, and the block of Units sent through it, that the movement tests share.</summary>
internal static class GapLayouts
{
    /// <summary>Flat ground with two HQs 1 m apart and a wall of two more HQs either side, so the one-cell gap from z = 0 to 1 is the way through.</summary>
    public static Match WithAOneCellGap(MatchDefinitions? definitions = null)
    {
        Match match = TestMatches.OnFlatGround(definitions: definitions);
        foreach (float z in (float[])[-10.5f, -6.5f, -2.5f, 2.5f, 6.5f, 10.5f])
        {
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(0f, 0f, z));
        }

        return match;
    }

    /// <summary>Flat ground with a wall of one row of rocks across it, 3 m thick, with a gap one cell wide from z = 0 to 1.</summary>
    public static Match WithAOneCellGapInRock()
    {
        FillRecord rock = new()
        {
            Id = new DefinitionId("rock"),
            Good = ShippedGoods.Ore,
            FootprintCells = 3,
            Light = new(30, 25),
            Medium = new(45, 25),
            Dense = new(60, 25),
            UsualDensity = FillDensity.Dense,
            SecondsToRemove = 20f,
        };
        Match match = TestMatches.OnFlatGround(definitions: TestMatches.Definitions().With(environments: [TestMatches.Forest with { Fills = [rock] }]));
        foreach (float z in (float[])[-13.5f, -10.5f, -7.5f, -4.5f, -1.5f, 2.5f, 5.5f, 8.5f, 11.5f, 14.5f])
        {
            match.AddFill(rock.Id, new Vector3(-0.5f, 0f, z), FillDensity.Dense);
        }

        return match;
    }

    /// <summary>
    /// Spawns Combat robots in a block four deep from <paramref name="front"/> (the block's front-left
    /// Unit; rows 1.2 m apart further along z, ranks 1.2 m apart back along -x).
    /// </summary>
    public static List<EntityId> SpawnBlock(Match match, Vector3 front, int units)
    {
        List<EntityId> group = [];
        for (int i = 0; i < units; i++)
        {
            group.Add(match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, front + new Vector3(-(i % 4 * 1.2f), 0f, i / 4 * 1.2f)));
        }

        return group;
    }
}
