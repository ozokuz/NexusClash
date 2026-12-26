using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>Who gets hurt, where they rest, and what happens to their work meanwhile.</summary>
public sealed class HurtTests
{
    private static readonly Vector3 _place = new(-10f, 0f, 14f);

    /// <summary>Two at home when a Storm comes and one builds in it. The one caught rests at the HQ and builds on when it is well.</summary>
    [Fact]
    public void SomebodyCaughtInAStormRestsAtTheHqAndTakesUpItsWorkAgain()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId hq = TestColonies.HqOf(match);
        EntityId builder = TestColonies.WorkersOf(match)[0];
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, new Vector3(-8f, 0f, -12f)).Created;
        match.StageGoods(site, StoreRole.Site, match.Definitions.GetBuilding(TestColonies.Depot).Cost);
        TestOrders.For(match, MatchOrderKind.Build, [builder], site);
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 6f);

        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, hq, builder), 30f), "It never lay down at the HQ.");
        Assert.True(match.GetBuilding(site).IsUnderConstruction);
        Assert.Equal(HurtCause.Storm, TestInfirmaries.Anywhere(match, builder).Hurt!.Cause);

        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 120f), "It forgot its site.");
        Assert.True(TestInfirmaries.Anywhere(match, builder) is { Hurt: null, IsDamaged: false });
    }

    /// <summary>One of a crew is hurt outside. Another has its place at once, and it doesn't get that back while the other is in.</summary>
    [Fact]
    public void TheHurtHoldNoPlaceInACrew()
    {
        Match match = TestColonies.Begin();
        EntityId infirmary = match.AddBuilding(SideId.Cyan, TestInfirmaries.Infirmary, _place);
        EntityId first = TestColonies.WorkerBeside(match, infirmary, new Vector3(12f, 0f, 0f));
        EntityId second = TestColonies.WorkerBeside(match, infirmary, new Vector3(3f, 0f, 2f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [first], infirmary).Succeeded);
        TestInfirmaries.Wound(match, first);

        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [second], infirmary).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, infirmary, [second]), 15f));
        TestInfirmaries.SecondsToGetWell(match, first);
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);

        Assert.Equal(EntityId.None, TestInfirmaries.Anywhere(match, first).Inside);
        Assert.True(TestColonies.AreInside(match, infirmary, [second]));
    }

    [Fact]
    public void AnInfirmaryWithANurseHalvesTheRestAndMedicineEndsItAtOnce()
    {
        float atHome = SecondsWith(null);
        float cared = SecondsWith(0);
        Assert.InRange(cared, atHome * 0.4f, atHome * 0.7f);
        Assert.InRange(SecondsWith(1), 0f, atHome * 0.3f);

        static float SecondsWith(int? medicine)
        {
            Match match = TestColonies.Begin();
            EntityId patient = TestColonies.WorkersOf(match)[0];
            if (medicine is int kept)
            {
                EntityId infirmary = TestInfirmaries.AddInfirmary(match, new Vector3(-14f, 0f, 9f));
                match.StageGoods(infirmary, StoreRole.InTray, [new GoodAmount(TestInfirmaries.Medicine, kept)]);
            }

            TestInfirmaries.Wound(match, patient);
            float seconds = TestInfirmaries.SecondsToGetWell(match, patient);
            Assert.Null(match.FindGoodsError());
            return seconds;
        }
    }

    [Fact]
    public void ItsSideSaysWhoGetsTheLastMedicine()
    {
        Match match = TestColonies.Begin();
        EntityId infirmary = TestInfirmaries.AddInfirmary(match, _place);
        EntityId worker = TestColonies.WorkerBeside(match, infirmary, new Vector3(3f, 0f, 1f));
        EntityId fighter = match.SpawnUnit(SideId.Cyan, FighterOf(match), _place + new Vector3(-3f, 0f, 1f));
        Assert.Equal(OrderRejection.TreatsNobody, TestMatches.Order(match, SideId.Cyan, MatchOrder.TreatFirst(SideId.Cyan, TestColonies.HqOf(match), workers: true)).Rejection);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.TreatFirst(SideId.Cyan, infirmary, workers: true)).Succeeded);
        TestInfirmaries.Wound(match, fighter);
        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, infirmary, fighter), 30f), "The fighter never came.");
        TestInfirmaries.Wound(match, worker);
        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, infirmary, worker), 30f), "The Worker never came.");

        match.StageGoods(infirmary, StoreRole.InTray, [new GoodAmount(TestInfirmaries.Medicine, 1)]);
        TestMatches.RunTicks(match, 2);

        Assert.Null(TestInfirmaries.Anywhere(match, worker).Hurt);
        Assert.NotNull(TestInfirmaries.Anywhere(match, fighter).Hurt);
    }

    [Fact]
    public void TheHurtTakeNoWorkAndGoToBedOnceTheyAreWhereTheyWereSent()
    {
        Match match = TestColonies.Begin();
        EntityId hq = TestColonies.HqOf(match);
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, _place);
        EntityId unit = TestColonies.WorkersOf(match)[0];
        TestInfirmaries.Wound(match, unit);

        Assert.Equal(OrderRejection.IsHurt, TestOrders.For(match, MatchOrderKind.Crew, [unit], depot).Rejection);
        Assert.True(TestOrders.Move(match, [unit], new Vector3(-5f, 0f, 0f)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(TestInfirmaries.Anywhere(match, unit).Position, new Vector3(-5f, 0f, 0f)) < 1.5f, 40f), "It never went.");
        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, hq, unit), 40f), "It never went to bed.");
    }

    /// <summary>A building that has to let everybody out sends its patients to the next bed as hurt as they were.</summary>
    [Fact]
    public void PatientsOfABuildingThatFallsWalkToTheNextBed()
    {
        Match match = TestColonies.Begin();
        EntityId infirmary = TestInfirmaries.AddInfirmary(match, _place);
        EntityId patient = TestColonies.WorkerBeside(match, infirmary, new Vector3(3f, 0f, 1f));
        TestInfirmaries.Wound(match, patient);
        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, infirmary, patient), 30f));

        EntityId attacker = match.SpawnUnit(SideId.Orange, FighterOf(match), _place + new Vector3(4f, 0f, 0f));
        match.GetBuilding(infirmary).TakeDamage((int)(match.GetBuilding(infirmary).Hp * 0.7f), 0f);
        Assert.True(TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Orange, [attacker], infirmary).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInsideOf(infirmary).Count == 0, 20f));
        match.GetUnit(attacker).TakeDamage(10000);

        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, TestColonies.HqOf(match), patient), 60f), "It found no other bed.");
    }

    /// <summary>A fighter stays while somebody hits it. Then it goes to bed, and comes back to where it fought.</summary>
    [Fact]
    public void AFighterWithFewHpLeftGoesToBedAfterTheFightAndComesBack()
    {
        Match match = TestColonies.Begin();
        Vector3 wall = new(10f, 0f, 0f);
        EntityId fighter = match.SpawnUnit(SideId.Cyan, FighterOf(match), wall);
        EntityId enemy = match.SpawnUnit(SideId.Orange, FighterOf(match), wall + new Vector3(4f, 0f, 0f));
        match.GetUnit(fighter).TakeDamage(match.GetUnit(fighter).MaxHp / 2);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(fighter).Hurt != null, 30f), "Nothing hurt it.");
        Assert.Equal((HurtCause.Fight, EntityId.None), (match.GetUnit(fighter).Hurt!.Cause, match.GetUnit(fighter).Hurt!.Bed));
        match.GetUnit(enemy).TakeDamage(10000);

        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, TestColonies.HqOf(match), fighter), 60f), "It never went to bed.");
        TestInfirmaries.SecondsToGetWell(match, fighter);
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(TestInfirmaries.Anywhere(match, fighter).Position, wall) < 2f, 60f), "It never came back.");
    }

    /// <summary>Robots are repaired where Robots are, in their own Service Bay and in no Infirmary.</summary>
    [Fact]
    public void ARobotIsRepairedInAServiceBayAlone()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        Assert.False(match.FactionOf(SideId.Cyan).CanPlace(TestInfirmaries.Infirmary));
        EntityId bay = match.AddBuilding(SideId.Cyan, TestInfirmaries.ServiceBay, _place);
        EntityId robot = TestColonies.WorkerBeside(match, bay, new Vector3(3f, 0f, 1f));
        TestInfirmaries.Wound(match, robot);

        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, bay, robot), 30f));
        TestInfirmaries.SecondsToGetWell(match, robot);
    }

    [Fact]
    public void AGuestAndAKeyframeKnowEverythingAboutTheHurt()
    {
        Match match = Begin();
        MatchView own = Observer.Observe(match, Viewer.Of(SideId.Cyan)) with { Fog = null };
        Assert.Equal(own, MatchSnapshot.Decode(MatchSnapshot.Encode(own, [])).View);
        InsideUnitView patient = Assert.Single(own.Buildings.SelectMany(building => building.Detail?.Interior?.Units ?? []), unit => unit.HurtSeconds != null);
        Assert.True(patient.HurtSeconds > 0f);
        Assert.Contains(own.Units, unit => unit.Conditions.HasFlag(UnitConditionFlags.Hurt));

        TestKeyframes.AssertPlaysOn(match, () => TestColonies.Begin(), copy => TestMatches.RunTicks(copy, 90 * TickRate.TicksPerSecond));

        static Match Begin()
        {
            Match match = TestColonies.Begin();
            EntityId[] workers = TestColonies.WorkersOf(match);
            TestInfirmaries.Wound(match, workers[0]);
            Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, TestColonies.HqOf(match), workers[0]), 30f));
            TestOrders.WalkTo(match, workers[1], new Vector3(20f, 0f, 0f), 60f);
            TestInfirmaries.Wound(match, workers[1]);
            return match;
        }
    }

    private static DefinitionId FighterOf(Match match) => match.Definitions.Units.First(unit => unit.Weapon != null && unit.Gathering == null && unit.Hero == null).Id;
}
