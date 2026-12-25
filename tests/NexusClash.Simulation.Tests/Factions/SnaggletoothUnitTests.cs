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
    [Fact]
    public void AWorkerCarriesTenScrapFromAWreckToTheHq()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId pile = match.AddPile(ShippedGoods.Scrap, new Vector3(-20f, 0f, -20f), 25, 120f);
        EntityId worker = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, -21f, -20f);

        Assert.True(TestOrders.For(match, MatchOrderKind.GatherPile, [worker], pile).Succeeded);

        SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Goods(match).Scrap > 0, 20f);
        Assert.Equal(10, SnaggletoothStage.Goods(match).Scrap);
        Assert.Equal(15, match.Piles.Single().Amount);
    }

    [Fact]
    public void AWorkerGathersFromItsOwnStationsAndFightsBackWithFive()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId station = SnaggletoothStage.Building(match, ShippedSnaggletooths.CrystalStation);
        match.AddDeposit(ShippedGoods.Crystal, new Vector3(0f, 0f, 4f), 50);
        EntityId worker = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 3f, 2f);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Goods(match)[ShippedGoods.Crystal] >= 10, 20f);

        EntityId enemy = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 12f, side: SideId.Orange);
        TestOrders.For(match, MatchOrderKind.Attack, [worker], enemy);
        SnaggletoothStage.SecondsUntil(match, () => match.GetUnit(enemy).Hp < 80, 10f);
        Assert.Equal(75, match.GetUnit(enemy).Hp);
    }

    [Fact]
    public void AStabberChargesWhoeverComesWithinEightMetresAndStabsForSevenEveryPointEightSeconds()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId stabber = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Stabber, 0f);
        EntityId far = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, 8.8f, side: SideId.Orange);
        match.SetAmmo(far, 0);
        SnaggletoothStage.Seconds(match, 2f);
        Assert.True(match.IsUnitIdle(stabber));
        Assert.Equal(75, match.GetUnit(far).Hp);

        EntityId near = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, 0f, 7f, SideId.Orange);
        match.SetAmmo(near, 0);
        SnaggletoothStage.SecondsUntil(match, () => match.GetUnit(near).Hp < 75, 5f);
        int[] hits = [.. SnaggletoothStage.Events(match, 4f).OfType<EntityDamaged>().Where(hit => hit.Target == near).Select(hit => hit.Amount)];

        Assert.All(hits, amount => Assert.Equal(7, amount));
        Assert.Equal(5, hits.Length);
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
            match.SetAmmo(boomer, 8);
        }

        OrderOutcome attack = TestOrders.For(match, MatchOrderKind.Attack, boomers, target);
        Assert.True(attack.Succeeded, $"{attack.Rejection}");

        ShotFired[] shots = [.. SnaggletoothStage.Events(match, 30f).OfType<ShotFired>()];

        Assert.NotEmpty(shots);
        Assert.All(shots, shot => Assert.Equal(1f, shot.BlastRadius));
        Assert.Contains(shots, shot => shot.Result == ShotResult.Hit);
        Assert.InRange(shots.Count(shot => shot.Result == ShotResult.Scattered), 1, shots.Length / 2);
        Assert.False(match.TryGetBuilding(target, out _));
    }

    [Fact]
    public void ARocketHurtsEveryoneWithinItsBlastForThirty()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId boomer = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, 0f);
        match.SetAmmo(boomer, 8);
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
        Assert.All(hits, hit => Assert.Equal(24, hit.Amount));
        Assert.InRange(hits.Length, 2, crowd.Length);
    }

    [Fact]
    public void ABoomerFillsItsEightRocketsWithScrapAtAScrapWorkshop()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId workshop = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop);
        EntityId boomer = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, 5f);
        match.SetAmmo(boomer, 0);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(scrap: 20));

        Assert.True(TestOrders.For(match, MatchOrderKind.Rearm, [boomer], workshop).Succeeded);
        SnaggletoothStage.SecondsUntil(match, () => match.GetUnit(boomer).Weapon!.Ammo == 8, 20f);

        Assert.Equal(12, SnaggletoothStage.Goods(match).Scrap);
    }

    [Theory]
    [InlineData("stabber", 4, 0, 8f, 2, 0)]
    [InlineData("boomer", 6, 4, 18f, 3, 2)]
    public void AWorkerBecomesAFighterAtTheFightPitAndGoesBackFreeForHalfItsCost(string job, int scrap, int crystal, float seconds, int scrapBack, int crystalBack)
    {
        DefinitionId fighter = new(job);
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId pit = SnaggletoothStage.Building(match, ShippedSnaggletooths.FightPit);
        EntityId unit = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 3f);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(crystal: crystal, scrap: scrap));

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [unit], pit, fighter)).Succeeded);
        SnaggletoothStage.SecondsUntil(match, () => match.CountInside(pit) == 1, 5f);
        float taken = SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, fighter) == 1, 30f);
        Assert.InRange(taken, seconds - 0.2f, seconds + 0.2f);
        Assert.True(SnaggletoothStage.Goods(match).IsEmpty);

        EntityId trained = match.Units.Single(each => each.Side == SideId.Cyan).Id;
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [trained], pit, ShippedSnaggletooths.Worker)).Succeeded);
        SnaggletoothStage.SecondsUntil(match, () => match.CountInside(pit) == 1, 5f);
        Assert.InRange(SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, ShippedSnaggletooths.Worker) == 1, 30f), 5.8f, 6.2f);
        Assert.Equal((scrapBack, crystalBack), (SnaggletoothStage.Goods(match).Scrap, SnaggletoothStage.Goods(match)[ShippedGoods.Crystal]));
    }

    [Theory]
    [InlineData("goblin_worker", 80, 3.5f)]
    [InlineData("stabber", 50, 4f)]
    [InlineData("boomer", 75, 3f)]
    public void AUnitHasItsHpAndWalksAtItsSpeed(string id, int hp, float speed)
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId unit = SnaggletoothStage.Unit(match, new DefinitionId(id), -10f);
        Assert.Equal(hp, match.GetUnit(unit).Hp);

        TestOrders.Move(match, [unit], new Vector3(20f, 0f, 0f));
        SnaggletoothStage.Seconds(match, 1f);
        float from = match.GetUnit(unit).Position.X;
        SnaggletoothStage.Seconds(match, 2f);

        Assert.InRange(match.GetUnit(unit).Position.X - from, (speed * 2f) - 0.2f, (speed * 2f) + 0.2f);
    }
}
