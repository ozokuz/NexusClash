using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Power;

/// <summary>The fire of a Generator: how it goes out, how it is lit again, what a building without power says of it, and who sees its smoke.</summary>
public sealed class ColdStartTests
{
    [Fact]
    public void WithoutFuelTheFireGoesOutAndTwoWorkersHaveToTurnTheWheel()
    {
        Match match = TestPower.Begin("recipes.generator_coal.CycleSeconds=2");
        TestPower.Add(match, TestPower.Pylon, 10f, 0f);
        EntityId generator = TestPower.AddGenerator(match, 10f, 3f, fires: 1);
        EntityId factory = TestPower.AddFactory(match, 14f, 0f);
        BuildingState fire = match.GetBuilding(generator);
        TestMatches.RunTicks(match, 3);
        Assert.True(fire.Power.IsLit);
        Assert.Null(Why(match, factory));

        Assert.True(TestMatches.RunUntil(match, () => !fire.Power.IsLit, 3f));
        TestMatches.RunTicks(match, 2);
        Standstill noFuel = Why(match, factory)!;
        Assert.Equal([ReasonKind.NoPower, ReasonKind.GeneratorStopped, ReasonKind.LacksGood], noFuel.Steps.Take(3).Select(step => step.Kind));
        Assert.Equal((generator, (DefinitionId?)TestPower.Coal), (noFuel.Steps[2].At, noFuel.Steps[2].Good));

        // Fuel alone doesn't light it, nor does one Worker, nor two without a break between them.
        match.StageGoods(generator, StoreRole.InTray, [new GoodAmount(TestPower.Coal, 5)]);
        TestMatches.RunTicks(match, 2);
        Standstill cold = Why(match, factory)!;
        Assert.Equal((ReasonKind.NeedsColdStart, generator), (cold.Cause.Kind, cold.Cause.At));
        EntityId one = TestColonies.WorkerBeside(match, generator, new Vector3(3f, 0f, 1f));
        Assert.True(TestOrders.For(match, MatchOrderKind.StartGenerator, [one], generator).Succeeded);
        TestMatches.RunTicks(match, 40 * TickRate.TicksPerSecond);
        Assert.True(fire.Power.IsCold);

        EntityId two = TestColonies.WorkerBeside(match, generator, new Vector3(3f, 0f, -1f));
        Assert.True(TestOrders.For(match, MatchOrderKind.StartGenerator, [two], generator).Succeeded);
        Assert.Equal(StandstillWeight.Passing, Why(match, factory)!.Weight);
        TestMatches.RunTicks(match, (int)((match.Mode.Power!.WheelSeconds - 2f) * TickRate.TicksPerSecond));
        Assert.False(fire.Power.IsLit);
        Assert.True(TestMatches.RunUntil(match, () => fire.Power.IsLit, 4f));
        TestMatches.RunTicks(match, 2);
        Assert.Null(Why(match, factory));
        Assert.True(match.IsUnitIdle(one) && match.IsUnitIdle(two));
    }

    /// <summary>The Generator stands far from the HQ, which takes only haulers who are near: without a way back it would lose them with every cold start, whatever comes between.</summary>
    /// <param name="perMille">The charge both Robots have left at the wheel: with little they charge when it has turned, with next to none before.</param>
    [Theory]
    [InlineData(1000, false)]
    [InlineData(1000, true)]
    [InlineData(180, false)]
    [InlineData(80, false)]
    public void WhoHauledForAnHqGoesBackToItFromTheWheel(int perMille, bool ringsBell)
    {
        Match match = TestPower.Begin();
        EntityId hq = match.StartingHqOf(SideId.Cyan);
        EntityId generator = TestPower.AddGenerator(match, 14f, 3f);
        TestMatches.RunTicks(match, 3);
        TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, generator, 1);
        TestMatches.RunTicks(match, 2);
        TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, generator);
        match.Stores!.At(hq)!.Haulers = 4;
        Assert.True(TestMatches.RunUntil(match, () => match.Stores.HaulersOf(hq).Count == 4, 5f));
        EntityId[] haulers = [.. match.Stores.HaulersOf(hq).Take(2)];

        Assert.True(TestOrders.For(match, MatchOrderKind.StartGenerator, haulers, generator).Succeeded);
        Assert.All(haulers, each => Assert.False(match.IsHauler(each)));
        if (ringsBell)
        {
            // The Storm is so near that nobody stays at work, and they are still on their way.
            match.StageWeather(WeatherPhase.Omen, secondsLeft: 3f);
            Assert.True(TestWeather.Ring(match).Succeeded);
            Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, hq, haulers), 20f));
            TestWeather.AllClear(match);
        }
        else
        {
            Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(generator).Power.WheelTicks > 0, 30f));
            Assert.All(haulers, each => TestBatteries.SetCharge(match, each, perMille));
            Assert.True(perMille < 100 || TestMatches.RunUntil(match, () => match.GetBuilding(generator).Power.IsLit, 90f));
        }

        Assert.True(TestMatches.RunUntil(match, () => haulers.All(each => match.Stores.DepotOfHauler(each) == hq), perMille == 1000 ? 1f : 120f), "They forgot for whom they hauled.");
    }

    /// <summary>Shut down by hand it saves its fuel, and is cold for it. The Order the reason offers starts it again.</summary>
    [Fact]
    public void AGeneratorShutDownByHandIsStartedByTheOrderTheReasonOffers()
    {
        Match match = TestPower.Begin();
        TestPower.Add(match, TestPower.Pylon, 10f, 0f);
        EntityId generator = TestPower.AddGenerator(match, 10f, 3f);
        EntityId factory = TestPower.AddFactory(match, 14f, 0f);
        TestMatches.RunTicks(match, 3);
        TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, generator, 1);
        TestMatches.RunTicks(match, 2);
        Assert.Equal(ReasonKind.Paused, Why(match, factory)!.Cause.Kind);
        int coal = TestColonies.In(match, generator, StoreRole.InTray)[TestPower.Coal];

        TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, generator);
        TestMatches.RunTicks(match, 2);
        MatchOrder help = Why(match, factory)!.Helps[0];
        Assert.Equal((MatchOrderKind.StartGenerator, 2), (help.Kind, help.Units.Count));
        Assert.True(TestMatches.Order(match, SideId.Cyan, help).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(generator).Power.IsLit, 90f));
        Assert.Equal(coal, TestColonies.In(match, generator, StoreRole.InTray)[TestPower.Coal]);
    }

    [Fact]
    public void ABuildingWithoutPowerSaysWhetherItLacksAPylonACircuitOrAGenerator()
    {
        Match match = TestPower.Begin("modes.long_combined.Power.Machines.Amount=50", "buildings.generator.Power.Makes=50");
        EntityId factory = TestPower.AddFactory(match, 14f, 0f);
        TestMatches.RunTicks(match, 2);
        Assert.Equal([ReasonKind.NoPower, ReasonKind.NoPylonNear], KindsOf(match, factory));

        TestPower.Add(match, TestPower.Pylon, 10f, 0f);
        TestMatches.RunTicks(match, 2);
        Assert.Equal([ReasonKind.NoPower, ReasonKind.CutFromGenerator], KindsOf(match, factory)); // The HQ makes some, far away.

        TestPower.AddGenerator(match, 10f, 3f);
        EntityId urgent = TestPower.AddFactory(match, 14f, -4f);
        TestPower.SetCircuit(match, urgent, Simulation.Power.PowerCircuit.Vital);
        TestMatches.RunTicks(match, 3);
        Standstill off = Why(match, factory)!;
        Assert.Equal([ReasonKind.NoPower, ReasonKind.CircuitIsOff], KindsOf(match, factory));

        // Both on Vital share it, and work slowly.
        Assert.True(TestMatches.Order(match, SideId.Cyan, off.Helps[0]).Succeeded);
        TestMatches.RunTicks(match, 2);
        Standstill slow = Why(match, factory)!;
        Assert.Equal((ReasonKind.Brownout, 50, StandstillWeight.Mild), (slow.Cause.Kind, slow.Cause.Amount, slow.Weight));
    }

    /// <summary>A rival's Guest gets the smoke over ground its Team explored: roughly where, and nothing of the building.</summary>
    [Fact]
    public void ARivalSeesOnlySmokeOfAFireAndOnlyOverGroundItHasExplored()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, fogOfWar: true);
        EntityId generator = TestPower.AddGenerator(match, 16f, 16f);
        match.AddBuilding(SideId.Orange, new DefinitionId("hq"), new Vector3(-24f, 0f, -24f));
        TestMatches.RunTicks(match, 3);
        Assert.Empty(Observer.Observe(match, Viewer.Of(SideId.Orange)).Smokes);

        EntityId scout = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(16f, 0f, 22f));
        TestMatches.RunTicks(match, 10);
        TestOrders.WalkTo(match, scout, new Vector3(-16f, 0f, 24f), 60f);
        TestMatches.RunTicks(match, 10);
        match.Fog.TeamOf(SideId.Orange);
        Vector3 at = match.GetBuilding(generator).Position;
        Assert.Equal(VisibilityState.Explored, match.Fog.CellAt(SideId.Orange, at));
        MatchView rival = Observer.Observe(match, Viewer.Of(SideId.Orange));
        Vector3 smoke = Assert.Single(rival.Smokes);
        float square = match.Mode.Power!.SmokeCells;
        Assert.InRange(Vector3.Distance(smoke, at), 0f, square);
        Assert.Equal(rival with { Fog = null }, MatchSnapshot.Decode(MatchSnapshot.Encode(rival with { Fog = null }, [])).View);
        Assert.Null(rival.SideOf(SideId.Cyan)!.Power);

        MatchView own = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        Assert.Empty(own.Smokes);
        Assert.Equal(own with { Fog = null }, MatchSnapshot.Decode(MatchSnapshot.Encode(own with { Fog = null }, [])).View);

        TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, generator, 1);
        TestMatches.RunTicks(match, 2);
        Assert.Empty(Observer.Observe(match, Viewer.Of(SideId.Orange)).Smokes);
    }

    private static Standstill? Why(Match match, EntityId building) => match.WhyStopped(match.GetBuilding(building));

    private static ReasonKind[] KindsOf(Match match, EntityId building) => [.. Why(match, building)!.Steps.Select(step => step.Kind)];
}
