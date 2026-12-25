using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Snaggletooths' Units does, on the definitions the game ships.</summary>
public sealed class SnaggletoothUnitTests
{
    private static readonly UnitRecord _worker = ShippedDefinitions.Unit(ShippedSnaggletooths.Worker);
    private static readonly UnitRecord _stabber = ShippedDefinitions.Unit(ShippedSnaggletooths.Stabber);
    private static readonly UnitRecord _boomer = ShippedDefinitions.Unit(ShippedSnaggletooths.Boomer);

    [Fact]
    public void AWorkerCarriesScrapFromAWreckToTheHq()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        int load = _worker.Gathering!.CarryCapacity;
        EntityId pile = match.AddPile(ShippedGoods.Scrap, new Vector3(-20f, 0f, -20f), load + 15, 120f);
        EntityId worker = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, -21f, -20f);

        Assert.True(TestOrders.For(match, MatchOrderKind.GatherPile, [worker], pile).Succeeded);

        SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Goods(match).Scrap > 0, 20f);
        Assert.Equal(load, SnaggletoothStage.Goods(match).Scrap);
        Assert.Equal(15, match.Piles.Single().Amount);
    }

    [Fact]
    public void AWorkerGathersFromItsOwnStationsAndFightsBack()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId station = SnaggletoothStage.Building(match, ShippedSnaggletooths.CrystalStation);
        match.AddDeposit(ShippedGoods.Crystal, new Vector3(0f, 0f, 4f), 50);
        EntityId worker = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 3f, 2f);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Goods(match)[ShippedGoods.Crystal] >= _worker.Gathering!.CarryCapacity, 20f);

        EntityId enemy = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 12f, side: SideId.Orange);
        TestOrders.For(match, MatchOrderKind.Attack, [worker], enemy);
        SnaggletoothStage.SecondsUntil(match, () => match.GetUnit(enemy).Hp < _worker.MaxHp, 10f);
        Assert.Equal(_worker.MaxHp - _worker.Weapon!.Damage, match.GetUnit(enemy).Hp);
    }

    [Fact]
    public void AStabberChargesWhoeverComesNearAndStabsAtItsPace()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId stabber = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Stabber, 0f);
        EntityId far = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, _stabber.Weapon!.Charge!.EngageRange + 0.8f, side: SideId.Orange);
        match.SetAmmo(far, 0);
        SnaggletoothStage.Seconds(match, 2f);
        Assert.True(match.IsUnitIdle(stabber));
        Assert.Equal(_boomer.MaxHp, match.GetUnit(far).Hp);

        EntityId near = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, 0f, 7f, SideId.Orange);
        match.SetAmmo(near, 0);
        SnaggletoothStage.SecondsUntil(match, () => match.GetUnit(near).Hp < _boomer.MaxHp, 5f);
        int[] hits = [.. SnaggletoothStage.Events(match, 4f).OfType<EntityDamaged>().Where(hit => hit.Target == near).Select(hit => hit.Amount)];

        Assert.All(hits, amount => Assert.Equal(_stabber.Weapon.Damage, amount));
        Assert.Equal(4f / _stabber.Weapon.Interval, hits.Length, 1f);
    }

    [Fact]
    public void TwoStabbersTakeThePlaceOfOneUnit()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        SnaggletoothStage.Unit(match, ShippedSnaggletooths.Stabber, 0f);
        SnaggletoothStage.Unit(match, ShippedSnaggletooths.Stabber, 2f);
        Assert.Equal(UnitRecord.WholePlace, match.HalfPlacesUsedBy(SideId.Cyan));

        SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, 4f);
        Assert.Equal(2 * UnitRecord.WholePlace, match.HalfPlacesUsedBy(SideId.Cyan));
    }

    [Fact]
    public void ABoomersRocketsBurstAndSomeLandOffTheMark()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId[] boomers = [.. Enumerable.Range(0, 12).Select(i => SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, -7f, (i - 6) * 0.6f))];
        EntityId target = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hq, 2.5f, side: SideId.Orange);
        foreach (EntityId boomer in boomers)
        {
            match.SetAmmo(boomer, _boomer.Weapon!.Magazine!.Capacity);
        }

        OrderOutcome attack = TestOrders.For(match, MatchOrderKind.Attack, boomers, target);
        Assert.True(attack.Succeeded, $"{attack.Rejection}");

        ShotFired[] shots = [.. SnaggletoothStage.Events(match, 30f).OfType<ShotFired>()];

        Assert.NotEmpty(shots);
        Assert.All(shots, shot => Assert.Equal(_boomer.Weapon!.Blast!.Radius, shot.BlastRadius));
        Assert.Contains(shots, shot => shot.Result == ShotResult.Hit);
        Assert.InRange(shots.Count(shot => shot.Result == ShotResult.Scattered), 1, shots.Length / 2);
        Assert.False(match.TryGetBuilding(target, out _));
    }

    [Fact]
    public void ARocketHurtsEveryoneWithinItsBlast()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId boomer = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, 0f);
        match.SetAmmo(boomer, _boomer.Weapon!.Magazine!.Capacity);
        EntityId[] crowd = [.. Enumerable.Range(0, 3).Select(i => SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, 7f, (i - 1) * 0.7f, SideId.Orange))];
        foreach (EntityId each in crowd)
        {
            match.SetAmmo(each, 0);
        }

        List<TickEvent> events = [];
        while (!events.OfType<ShotFired>().Any(shot => shot.Result == ShotResult.Hit) && match.Tick < 400)
        {
            events = SnaggletoothStage.Events(match, 1f / TickRate.TicksPerSecond);
        }

        EntityDamaged[] hits = [.. events.OfType<EntityDamaged>()];
        Assert.All(hits, hit => Assert.Equal(_boomer.Weapon!.Damage, hit.Amount));
        Assert.InRange(hits.Length, 2, crowd.Length);
    }

    [Fact]
    public void ABoomerFillsItsMagazineWithScrapAtAScrapWorkshop()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId workshop = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop);
        EntityId boomer = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, 5f);
        match.SetAmmo(boomer, 0);
        int rockets = _boomer.Weapon!.Magazine!.Capacity;
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(scrap: rockets + 12));

        Assert.True(TestOrders.For(match, MatchOrderKind.Rearm, [boomer], workshop).Succeeded);
        SnaggletoothStage.SecondsUntil(match, () => match.GetUnit(boomer).Weapon!.Ammo == rockets, 20f);

        Assert.Equal(12, SnaggletoothStage.Goods(match).Scrap);
    }

    [Theory]
    [InlineData("stabber")]
    [InlineData("boomer")]
    public void AWorkerBecomesAFighterAtTheFightPitAndGoesBackFreeForAShareOfItsCost(string job)
    {
        DefinitionId fighter = new(job);
        RetrainRecord training = ShippedDefinitions.Retrain(ShippedSnaggletooths.FightPit, ShippedSnaggletooths.Worker, fighter);
        RetrainRecord back = ShippedDefinitions.Retrain(ShippedSnaggletooths.FightPit, fighter, ShippedSnaggletooths.Worker);
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId pit = SnaggletoothStage.Building(match, ShippedSnaggletooths.FightPit);
        EntityId unit = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 3f);
        TestMatches.SetGoods(match, SideId.Cyan, training.Cost);

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [unit], pit, fighter)).Succeeded);
        SnaggletoothStage.SecondsUntil(match, () => match.CountInside(pit) == 1, 5f);
        float taken = SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, fighter) == 1, 30f);
        Assert.Equal(training.Seconds, taken, 0.2f);
        Assert.True(SnaggletoothStage.Goods(match).IsEmpty);

        EntityId trained = match.Units.Single(each => each.Side == SideId.Cyan).Id;
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [trained], pit, ShippedSnaggletooths.Worker)).Succeeded);
        SnaggletoothStage.SecondsUntil(match, () => match.CountInside(pit) == 1, 5f);
        Assert.Equal(back.Seconds, SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, ShippedSnaggletooths.Worker) == 1, 30f), 0.2f);
        float share = match.Definitions.Rules.DeconstructRefundFraction;
        Assert.All(training.Cost, good => Assert.Equal(good.Amount * share, SnaggletoothStage.Goods(match)[good.Good], 0.99f)); // Rounded down.
    }
}
