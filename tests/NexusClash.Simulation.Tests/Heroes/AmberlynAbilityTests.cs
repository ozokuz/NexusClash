using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What Queen Amberlyn IV does, on the definitions the game ships.</summary>
public sealed class AmberlynAbilityTests
{
    private const AbilitySlot Jelly = AbilitySlot.FirstCombat;
    private const AbilitySlot Swarm = AbilitySlot.SecondCombat;
    private const AbilitySlot Decree = AbilitySlot.Support;

    private static readonly GuardedByUnits _guard = ShippedDefinitions.Effect<GuardedByUnits>(ShippedHeroes.Amberlyn);
    private static readonly AffectUnits _jelly = ShippedDefinitions.Effect<AffectUnits>(ShippedHeroes.Amberlyn);
    private static readonly SwarmUnit _swarm = ShippedDefinitions.Effect<SwarmUnit>(ShippedHeroes.Amberlyn);
    private static readonly ExtraNeighbours _decree = ShippedDefinitions.Effect<ExtraNeighbours>(ShippedHeroes.Amberlyn);
    private static readonly NeighboursRecord _neighbours = ShippedDefinitions.Create().GetFaction(ShippedCombhold.Id).Neighbours!;

    private static float JellySeconds => _jelly.Conditions[0].Seconds;

    private static Match WithQueen(out UnitState queen, float x = 0f)
    {
        Match match = CombholdStage.OnFlatGround();
        queen = Spawn(match, ShippedHeroes.Amberlyn, x);
        return match;
    }

    private static UnitState Spawn(Match match, DefinitionId unit, float x, float z = 0f, SideId side = SideId.Cyan) => match.GetUnit(CombholdStage.Unit(match, unit, x, z, side));

    /// <summary>What one hit of <paramref name="unit"/> takes with its damage times <paramref name="factor"/>.</summary>
    private static int Raised(UnitState unit, float factor) => (int)System.MathF.Round(ShippedDefinitions.Create().GetUnit(unit.Definition).Weapon!.Damage * factor);

    /// <summary>What the first hit of <paramref name="fighter"/> takes from an enemy building.</summary>
    private static int HitOn(Match match, UnitState fighter, EntityId building)
    {
        int hp = match.GetBuilding(building).Hp;
        TestOrders.For(match, MatchOrderKind.Attack, [fighter.Id], building);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(building).Hp < hp, 8f), "It never hit.");
        return hp - match.GetBuilding(building).Hp;
    }

    // --- Royal Guard --------------------------------------------------------------------------

    [Fact]
    public void BeesNearHerDealMoreDamageAndSheAndThoseFarAwayDoNot()
    {
        Match match = WithQueen(out UnitState queen);
        EntityId station = CombholdStage.Building(match, TestMatches.Station, 0f, 5f, SideId.Orange);
        UnitState bee = Spawn(match, ShippedCombhold.DroneGuard, 1f, 2f);

        Assert.Equal(Raised(bee, _guard.DamageFactor), HitOn(match, bee, station));
        Assert.Equal(Raised(queen, 1f), HitOn(match, queen, station));

        queen.Position = new Vector3(0f, 0f, -20f);
        TestOrders.Move(match, [queen.Id], queen.Position);
        CombholdStage.Seconds(match, 0.2f);
        Assert.Equal(Raised(bee, 1f), HitOn(match, bee, station));
    }

    [Fact]
    public void IdleFightersNearHerChargeWhoeverHitsHerAndWalkBack()
    {
        Match match = WithQueen(out UnitState queen);
        UnitState guard = Spawn(match, ShippedCombhold.DroneGuard, -6f);
        UnitState far = Spawn(match, ShippedCombhold.DroneGuard, -_guard.Radius - 3f);
        UnitState worker = Spawn(match, ShippedCombhold.Worker, 0f, -3f);
        UnitState busy = Spawn(match, ShippedCombhold.DroneGuard, -3f, 3f);
        TestOrders.Move(match, [busy.Id], new Vector3(-3f, 0f, 25f));
        // It stands past what the guards look out for by themselves, and within what they may walk.
        UnitState shooter = Spawn(match, TestDamage.Striker, 4.5f, 0f, SideId.Orange);
        match.SetAmmo(shooter.Id, 0);
        Vector3 post = guard.Position;
        CombholdStage.Seconds(match, 0.5f);
        Assert.Equal(CombatOrder.Idle, guard.Weapon!.Order);

        match.SetAmmo(shooter.Id, 5);
        TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Orange, [shooter.Id], queen.Id);
        CombholdStage.Seconds(match, 0.2f);

        Assert.Equal((CombatOrder.Charging, shooter.Id), (guard.Weapon.Order, guard.Weapon.Charge!.Target));
        Assert.Equal((CombatOrder.Idle, CombatOrder.Moving), (far.Weapon!.Order, busy.Weapon!.Order));
        Assert.False(worker.Mover.IsMoving);
        Assert.True(TestMatches.RunUntil(match, () => shooter.Hp < shooter.MaxHp - 100, 12f));

        TestHeroes.Kill(match, shooter.Id, SideId.Orange);
        Assert.True(TestMatches.RunUntil(match, () => guard.Weapon.Order == CombatOrder.Idle && Vector3.Distance(guard.Position, post) < 1f, 12f));
    }

    [Fact]
    public void AGuardKeepsToWhoHitHerPastANearerEnemyAndStaysWithinItsLeash()
    {
        Match match = WithQueen(out UnitState queen);
        UnitState guard = Spawn(match, ShippedCombhold.DroneGuard, -5f);
        CombholdStage.Seconds(match, 0.2f);
        UnitState shooter = Spawn(match, TestDamage.Striker, 5f, 0f, SideId.Orange);
        UnitState nearer = Spawn(match, TestDamage.Wrecker, 0f, 7f, SideId.Orange);
        match.SetAmmo(nearer.Id, 0);
        TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Orange, [shooter.Id], queen.Id);

        Assert.True(TestMatches.RunUntil(match, () => shooter.Hp < shooter.MaxHp - 15, 10f), "The guard never hit who hit her.");
        Assert.Equal(nearer.MaxHp, nearer.Hp);

        // From here the shooter is further off than the guard's leash.
        Match other = WithQueen(out queen);
        guard = Spawn(other, ShippedCombhold.DroneGuard, -_guard.Radius + 0.5f);
        shooter = Spawn(other, TestDamage.Striker, 6.5f, 0f, SideId.Orange);
        TestOrders.Submit(other, MatchOrderKind.Attack, SideId.Orange, [shooter.Id], queen.Id);
        CombholdStage.Seconds(other, 1f);
        Assert.Equal(CombatOrder.Idle, guard.Weapon!.Order);
    }

    // --- Royal Jelly --------------------------------------------------------------------------

    [Fact]
    public void RoyalJellyStrengthensOneUnitForAWhile()
    {
        Match match = WithQueen(out UnitState queen);
        EntityId station = CombholdStage.Building(match, TestMatches.Station, 0f, 5f, SideId.Orange);
        UnitState bee = Spawn(match, ShippedCombhold.DroneGuard, 0f, 2f);

        TestHeroes.MustCast(match, queen.Id, Jelly, target: bee.Id);

        Assert.Equal(60, bee.Conditions.Armour);
        Assert.Equal(Raised(bee, 1.5f), HitOn(match, bee, station)); // The stronger bonus counts, not both.
        TestOrders.Move(match, [bee.Id], bee.Position);
        CombholdStage.Seconds(match, JellySeconds);
        Assert.Equal(0, bee.Conditions.Armour);
        Assert.Equal(Raised(bee, _guard.DamageFactor), HitOn(match, bee, station));
    }

    [Fact]
    public void AStingerUnderRoyalJellySurvivesOneStrike()
    {
        Match match = WithQueen(out UnitState queen);
        EntityId station = CombholdStage.Building(match, TestMatches.Hq, 0f, 6f, SideId.Orange);
        UnitState stinger = Spawn(match, ShippedCombhold.Stinger, 0f, 2f);
        TestHeroes.MustCast(match, queen.Id, Jelly, target: stinger.Id);

        Assert.Equal(Raised(stinger, 1.5f), HitOn(match, stinger, station));
        Assert.True(stinger.IsAlive);
        Assert.Equal(Raised(stinger, 1.5f), HitOn(match, stinger, station));
        Assert.False(stinger.IsAlive);

        UnitState late = Spawn(match, ShippedCombhold.Stinger, 0f, 2f);
        CombholdStage.Seconds(match, 20f);
        TestHeroes.MustCast(match, queen.Id, Jelly, target: late.Id);
        CombholdStage.Seconds(match, JellySeconds + 0.1f);
        HitOn(match, late, station);
        Assert.False(late.IsAlive);
    }

    [Fact]
    public void RoyalJellyIsRefusedForHeroesEnemiesAndUnitsOutOfReach()
    {
        Match match = WithQueen(out UnitState queen);
        UnitState far = Spawn(match, ShippedCombhold.DroneGuard, 10f);
        UnitState enemy = Spawn(match, TestMatches.Worker, 3f, 0f, SideId.Orange);

        Assert.False(TestHeroes.Cast(match, queen.Id, Jelly, target: queen.Id).Succeeded);
        Assert.False(TestHeroes.Cast(match, queen.Id, Jelly, target: enemy.Id).Succeeded);
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, queen.Id, Jelly, target: far.Id).Rejection);
        Assert.Equal(0f, queen.Hero!.CooldownOf(Jelly));
    }

    // --- Swarm --------------------------------------------------------------------------------

    [Fact]
    public void ASwarmFollowsItsUnitStingsItAndShortensItsSightEvenAfterHerDeath()
    {
        Match match = WithQueen(out UnitState queen);
        UnitState enemy = Spawn(match, TestDamage.Striker, 8f, 0f, SideId.Orange);
        UnitState beside = Spawn(match, TestDamage.Striker, 8f, 1f, SideId.Orange);
        match.SetAmmo(enemy.Id, 0);
        match.SetAmmo(beside.Id, 0);
        TestHeroes.MustCast(match, queen.Id, Swarm, target: enemy.Id);
        TestOrders.Move(match, SideId.Orange, [enemy.Id], new Vector3(8f, 0f, 20f));
        TestHeroes.Kill(match, queen.Id);
        CombholdStage.Seconds(match, 1f);

        Assert.Equal(_swarm.SightRange, enemy.Conditions.SightLimit);
        Assert.Null(beside.Conditions.SightLimit);
        Assert.InRange(Vector3.Distance(Assert.Single(match.AbilityAreas).Position, enemy.Position), 0f, 0.5f);

        CombholdStage.Seconds(match, _swarm.Seconds);
        Assert.Equal((36, 0), (enemy.MaxHp - enemy.Hp, beside.MaxHp - beside.Hp)); // 6 for each of 6 seconds.
        Assert.Null(enemy.Conditions.SightLimit);
        Assert.Empty(match.AbilityAreas);
    }

    [Fact]
    public void ASwarmEndsWithItsUnitAndIsRefusedWhereSheMayNotCastIt()
    {
        Match match = TestHeroes.Match(ShippedCombhold.Id, fogOfWar: true);
        UnitState queen = Spawn(match, ShippedHeroes.Amberlyn, 0f);
        UnitState friend = Spawn(match, ShippedCombhold.Worker, 3f);
        UnitState enemy = Spawn(match, TestMatches.Worker, 9f, 0f, SideId.Orange);
        UnitState far = Spawn(match, TestMatches.Worker, 0f, 11.5f, SideId.Orange);
        UnitState hidden = Spawn(match, TestMatches.Worker, 0f, -25f, SideId.Orange);
        CombholdStage.Seconds(match, 0.2f);

        Assert.False(TestHeroes.Cast(match, queen.Id, Swarm, target: friend.Id).Succeeded);
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, queen.Id, Swarm, target: far.Id).Rejection);
        Assert.Equal(OrderRejection.TargetNotVisible, TestHeroes.Cast(match, queen.Id, Swarm, target: hidden.Id).Rejection);
        Assert.Equal(0f, queen.Hero!.CooldownOf(Swarm));

        TestHeroes.MustCast(match, queen.Id, Swarm, target: enemy.Id);
        TestHeroes.Kill(match, enemy.Id, SideId.Orange);
        CombholdStage.Seconds(match, 0.1f);
        Assert.Empty(match.AbilityAreas);
    }

    [Fact]
    public void ASwarmGoesOnStingingAUnitThatWentInside()
    {
        Match match = TestHeroes.Match(ShippedCombhold.Id, ShippedElarans.Id);
        UnitState queen = Spawn(match, ShippedHeroes.Amberlyn, 0f);
        EntityId barracks = CombholdStage.Building(match, ShippedElarans.Barracks, 8f, 0f, SideId.Orange);
        UnitState worker = Spawn(match, ShippedElarans.Worker, 8f, 3f, SideId.Orange);
        TestMatches.SetGoods(match, SideId.Orange, ShippedDefinitions.Retrain(ShippedElarans.Barracks, ShippedElarans.Worker, ShippedElarans.Guard).Cost);
        TestHeroes.MustCast(match, queen.Id, Swarm, target: worker.Id);
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.Retrain(SideId.Orange, [worker.Id], barracks, ShippedElarans.Guard)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !worker.Inside.IsNone, 3f));
        int hp = worker.Hp;

        CombholdStage.Seconds(match, 2f);

        Assert.False(worker.Inside.IsNone);
        Assert.Equal(hp - (2 * _swarm.DamagePerSecond), worker.Hp);
    }

    // --- Royal Presence -----------------------------------------------------------------------

    /// <summary>Where the next Worker of a Hex Hive at the origin arrives.</summary>
    private static Vector3 NextArrival(Match match)
    {
        int workers = CombholdStage.Count(match, ShippedCombhold.Worker);
        Assert.True(TestMatches.RunUntil(match, () => CombholdStage.Count(match, ShippedCombhold.Worker) > workers, 90f), "Nobody arrived.");
        return match.Units.Last(unit => unit.Definition == ShippedCombhold.Worker).Position;
    }

    [Fact]
    public void WorkersArriveBesideHerWhileSheIsIdleAndAtTheirBuildingOtherwise()
    {
        Match match = WithQueen(out UnitState queen, x: 20f);
        CombholdStage.Building(match, ShippedCombhold.HexHive);

        Assert.InRange(Vector3.Distance(NextArrival(match), queen.Position), 0.5f, 2f);

        TestOrders.For(match, MatchOrderKind.Attack, [queen.Id], match.Buildings.First(building => building.Side == SideId.Orange).Id);
        Assert.True(Vector3.Distance(NextArrival(match), queen.Position) > 5f);

        TestHeroes.Kill(match, queen.Id);
        Vector3 at = NextArrival(match);
        Assert.True(Vector3.Distance(at, Vector3.Zero) < 5f || Vector3.Distance(at, CombholdStage.CyanHq) < 5f);
    }

    [Fact]
    public void AWorkerThatHasNoRoomBesideHerComesOutAtItsBuilding()
    {
        Match match = CombholdStage.OnFlatGround();
        CombholdStage.Building(match, ShippedCombhold.HexHive);

        // Four buildings close in the one cell she stands in.
        BuildingRecord yard = ShippedDefinitions.Create().GetBuilding(ShippedCombhold.RoyalYard);
        Assert.Equal(yard.WidthCells, yard.DepthCells);
        float near = (yard.WidthCells - 1f) / 2f;
        float far = (yard.WidthCells + 1f) / 2f;
        Vector3 middle = Vector3.Zero;
        foreach ((float x, float z) in new[] { (near, far), (far, -near), (-near, -far), (-far, near) })
        {
            middle += match.GetBuilding(CombholdStage.Building(match, ShippedCombhold.RoyalYard, 20f + x, z)).Position / 4f;
        }

        UnitState queen = Spawn(match, ShippedHeroes.Amberlyn, middle.X, middle.Z);
        Vector3 at = NextArrival(match);

        Assert.True(Vector3.Distance(queen.Position, middle) < 0.1f);
        Assert.True(Vector3.Distance(at, Vector3.Zero) < 5f || Vector3.Distance(at, CombholdStage.CyanHq) < 5f, $"It came out at {at}.");
    }

    // --- Royal Decree -------------------------------------------------------------------------

    private static NeighbourBonus BonusOf(Match match, EntityId building) => TestKeepers.BonusOf(match, building)!.Value;

    [Fact]
    public void ADecreedBuildingCountsTwoMoreFittingNeighboursForAWhile()
    {
        Match match = WithQueen(out UnitState queen);
        EntityId yard = CombholdStage.Building(match, ShippedCombhold.RoyalYard, 4f, 6f);
        EntityId beside = CombholdStage.Building(match, ShippedCombhold.HexHive, 4f, 9f);
        NeighbourBonus before = BonusOf(match, yard);
        NeighbourBonus others = BonusOf(match, beside);

        TestHeroes.MustCast(match, queen.Id, Decree, target: yard);

        NeighbourBonus during = BonusOf(match, yard);
        Assert.Equal((before.Count, before.Fitting, 2), (during.Count, during.Fitting, during.Extra));
        Assert.Equal(before.Share + 0.32f, during.Share, 4);
        Assert.Equal(others, BonusOf(match, beside)); // It gives nothing to those it touches.

        CombholdStage.Seconds(match, _decree.Seconds - 0.2f);
        Assert.Equal(during, BonusOf(match, yard));
        CombholdStage.Seconds(match, 0.3f);
        Assert.Equal(before, BonusOf(match, yard));
    }

    [Fact]
    public void ADecreeSpeedsUpRetraining()
    {
        float plain = RetrainSeconds(decreed: false);
        Assert.Equal(plain / 1.32f, RetrainSeconds(decreed: true), 0.2f);

        static float RetrainSeconds(bool decreed)
        {
            Match match = WithQueen(out UnitState queen);
            EntityId yard = CombholdStage.Building(match, ShippedCombhold.RoyalYard, 4f, 6f);
            TestMatches.SetGoods(match, SideId.Cyan, ShippedDefinitions.Retrain(ShippedCombhold.RoyalYard, ShippedCombhold.Worker, ShippedCombhold.DroneGuard).Cost);
            EntityId worker = CombholdStage.Unit(match, ShippedCombhold.Worker, 4f, 3f);
            TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [worker], yard, ShippedCombhold.DroneGuard));
            Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count > 0, 5f));
            if (decreed)
            {
                TestHeroes.MustCast(match, queen.Id, Decree, target: yard);
            }

            return CombholdStage.SecondsUntil(match, () => match.UnitsInside.Count == 0, 40f);
        }
    }

    /// <summary>With six fitting neighbours and a Decree a Honey Press would be saved 128% of all damage.</summary>
    [Fact]
    public void ADecreeNeverMakesABuildingHealOrUnhurtable()
    {
        Match match = WithQueen(out UnitState queen);
        EntityId press = match.AddBuilding(SideId.Cyan, ShippedCombhold.HoneyPress, new BuildPlacement(40, 40, BuildRotation.Deg0));
        BuildingState built = match.GetBuilding(press);
        float reach = (built.Footprint.X * 0.5f) + (ShippedDefinitions.Building(ShippedCombhold.HexHive).WidthCells * 0.5f);
        foreach (Vector3 side in new[] { new Vector3(reach, 0f, 0f), new Vector3(-reach, 0f, 0f), new Vector3(0f, 0f, reach), new Vector3(0f, 0f, -reach) })
        {
            match.AddBuilding(SideId.Cyan, ShippedCombhold.HexHive, built.Position + side);
        }

        queen.Position = built.Position + new Vector3(8f, 0f, 0f);
        Assert.Equal(4, BonusOf(match, press).Fitting);
        TestHeroes.MustCast(match, queen.Id, Decree, target: press);

        NeighbourBonus bonus = BonusOf(match, press);
        Assert.Equal(1f - _neighbours.LeastDamageTaken, bonus.Share, 4); // 64% and 32% more: right at the edge.
        Assert.Equal(_neighbours.LeastDamageTaken, NeighbourBonus.Of(_neighbours, ShippedDefinitions.Building(ShippedCombhold.HoneyPress), 6, 6, 2).DamageTakenFactor, 4);
        int hp = built.Hp;
        TestDamage.Deal(match, press, 20);
        Assert.InRange(hp - built.Hp, 15, 20); // Every hit of 1 still takes 1; it heals a little meanwhile.
    }

    [Fact]
    public void ADecreeIsRefusedWhereItWouldDoNothing()
    {
        Match match = WithQueen(out UnitState queen);
        EntityId site = match.AddBuilding(SideId.Cyan, ShippedCombhold.HexHive, new Vector3(5f, 0f, 0f), underConstruction: true);
        EntityId enemys = CombholdStage.Building(match, TestMatches.Station, 0f, 5f, SideId.Orange);
        EntityId far = CombholdStage.Building(match, ShippedCombhold.HexHive, 0f, -20f);

        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, queen.Id, Decree, target: site).Rejection);
        Assert.False(TestHeroes.Cast(match, queen.Id, Decree, target: enemys).Succeeded);
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, queen.Id, Decree, target: far).Rejection);
        Assert.Equal(0f, queen.Hero!.CooldownOf(Decree));

        // A Faction without the rule has nothing to count.
        Match clankers = TestHeroes.Match(TestHeroes.Clankers);
        UnitState guest = Spawn(clankers, ShippedHeroes.Amberlyn, -20f, -20f);
        EntityId hq = clankers.Buildings[0].Id;
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(clankers, guest.Id, Decree, target: hq).Rejection);
    }

    [Fact]
    public void AKeyframeKeepsHerSwarmHerJellyHerDecreeAndWhomHerGuardsCharge()
    {
        Match match = Staged();
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Match resumed = Staged();
        CombholdStage.Seconds(resumed, 3f);
        resumed.RestoreKeyframe(keyframe);
        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());

        CombholdStage.Seconds(match, 22f);
        CombholdStage.Seconds(resumed, 22f);

        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());

        static Match Staged()
        {
            Match match = WithQueen(out UnitState queen);
            EntityId yard = CombholdStage.Building(match, ShippedCombhold.RoyalYard, 4f, 6f);
            UnitState guard = Spawn(match, ShippedCombhold.DroneGuard, -5f);
            UnitState stinger = Spawn(match, ShippedCombhold.Stinger, -2f, -2f);
            UnitState enemy = Spawn(match, TestDamage.Striker, 4.5f, 0f, SideId.Orange);
            match.SetAmmo(enemy.Id, 40);
            TestHeroes.MustCast(match, queen.Id, Jelly, target: stinger.Id);
            TestHeroes.MustCast(match, queen.Id, Swarm, target: enemy.Id);
            TestHeroes.MustCast(match, queen.Id, Decree, target: yard);
            TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Orange, [enemy.Id], queen.Id);
            CombholdStage.Seconds(match, 0.2f);
            Assert.True(guard.Weapon!.Charge!.IsCalled);
            return match;
        }
    }
}
