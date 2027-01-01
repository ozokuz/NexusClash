using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>A shield blocks shots from Units and defence buildings with its authored chance, never melee strikes, and the same way in a Replay.</summary>
public sealed class ShieldTests
{
    private const int Shots = 2000;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItBlocksShotsAtAboutItsRateAndEachStillUsesItsGood(bool fromTurret)
    {
        Match match = OnFlatGround();
        CombatTestMatches.AddAmmo(match, SideId.Orange, Shots);
        int ammoBefore = CombatTestMatches.AmmoOf(match, SideId.Orange);
        EntityId shooter = fromTurret
            ? match.AddBuilding(SideId.Orange, TestMatches.Turret, Vector3.Zero)
            : match.SpawnUnit(SideId.Orange, TestDamage.Striker, Vector3.Zero);
        EntityId target = match.SpawnUnit(SideId.Cyan, TestMelee.Shieldbearer, new Vector3(4f, 0f, 0f));
        if (!fromTurret)
        {
            match.SetAmmo(shooter, Shots);
        }

        int damage = fromTurret ? match.Definitions.GetBuilding(TestMatches.Turret).WeaponDamage : 1;
        List<ShotFired> shots = [];
        for (int tick = 0; tick < (Shots * 2) + 10; tick++)
        {
            shots.AddRange(match.Step().Events.OfType<ShotFired>().Where(shot => shot.Shooter == shooter));
        }

        Assert.Equal(Shots, shots.Count);
        int blocked = shots.Count(shot => shot.Result == ShotResult.Blocked);
        Assert.InRange(blocked / (float)Shots, TestMelee.BlockChance - 0.04f, TestMelee.BlockChance + 0.04f);
        Assert.Equal((Shots - blocked) * damage, match.GetUnit(target).MaxHp - match.GetUnit(target).Hp);
        Assert.Equal(0, fromTurret ? CombatTestMatches.AmmoOf(match, SideId.Orange) - ammoBefore + Shots : match.GetUnit(shooter).Weapon!.Ammo);
    }

    [Fact]
    public void ItNeverBlocksMelee()
    {
        Match match = OnFlatGround();
        EntityId attacker = match.SpawnUnit(SideId.Orange, TestMelee.Swordsman, Vector3.Zero);
        EntityId target = match.SpawnUnit(SideId.Cyan, TestMelee.Shieldbearer, new Vector3(1f, 0f, 0f));
        match.SpawnUnit(SideId.Orange, TestMelee.Shieldbearer, new Vector3(2f, 0f, 0f));
        ulong random = match.Random.State;

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 9 * TickRate.TicksPerSecond);

        Assert.Empty(events.OfType<ShotFired>());
        Assert.InRange(events.OfType<EntityDamaged>().Count(hit => hit.Source == attacker && hit.Target == target), 8, 9);
        Assert.Equal(random, match.Random.State);
    }

    [Fact]
    public void ShotsAtATargetWithoutAShieldDrawNoRandomNumbers()
    {
        Match match = OnFlatGround();
        EntityId shooter = match.SpawnUnit(SideId.Orange, TestDamage.Striker, Vector3.Zero);
        match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, new Vector3(4f, 0f, 0f));
        match.SetAmmo(shooter, 20);
        ulong random = match.Random.State;

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 50);

        Assert.Equal(20, events.OfType<ShotFired>().Count(shot => shot.Hit));
        Assert.Equal(random, match.Random.State);
    }

    [Fact]
    public void ChargesAndBlocksPlayBackInSyncInAReplay()
    {
        Match match = OnGeneratedMap();
        MatchRunner runner = new(match, []);
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            EntityId enemyHq = match.StartingHqOf(side == SideId.Cyan ? SideId.Orange : SideId.Cyan);
            EntityId[] units = [.. match.Units.Where(unit => unit.Side == side).Select(unit => unit.Id)];
            // Two fight whom they meet; the third walks on past them, so that the enemy HQ has somebody to fire at.
            Vector3 point = match.GetBuilding(enemyHq).Position;
            match.Submit(side, new MatchOrder(MatchOrderKind.AttackMove, side, units[..2], Point: point));
            match.Submit(side, new MatchOrder(MatchOrderKind.Move, side, units[2..], Point: point));
        }

        bool charged = false;
        int blocks = 0;
        for (int tick = 0; tick < 90 * TickRate.TicksPerSecond && !(charged && blocks > 5); tick++)
        {
            blocks += runner.Step().Events.OfType<ShotFired>().Count(shot => shot.Result == ShotResult.Blocked);
            charged |= match.Units.Any(unit => unit.Weapon!.Charge is { Target.IsNone: false });
        }

        Assert.True(charged && blocks > 5, $"Charged: {charged}, blocks: {blocks}.");
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));

        ReplayPlayback playback = new(replay, OnGeneratedMap());
        playback.PlayToEnd();

        Assert.False(playback.IsOutOfSync);
        Assert.Equal(replay.Hashes.Count, playback.VerifiedHashCount);
    }

    /// <summary>The Turret fires every other tick, as the Striker does.</summary>
    private static Match OnFlatGround()
    {
        MatchDefinitions melee = TestMelee.Definitions();
        MatchDefinitions definitions = melee.With(buildings:
        [
            .. melee.Buildings.Select(building => building.Id == TestMatches.Turret ? building with { ShotInterval = 0.05f } : building),
        ]);
        return new Match(
            new MatchStartSettings(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(32f, 32f) },
            definitions,
            TestMaps.FlatPathfinder(32, 32));
    }

    /// <summary>Each Side opens with three Shieldbearers and an HQ that fires at whatever comes near.</summary>
    private static Match OnGeneratedMap()
    {
        MatchDefinitions melee = TestMelee.Definitions(OpenCountry.Definitions);
        MatchDefinitions definitions = melee.With(buildings:
        [
            .. melee.Buildings.Select(building => building.IsHq
                ? building with { WeaponDamage = 5, ShotInterval = 0.5f, WeaponRange = 12f, WeaponGood = ShippedGoods.Ammo }
                : building),
        ]).WithFaction(faction => faction with
        {
            OpeningUnits = [new OpeningUnits(TestMelee.Shieldbearer, 3)],
            OpeningGoods = [new GoodAmount(ShippedGoods.Ammo, 1000)],
        });
        const int seed = 4242;
        GeneratedMap map = TestMaps.Generate(TestMapSettings.Default, seed, OpenCountry.MapRules).Map!;
        return new Match(new MatchStartSettings(MatchFormat.OneVsOne, seed) { Map = map }, definitions, TestMaps.Pathfinder(map.Terrain));
    }
}
