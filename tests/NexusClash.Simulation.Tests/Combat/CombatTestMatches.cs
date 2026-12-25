using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>Matches and helpers for combat tests.</summary>
internal static class CombatTestMatches
{
    /// <summary>
    /// A 1v1 match on <see cref="TestElevationMaps.TwoLevelMap"/> with the given uphill miss chance and
    /// High-ground reveal; without Fog of war unless <paramref name="fogOfWar"/>.
    /// </summary>
    public static Match OnTwoLevelMap(float uphillMissChance, float revealSeconds = 2f, int seed = 4242, bool fogOfWar = false)
    {
        GeneratedMap map = TestElevationMaps.TwoLevelMap();
        MatchDefinitions shipped = TestMatches.Definitions();
        MatchDefinitions definitions = new(
            shipped.Rules with { UphillMissChance = uphillMissChance, HighGroundRevealSeconds = revealSeconds },
            new BotTuningRecord(),
            shipped.Goods,
            shipped.Units,
            shipped.Buildings,
            [],
            shipped.Factions,
            shipped.Modes,
            shipped.Environments);
        return new Match(new MatchStartSettings(MatchFormat.OneVsOne, seed) { Map = map, FogOfWar = fogOfWar }, definitions, TestMaps.Pathfinder(map.Terrain));
    }

    public static void AddAmmo(Match match, SideId side, int amount) => match.Goods.Deposit(side, GoodsContext.SideWide, ShippedGoods.Ammo, amount);

    public static int AmmoOf(Match match, SideId side) => TestMatches.GoodsOf(match, side).Ammo;

    /// <summary>Runs whole ticks, gathering every event they raise.</summary>
    public static List<TickEvent> RunTicksCollecting(Match match, int ticks)
    {
        List<TickEvent> events = new();
        for (int i = 0; i < ticks; i++)
        {
            events.AddRange(ScenarioKeyframes.Step(match).Events);
        }

        return events;
    }

    public static int ShotsBy(IEnumerable<TickEvent> events, EntityId shooter) => events.OfType<ShotFired>().Count(s => s.Shooter == shooter);
}
