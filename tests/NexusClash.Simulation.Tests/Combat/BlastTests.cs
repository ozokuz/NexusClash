using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>Shots that burst where they land and hurt every enemy near there, some of them off their mark.</summary>
public sealed class BlastTests
{
    private const int Damage = 30;
    private const float BlastRadius = 1f;
    private const float Scatter = 1.5f;

    private static readonly DefinitionId _rocketeer = new("test_rocketeer");
    private static readonly DefinitionId _dummy = new("test_dummy");
    private static readonly Vector3 _mark = new(5f, 0f, 0f);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AShotHurtsEveryEnemyWithinItsBlastAndNobodyOfItsOwnTeam(bool fromTurret)
    {
        Match match = OnFlatGround();
        EntityId target = match.SpawnUnit(SideId.Orange, _dummy, _mark);
        EntityId beside = match.SpawnUnit(SideId.Orange, _dummy, _mark + new Vector3(0f, 0f, 1.2f));
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, _mark + new Vector3(2.4f, 0f, 0f));
        EntityId outside = match.SpawnUnit(SideId.Orange, _dummy, _mark + new Vector3(0f, 0f, -1.4f));
        EntityId own = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _mark + new Vector3(0f, 0f, -0.6f));
        Shooter(match, fromTurret);

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 3);

        ShotFired shot = Assert.Single(events.OfType<ShotFired>());
        Assert.Equal((target, ShotResult.Hit, BlastRadius), (shot.Target, shot.Result, shot.BlastRadius));
        Assert.Equal(new[] { target, beside, station }.Order(), events.OfType<EntityDamaged>().Select(hit => hit.Target).Order());
        Assert.All(events.OfType<EntityDamaged>(), hit => Assert.Equal(Damage, hit.Amount));
        Assert.Equal(match.GetUnit(outside).MaxHp, match.GetUnit(outside).Hp);
        Assert.Equal(match.GetUnit(own).MaxHp, match.GetUnit(own).Hp);
    }

    [Fact]
    public void AShotAtABuildingBurstsAtItsWallNotInItsMiddle()
    {
        Match match = OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, _mark + new Vector3(1.5f, 0f, 0f));
        EntityId inFront = match.SpawnUnit(SideId.Orange, _dummy, _mark + new Vector3(-0.8f, 0f, 0f));
        EntityId behind = match.SpawnUnit(SideId.Orange, _dummy, _mark + new Vector3(3.5f, 0f, 0f));
        EntityId shooter = Shooter(match, fromTurret: false);
        TestOrders.For(match, MatchOrderKind.Attack, [shooter], station);

        TestMatches.RunTicks(match, 2);

        Assert.Equal(Damage, match.GetBuilding(station).MaxHp - match.GetBuilding(station).Hp);
        Assert.Equal(Damage, match.GetUnit(inFront).MaxHp - match.GetUnit(inFront).Hp);
        Assert.Equal(match.GetUnit(behind).MaxHp, match.GetUnit(behind).Hp);
    }

    [Fact]
    public void AboutItsShareOfShotsLandsOffTheMarkAndHurtsOnlyWhatIsNearWhereItLands()
    {
        const int shots = 1000;
        const float share = 0.25f;
        Match match = OnFlatGround(share, interval: 0.05f);
        EntityId target = match.SpawnUnit(SideId.Orange, _dummy, _mark);
        Shooter(match, fromTurret: false, ammo: shots);

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, (shots * 2) + 10);

        ShotFired[] fired = [.. events.OfType<ShotFired>()];
        Assert.Equal(shots, fired.Length);
        ShotFired[] astray = [.. fired.Where(shot => shot.Result == ShotResult.Scattered)];
        Assert.InRange(astray.Length / (float)shots, share - 0.05f, share + 0.05f);
        Assert.All(astray, shot => Assert.InRange(FlatDistance(shot.TargetPoint, _mark), 0f, Scatter + 0.001f));
        Assert.Contains(astray, shot => FlatDistance(shot.TargetPoint, _mark) > 1.3f);

        // 1.25 m from the middle of a Unit 0.25 m in radius is as far as a blast of 1 m still hurts it.
        int landedNear = astray.Count(shot => FlatDistance(shot.TargetPoint, _mark) <= BlastRadius + 0.25f);
        Assert.InRange(landedNear, 1, astray.Length - 1);
        Assert.Equal((shots - astray.Length + landedNear) * Damage, match.GetUnit(target).MaxHp - match.GetUnit(target).Hp);
    }

    [Fact]
    public void AShieldStopsTheShotForItsBearerButNotTheBlastForThoseBeside()
    {
        Match match = OnFlatGround(blockChance: 1f);
        EntityId target = match.SpawnUnit(SideId.Orange, _dummy, _mark);
        EntityId beside = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _mark + new Vector3(0f, 0f, 1.2f));
        Shooter(match, fromTurret: false);

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 3);

        Assert.Equal(ShotResult.Blocked, Assert.Single(events.OfType<ShotFired>()).Result);
        Assert.Equal(beside, Assert.Single(events.OfType<EntityDamaged>()).Target);
        Assert.Equal(match.GetUnit(target).MaxHp, match.GetUnit(target).Hp);
    }

    /// <summary>
    /// Its TargetPoint is where it landed, which the victim sees; the shooter's blast into the fog shows neither.
    /// The wire carries the blast.
    /// </summary>
    [Fact]
    public void ABlastShowsOnlyWithWhatItHitAndReachesAGuest()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId shooter = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-14f, 0f, 0f));
        EntityId target = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(14f, 0f, 0f));
        match.Fog.Refresh();
        ShotFired shot = new(0, SideId.Cyan, new Vector3(-14f, 1f, 0f), shooter, target, new Vector3(13f, 0.5f, 0f), ShotResult.Scattered, BlastRadius);

        UnseenShot victim = Assert.IsType<UnseenShot>(Assert.Single(Observer.FilterEvents([shot], null, match, Viewer.Of(SideId.Orange))));
        ShotFired own = Assert.IsType<ShotFired>(Assert.Single(Observer.FilterEvents([shot], null, match, Viewer.Of(SideId.Cyan))));

        Assert.Equal((BlastRadius, shot.TargetPoint), (victim.BlastRadius, victim.Position));
        Assert.Equal((0f, ShotResult.Hit), (own.BlastRadius, own.Result));
        using PacketWriter writer = new();
        TickEventCodec.WriteAll(writer, [shot, victim]);
        using PacketReader reader = new(writer.ToArray());
        Assert.Equal([shot, victim], TickEventCodec.ReadAll(reader));
    }

    [Theory]
    [InlineData(-1f, 0f, 0f)]
    [InlineData(1f, 1.5f, 1f)]
    [InlineData(1f, 0.5f, -1f)]
    public void ABlastWithImpossibleNumbersIsRefused(float radius, float chance, float distance) =>
        Assert.Throws<System.ArgumentException>(() => WithRocketeer(new BlastRecord(radius, chance, distance)));

    private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>A loaded shooter in the middle that fires once in these tests' few ticks.</summary>
    private static EntityId Shooter(Match match, bool fromTurret, int ammo = 1)
    {
        if (fromTurret)
        {
            CombatTestMatches.AddAmmo(match, SideId.Cyan, ammo);
            return match.AddBuilding(SideId.Cyan, TestMatches.Turret, Vector3.Zero);
        }

        EntityId shooter = match.SpawnUnit(SideId.Cyan, _rocketeer, Vector3.Zero);
        match.SetAmmo(shooter, ammo);
        return shooter;
    }

    private static Match OnFlatGround(float scatterChance = 0f, float interval = 1f, float blockChance = 0f) =>
        TestMatches.OnFlatGround(definitions: WithRocketeer(new BlastRecord(BlastRadius, scatterChance, Scatter), interval, blockChance));

    /// <summary>The test match's definitions with a Rocketeer and a Turret that fire blasts, and a tough fighter for them to pick as a target.</summary>
    private static MatchDefinitions WithRocketeer(BlastRecord blast, float interval = 1f, float blockChance = 0f)
    {
        MatchDefinitions from = TestMatches.Definitions();
        WeaponRecord rockets = new()
        {
            Damage = Damage,
            Interval = interval,
            Range = 8f,
            PicksTargets = true,
            Magazine = new MagazineRecord(1000, ShippedGoods.Ammo),
            Blast = blast,
        };
        UnitRecord unit = new() { Id = _rocketeer, MaxHp = 75, Speed = 3f, SightRange = 12f, InteractionReach = 1.25f, Weapon = rockets };
        return from.With(
            units: [.. from.Units, unit, unit with { Id = _dummy, MaxHp = 1_000_000, ShieldBlockChance = blockChance }],
            buildings: [.. from.Buildings.Select(b => b.Id == TestMatches.Turret ? b with { WeaponDamage = Damage, WeaponBlast = blast } : b)]);
    }
}
