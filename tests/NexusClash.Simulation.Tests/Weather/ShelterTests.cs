using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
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

namespace NexusClash.Simulation.Tests.Weather;

/// <summary>The bell, the places inside, who is left out, and what everybody does after the all-clear.</summary>
public sealed class ShelterTests
{
    private const string TwoInHq = "modes.long_combined.Weather.HqPlaces=2";

    [Fact]
    public void WithTooFewPlacesTheNearestGetThemAndTheStormHarmsTheOthers()
    {
        Match match = TestColonies.Begin(changes: TwoInHq);
        EntityId hq = TestColonies.HqOf(match);
        EntityId far = TestColonies.WorkerBeside(match, hq, new Vector3(30f, 0f, 0f));
        match.StageWeather(WeatherPhase.Omen);

        SideShelterView before = OwnShelterOf(match);
        Assert.Equal((2, 5, far), (before.FreePlaces, before.Outside, before.Farthest));

        TestWeather.RingAndWait(match);
        UnitState[] inside = [.. match.UnitsInsideOf(hq)];
        match.StageWeather(WeatherPhase.Storm);
        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);

        Assert.Equal(2, inside.Length);
        Assert.All(inside, unit => Assert.Equal(unit.MaxHp, unit.Hp));
        Assert.Equal(3, TestWeather.Outside(match).Length);
        Assert.All(TestWeather.Outside(match), unit => Assert.True(unit.Hp < unit.MaxHp));
    }

    /// <summary>Whoever went to bed at the HQ before the Storm is safe there, and takes a place like anybody else.</summary>
    [Fact]
    public void APatientTakesOneOfThePlacesTheBellGivesOut()
    {
        Match match = TestColonies.Begin(changes: TwoInHq);
        EntityId hq = TestColonies.HqOf(match);
        EntityId patient = TestColonies.WorkersOf(match)[0];
        TestInfirmaries.Wound(match, patient);
        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, hq, patient), 30f), "It never lay down at the HQ.");
        match.StageWeather(WeatherPhase.Omen);
        Assert.Equal(1, OwnShelterOf(match).FreePlaces);

        TestWeather.RingAndWait(match);

        Assert.Equal(2, match.UnitsInsideOf(hq).Count());
        Assert.Contains(match.UnitsInsideOf(hq), unit => unit.Id == patient);
    }

    /// <summary>A bell that nobody rings costs a lot, but not everybody.</summary>
    [Fact]
    public void WithoutABellAndABedWhoIsBadlyHurtRunsForAShelter()
    {
        Match match = TestColonies.Begin(changes: "modes.long_combined.Weather.HqPlaces=0");
        EntityId shelter = TestWeather.AddShelter(match, new Vector3(-10f, 0f, 10f));
        match.StageWeather(WeatherPhase.Storm, number: 6);

        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        Assert.Empty(match.UnitsInsideOf(shelter));
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInsideOf(shelter).Any(), 120f), "They stay out until the Storm kills them.");

        // Its player may send it out again all the same.
        UnitState sent = match.UnitsInsideOf(shelter).First();
        Vector3 place = match.GetBuilding(shelter).Position + new Vector3(8f, 0f, 0f);
        Assert.True(TestOrders.Move(match, SideId.Cyan, [sent.Id], place).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(sent.Position, place) < 1.5f, 15f), "It never went where it was sent.");
        Assert.True(TestMatches.RunUntil(match, () => sent.Inside == shelter, 30f), "It stayed out.");
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.All(unit => unit.Refuge == null), 160f), "They stayed in after the Storm.");
    }

    /// <summary>A meal takes it out of its crew only for a while, and so does a Storm on the way there.</summary>
    [Fact]
    public void WhoIsBadlyHurtOnTheWayToAMealComesBackToItsCrewAfterTheStorm()
    {
        Match match = TestColonies.Begin(changes: "modes.long_combined.People.MealSeconds=60");
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(TestMoods.Rations, 100)]);
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(4f, 0f, 0f));
        EntityId[] crew = TestColonies.Crew(match, sawmill);
        Assert.True(TestMatches.RunUntil(match, () => match.Units.Any(unit => crew.Contains(unit.Id) && unit.NeedTrip != null), 120f));
        UnitState eater = match.Units.First(unit => crew.Contains(unit.Id));
        eater.TakeDamage(eater.Hp - (eater.MaxHp * 2 / 5));
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 20f);

        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Null(eater.NeedTrip);
        Assert.True(TestMatches.RunUntil(match, () => eater.Inside == sawmill && eater.IsOfCrew, 300f), "It forgot its crew.");
    }

    [Fact]
    public void AShelterBrokenInTheStormLetsEveryoneOutIntoItAndTheBellFindsThemOtherPlaces()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, changes: "modes.long_combined.Weather.HqPlaces=1");
        EntityId shelter = TestWeather.AddShelter(match, new Vector3(-10f, 0f, 10f));
        match.StageWeather(WeatherPhase.Omen);
        TestWeather.RingAndWait(match);
        Assert.Empty(TestWeather.Outside(match));
        match.StageWeather(WeatherPhase.Storm);

        EntityId attacker = TestCaster.Shooter(match, SideId.Orange, match.GetBuilding(shelter).Position + new Vector3(3f, 0f, 0f));
        match.GetBuilding(shelter).TakeDamage((int)(match.GetBuilding(shelter).Hp * 0.7f), 0f);
        Assert.Equal(OrderRejection.None, TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Orange, [attacker], shelter).Rejection);
        ShelterBroken? broken = null;
        for (int i = 0; i < 20 * TickRate.TicksPerSecond && broken == null; i++)
        {
            broken = match.Step().Events.OfType<ShelterBroken>().FirstOrDefault();
        }

        Assert.Equal(SideId.Orange, broken?.By);
        Assert.NotEmpty(TestWeather.Outside(match));
        EntityId second = TestWeather.AddShelter(match, new Vector3(-10f, 0f, -10f));
        Assert.True(TestMatches.RunUntil(match, () => TestWeather.Outside(match).Length == 0, 30f), "Nobody found the second Shelter.");
        Assert.NotEmpty(match.UnitsInsideOf(second));
    }

    [Fact]
    public void AnOrderCallsSomebodyOutWhoComesBackInWhenItIsDone()
    {
        Match match = TestColonies.Begin();
        match.StageWeather(WeatherPhase.Storm);
        TestWeather.RingAndWait(match);
        EntityId hq = TestColonies.HqOf(match);
        EntityId called = match.UnitsInsideOf(hq)[0].Id;

        Assert.False(TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [called], hq).Succeeded);
        Assert.Equal(hq, match.UnitsInsideOf(hq)[0].Inside);

        Assert.True(TestOrders.Move(match, SideId.Cyan, [called], new Vector3(-5f, 0f, 0f)).Succeeded);
        Assert.True(match.TryGetUnit(called, out UnitState unit));
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(unit.Position, new Vector3(-5f, 0f, 0f)) < 1.5f, 40f), "It never went where it was sent.");
        unit.TakeDamage(1); // Nobody recovers at the HQ in a Storm, so that doesn't keep it outside.
        Assert.True(TestMatches.RunUntil(match, () => unit.Inside == hq, 40f), "It stayed out.");
    }

    [Fact]
    public void TheAllClearSendsEveryoneBackToWhatTheyDid()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId[] workers = TestColonies.WorkersOf(match);
        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, new Vector3(-8f, 0f, -12f));
        EntityId site = placed.Created;
        match.StageGoods(site, StoreRole.Site, match.Definitions.GetBuilding(TestColonies.Depot).Cost);
        TestOrders.For(match, MatchOrderKind.Build, [workers[0]], site);
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 20f);
        TestWeather.RingAndWait(match);
        float built = match.GetBuilding(site).ConstructionElapsed;
        Assert.True(match.GetBuilding(site).IsUnderConstruction);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(built, match.GetBuilding(site).ConstructionElapsed);

        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 60f), "The Builder didn't go back to its site.");
        Assert.Empty(match.UnitsInsideOf(TestColonies.HqOf(match)));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>An HQ takes only haulers who stand near it, so those who come out of a far Shelter have to know for whom they hauled.</summary>
    [Fact]
    public void HaulersComeBackToTheirHqFromAFarShelter()
    {
        Match match = TestColonies.Begin(haulers: 2, changes: "modes.long_combined.Weather.HqPlaces=0");
        EntityId hq = TestColonies.HqOf(match);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        List<EntityId> haulers = match.Stores!.HaulersOf(hq);
        Assert.Equal(2, haulers.Count);
        EntityId shelter = match.AddBuilding(SideId.Cyan, TestWeather.Shelter, match.GetBuilding(hq).Position + new Vector3(match.Mode.Stores!.DepotReach + 14f, 0f, 0f));
        match.StageWeather(WeatherPhase.Omen);
        TestWeather.RingAndWait(match);
        Assert.True(TestColonies.AreInside(match, shelter, [.. haulers]));
        Assert.Empty(match.Stores.HaulersOf(hq));

        TestWeather.AllClear(match);
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);

        Assert.Equal(haulers, match.Stores.HaulersOf(hq));
    }

    /// <summary>All without a bell: it moves to another building, loses its place there, finds the next, and builds on after the Storm.</summary>
    [Fact]
    public void SomebodySentInKeepsItsWorkThroughEveryPlaceItHas()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId hq = TestColonies.HqOf(match);
        EntityId shelter = TestWeather.AddShelter(match, new Vector3(-10f, 0f, 10f));
        EntityId builder = TestColonies.WorkersOf(match)[0];
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, new Vector3(-8f, 0f, -12f)).Created;
        match.StageGoods(site, StoreRole.Site, match.Definitions.GetBuilding(TestColonies.Depot).Cost);
        TestOrders.For(match, MatchOrderKind.Build, [builder], site);
        match.StageWeather(WeatherPhase.Storm);
        SendInto(hq);
        SendInto(shelter);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, shelter).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, hq, [builder]), 30f), "It found no other place.");

        match.StageWeather(WeatherPhase.Storm, secondsLeft: 1f);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 150f), "The Builder forgot its site."); // The Storm hurt it on its way, so it rests first.

        void SendInto(EntityId building)
        {
            Assert.True(TestOrders.Submit(match, MatchOrderKind.TakeShelter, SideId.Cyan, [builder], building).Succeeded);
            Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, building, [builder]), 30f), "It never got in.");
        }
    }

    [Fact]
    public void ACrewStaysWhereItWorksAndIsSafeThere()
    {
        Match match = TestColonies.Begin();
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(0f, 0f, 12f));
        EntityId[] crew = TestColonies.Crew(match, mill);
        match.StageWeather(WeatherPhase.Storm);
        TestWeather.RingAndWait(match);
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);

        Assert.True(TestColonies.AreInside(match, mill, crew));
        Assert.All(match.UnitsInsideOf(mill), unit => Assert.Equal(unit.MaxHp, unit.Hp));
    }

    [Fact]
    public void AnHqThatIsClosedForItsNextTierSheltersNobody()
    {
        Match match = TestTiers.Begin(TestTiers.SettlementGoods);
        match.StageSafeStorms(SideId.Cyan, 0);
        TestTiers.Start(match);
        Assert.True(TestMatches.RunUntil(match, () => TestTiers.Paid(match).Total == 90, 90f));
        match.StageWeather(WeatherPhase.Omen);
        TestWeather.RingAndWait(match);
        Assert.NotEmpty(match.UnitsInsideOf(TestColonies.HqOf(match)));

        match.StageSafeStorms(SideId.Cyan, 1);
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);

        Assert.Empty(match.UnitsInsideOf(TestColonies.HqOf(match)));
        Assert.Equal(0, OwnShelterOf(match).Places);
    }

    [Fact]
    public void AStormInWhichNobodyWasLeftOutsideCountsForTheNextTier()
    {
        Match match = TestColonies.Begin(tier: LongTiers.Outpost);
        match.StageWeather(WeatherPhase.Omen, secondsLeft: 10f);
        TestWeather.RingAndWait(match);
        match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), new Vector3(20f, 0f, 0f));
        StormPassed[] passed = RunToTheEnd(match);

        Assert.Equal(0, passed.Single(told => told.Side == SideId.Cyan).Caught);
        Assert.Equal(1, passed.Single(told => told.Side == SideId.Orange).Caught);
        Assert.Equal((1, 0), (StormsOf(SideId.Cyan), StormsOf(SideId.Orange)));

        int? StormsOf(SideId side) => match.StandingOn(side, new TierNeedRecord(TierNeedKind.StormsWithNobodyOutside, 1))?.Have;
    }

    [Fact]
    public void OnlyTheSideItselfLearnsOfItsPlacesAndAGuestGetsWhatTheHostSees()
    {
        Match match = TestColonies.Begin();
        EntityId vane = match.AddBuilding(SideId.Cyan, TestWeather.Vane, new Vector3(-10f, 0f, 14f));
        Assert.Equal(WeatherPhase.Calm, PhaseSeenBy(SideId.Cyan));
        EntityId watcher = TestColonies.WorkersOf(match)[0];
        TestOrders.For(match, MatchOrderKind.Crew, [watcher], vane);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, vane, [watcher]), 20f));
        int ahead = match.Definitions.GetBuilding(TestWeather.Vane).ForecastSeconds;
        match.StageWeather(WeatherPhase.Calm, secondsLeft: ahead + 10);
        Assert.Equal(ahead, SecondsSeenBy(SideId.Orange) - SecondsSeenBy(SideId.Cyan), 0.01f);
        match.StageWeather(WeatherPhase.Calm, secondsLeft: ahead - 1);

        // The Vane tells its Side alone, which may ring its bell now.
        Assert.Equal((WeatherPhase.Omen, WeatherPhase.Calm), (PhaseSeenBy(SideId.Cyan), PhaseSeenBy(SideId.Orange)));
        Assert.Equal(OrderRejection.NoStormComes, TestWeather.Ring(match, SideId.Orange).Rejection);
        Assert.True(TestWeather.Ring(match).Succeeded);

        MatchView own = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        Assert.Null(Observer.Observe(match, Viewer.Of(SideId.Orange)).SideOf(SideId.Cyan)!.Shelter);
        PacketWriter writer = new();
        MatchViewCodec.Write(writer, own);
        MatchView sent = MatchViewCodec.Read(new PacketReader(writer.ToArray()));
        Assert.Equal((own.Weather, own.SideOf(SideId.Cyan)!.Shelter), (sent.Weather, sent.SideOf(SideId.Cyan)!.Shelter));
        Assert.Equal(own.Units, sent.Units);

        float SecondsSeenBy(SideId side) => Observer.Observe(match, Viewer.Of(side)).Weather!.SecondsLeft;
        WeatherPhase PhaseSeenBy(SideId side) => Observer.Observe(match, Viewer.Of(side)).Weather!.Phase;
    }

    /// <summary>Trees close by hide the sky from it; Stone doesn't. A Guest's own check says the same.</summary>
    [Fact]
    public void AWeatherVaneStandsAwayFromTrees()
    {
        Match match = TestColonies.Begin(tier: LongTiers.Outpost);
        Vector3 spot = new(-10f, 0f, 10f);
        match.AddDeposit(TestColonies.Stone, spot + new Vector3(0f, 0f, 5f), 100);
        Assert.Equal((PlacementRejection.None, PlacementRejection.None), Checks());

        match.AddDeposit(TestCarts.Wood, spot + new Vector3(5f, 0f, 0f), 100);
        Assert.Equal((PlacementRejection.NeedsOpenGround, PlacementRejection.NeedsOpenGround), Checks());

        (PlacementRejection Match, PlacementRejection Guest) Checks() =>
            (match.CheckPlacement(SideId.Cyan, TestWeather.Vane, spot).Rejection,
                PlacementPreview.Check(Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, SideId.Cyan, TestWeather.Vane, spot).Rejection);
    }

    [Fact]
    public void BricksMakeAShelterBiggerWhileItStaysOpen()
    {
        Match match = TestColonies.Begin(tier: LongTiers.Settlement);
        EntityId shelter = TestWeather.AddShelter(match, new Vector3(-20f, 0f, 8f));
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, match.Definitions.GetBuilding(TestWeather.Shelter).Shelter!.BiggerCost);
        int before = OwnShelterOf(match).Places;

        Assert.Equal(OrderRejection.None, TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, shelter).Rejection);
        Assert.Equal(before, OwnShelterOf(match).Places);
        Assert.True(TestMatches.RunUntil(match, () => OwnShelterOf(match).Places > before, 60f));
    }

    private static SideShelterView OwnShelterOf(Match match) => Observer.Observe(match, Viewer.Of(SideId.Cyan)).SideOf(SideId.Cyan)!.Shelter!;

    private static StormPassed[] RunToTheEnd(Match match)
    {
        for (int i = 0; i < 300 * TickRate.TicksPerSecond; i++)
        {
            StormPassed[] passed = [.. match.Step().Events.OfType<StormPassed>()];
            if (passed.Length > 0)
            {
                return passed;
            }
        }

        return [];
    }

    /// <summary>Inside a battery loses nothing, so a Robot whose battery is low goes in first and charges after the Storm. A flat one can't, until somebody helps it.</summary>
    [Fact]
    public void ALowRobotGoesInsideBeforeItChargesAndAFlatOneOnceItHasSomeCharge()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, changes: ["factions.clankers.Mood.Steps.3.LastCallSeconds=0"]); // Else a Tuned Robot works on after the bell.
        EntityId low = TestColonies.WorkersOf(match)[0];
        EntityId flat = TestColonies.WorkersOf(match)[1];
        TestOrders.Move(match, [low], new Vector3(20f, 0f, 0f));
        match.SetBattery(flat, 0);
        match.StageWeather(WeatherPhase.Omen);
        TestMatches.RunTicks(match, 2);
        match.SetBattery(low, 150);

        TestWeather.RingAndWait(match);

        Assert.Contains(match.UnitsInside, unit => unit.Id == low);
        Assert.True(match.GetUnit(flat) is { IsFlat: true, Refuge: null });

        match.SetBattery(flat, 150);
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Any(unit => unit.Id == flat), 30f));

        Assert.True(TestWeather.AllClear(match).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(low).Battery is { IsCharging: true }, 5f));
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(match.GetUnit(low).Position, new Vector3(20f, 0f, 0f)) < 2f, 120f));
    }
}
