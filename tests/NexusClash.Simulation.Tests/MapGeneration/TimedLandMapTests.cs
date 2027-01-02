using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Definitions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Wildlife;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>The Maps of every world whose ground opens and closes, measured while it is open and while it is closed.</summary>
public sealed class TimedLandMapTests
{
    private const float NearbyMeters = 60f;

    /// <summary>With all channels full, how many metres longer the way to the others gets for one Side than for another at most, and how many percent more of the ground within so many metres of its HQ are gone.</summary>
    private const float MostUnevenDetour = 25f;
    private const float MostUnevenLoss = 10f;
    private const float HomeMeters = 45f;

    private static readonly MatchDefinitions _shipped = ShippedDefinitions.Create();

    public static TheoryData<string, string> Played =>
        [.. _shipped.Environments.SelectMany(world => world.Modes.Where(own => own.TimedGround != null).Select(own => (world.Id.Value, own.Mode.Value)))];

    /// <summary>In every mode with such ground, on a few Maps of every Format and preset in turn. <c>LAND_SEEDS</c> sets more.</summary>
    [Theory]
    [MemberData(nameof(Played))]
    public void NoHqIsCutOffAndEverySideHasAsMuchWhateverIsClosed(string worldId, string modeId)
    {
        string[] problems = ParallelWork.Run(FilledMaps.InTurn(modeId, worldId, 77, WildlifeMapTests.Seeds), c =>
        {
            int[] states = StatesOf(c.Played);
            MapGenerationResult made = c.Generate();
            string problem = made.Map is not GeneratedMap map ? made.FailureReason : string.Join(" ", states.Distinct().SelectMany(closed => ProblemsWhile(map, c.Rules, c.Format, closed)));
            return problem.Length == 0 ? "" : $"{c}: {problem}";
        });

        Assert.Equal([], problems.Where(problem => problem.Length > 0));
    }

    /// <summary>What can be closed at once in <paramref name="world"/>.</summary>
    private static int[] StatesOf(EnvironmentRecord world)
    {
        TimedGroundRecord ground = world.TimedGround!;
        if (ground.Land!.Islands != null)
        {
            // While its bridges are closed every island is alone, and that is meant. What counts is that the islands of the HQs are joined once all the small ones are gone.
            return [0, ground.CanFall];
        }

        // Gates can send a Storm into any of the channels, and into all of them.
        return ground.Burn?.Gates != null
            ? [.. Enumerable.Range(0, 1 << MatchFormats.SideCount(MatchFormat.FreeForAllFour)).Select(own => own * 2), 1, int.MaxValue]
            : [.. ground.Turns.Select(turn => turn.Closed), .. world.Storm!.Hazards.Select(hazard => hazard.Flood).OfType<FloodRecord>().SelectMany(flood => new[] { flood.OmenClosed, flood.Closed })];
    }

    private static IEnumerable<string> ProblemsWhile(GeneratedMap map, MapGenerationRules rules, MatchFormat format, int closed)
    {
        SideId[] sides = [.. Enumerable.Range(0, map.HqCount).Select(index => (SideId)index)];
        MapTerrain open = map.Terrain.While(closed);
        List<float> nearestEnemies = [];
        List<float> nearestWork = [];
        foreach (SideId side in sides)
        {
            Vector3 hq = map.GetHqPosition(side);
            if (map.Terrain.IsAreaClosed(hq, rules.HqFootprint.X * 0.5f, rules.HqFootprint.Y * 0.5f, closed))
            {
                yield return $"With {closed} closed the HQ of {side} is under.";
                yield break;
            }

            Assert.True(open.TryWorldToCell(hq, out int x, out int z));
            var walk = GroundDistanceField.From(open, open.Index(x, z));
            float WayTo(SideId other) => walk.ApproachMeters(map.GetHqPosition(other), rules.HqFootprint, rules.InteractionReach);
            if (sides.Any(other => other != side && float.IsInfinity(WayTo(other))))
            {
                yield return $"With {closed} closed the HQ of {side} is cut off.";
                yield break;
            }

            nearestEnemies.Add(MatchFormats.EnemiesOf(format, side).Min(WayTo));
            nearestWork.Add(map.Clusters.SelectMany(cluster => cluster.Deposits)
                .Where(at => !map.Terrain.IsAreaClosed(at, rules.DepositFootprint.X * 0.5f, rules.DepositFootprint.Y * 0.5f, closed))
                .Min(at => walk.ApproachMeters(at, rules.DepositFootprint, rules.InteractionReach)));
        }

        // As fair as the Maps of any other world are on open ground.
        if (nearestEnemies.Min() < nearestEnemies.Max() * (1f - rules.EnemyHqDistanceTolerance))
        {
            yield return $"With {closed} closed the nearest enemies are at {string.Join(", ", nearestEnemies)} m.";
        }

        if (closed == int.MaxValue && rules.TimedLand?.Land.Channels != null)
        {
            float[] detours = [.. sides.Select(side => MeanWayToOthers(open, side) - MeanWayToOthers(map.Terrain, side))];
            float[] losses = [.. sides.Select(LossOf)];
            if (detours.Max() - detours.Min() > MostUnevenDetour || losses.Max() - losses.Min() > MostUnevenLoss)
            {
                yield return $"Lava makes the ways {string.Join(", ", detours)} m longer and takes {string.Join(", ", losses)} % of the ground near the HQs.";
            }
        }

        float MeanWayToOthers(MapTerrain ground, SideId side)
        {
            Assert.True(ground.TryWorldToCell(map.GetHqPosition(side), out int x, out int z));
            var walk = GroundDistanceField.From(ground, ground.Index(x, z));
            return sides.Where(other => other != side).Average(other => walk.ApproachMeters(map.GetHqPosition(other), rules.HqFootprint, rules.InteractionReach));
        }

        float LossOf(SideId side)
        {
            int[] near = [.. Enumerable.Range(0, map.Terrain.CellCount).Where(cell => map.Terrain.IsWalkable(cell) && Vector3.Distance(map.Terrain.CellCenter(cell), map.GetHqPosition(side)) <= HomeMeters)];
            return near.Count(cell => map.Terrain.MarkAt(cell) != 0) * 100f / near.Length;
        }

        if (nearestWork.Max() > NearbyMeters)
        {
            yield return $"With {closed} closed the nearest open Deposits are at {string.Join(", ", nearestWork)} m.";
        }
    }
}
