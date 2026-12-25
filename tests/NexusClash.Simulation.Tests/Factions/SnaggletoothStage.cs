using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>Flat, bright ground with the shipped Snaggletooths' HQs in two corners, for what each of their Units and buildings does.</summary>
internal static class SnaggletoothStage
{
    public static readonly Vector3 CyanHq = new(-28f, 0f, -28f);

    public static Match OnFlatGround()
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(64f, 64f), Factions = [ShippedSnaggletooths.Id, ShippedSnaggletooths.Id] };

        // The test attackers shoot the Clankers' Ammo.
        Match match = new(settings, TestDamage.WithAttackers(ShippedDefinitions.For(ShippedSnaggletooths.Id, TestFactions.Clankers)), new DotRecastPathfinder(MapTerrain.CreateFlat(64, 64)));
        match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.Hq, CyanHq);
        match.AddBuilding(SideId.Orange, ShippedSnaggletooths.Hq, new Vector3(28f, 0f, 28f));
        TestMatches.SetGoods(match, SideId.Cyan, []);
        TestMatches.SetGoods(match, SideId.Orange, []);
        return match;
    }

    public static EntityId Unit(Match match, DefinitionId unit, float x, float z = 0f, SideId side = SideId.Cyan) => match.SpawnUnit(side, unit, new Vector3(x, 0f, z));

    public static EntityId Building(Match match, DefinitionId building, float x = 0f, float z = 0f, SideId side = SideId.Cyan) =>
        match.AddBuilding(side, building, new Vector3(x, 0f, z));

    public static int Count(Match match, DefinitionId unit) => match.Units.Count(each => each.Side == SideId.Cyan && each.IsAlive && each.Definition == unit);

    public static GoodAmounts Goods(Match match) => TestMatches.GoodsOf(match, SideId.Cyan);

    /// <summary>The seconds until <paramref name="done"/>, at most <paramref name="max"/>.</summary>
    public static float SecondsUntil(Match match, System.Func<bool> done, float max)
    {
        long start = match.Tick;
        Xunit.Assert.True(TestMatches.RunUntil(match, done, max), $"It didn't happen within {max} s.");
        return (match.Tick - start) / (float)TickRate.TicksPerSecond;
    }

    public static void Seconds(Match match, float seconds) => TestMatches.RunTicks(match, (int)System.MathF.Round(seconds * TickRate.TicksPerSecond));

    /// <summary>The events of the next <paramref name="seconds"/>.</summary>
    public static List<TickEvent> Events(Match match, float seconds) => Combat.CombatTestMatches.RunTicksCollecting(match, (int)System.MathF.Round(seconds * TickRate.TicksPerSecond));
}
