using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Cellars (<see cref="DigCellars"/>): places for neighbours, food for the crew, and a hatch that stays shut.</summary>
public sealed class CellarTests
{
    private const string NoRoomInHq = "modes.long_combined.Weather.HqPlaces=0";
    private static readonly DefinitionId _stormCellars = new("storm_cellars");

    [Fact]
    public void NeighboursHideInADugCellarAndTheCrewAboveIsFedFromAfar()
    {
        Match match = TestColonies.Begin(changes: NoRoomInHq);
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(20f, 0f, 0f));
        Assert.Equal(OrderRejection.NeedsTechnology, Dig(match, mill));
        match.StageTechnologies(SideId.Cyan, _stormCellars);
        TestColonies.Crew(match, mill);
        AddStoneBeside(match, mill);
        int stone = StoneAt(match, mill);
        Assert.Equal(OrderRejection.None, Dig(match, mill));
        Assert.True(StoneAt(match, mill) < stone);
        Assert.Equal(0, match.ShelterPlacesOf(match.GetBuilding(mill)));
        TestMatches.RunTicks(match, 31 * TickRate.TicksPerSecond);
        Assert.Equal(OrderRejection.HasCellar, Dig(match, mill));

        match.StageWeather(WeatherPhase.Omen);
        TestWeather.RingAndWait(match);
        Assert.Equal(4, match.UnitsInsideOf(mill).Count(unit => unit.Refuge != null));

        // The HQ with all the food is far beyond what people bring to a crew.
        match.StageWeather(WeatherPhase.Storm);
        foreach (UnitState unit in match.UnitsInsideOf(mill))
        {
            unit.TicksToMeal = 1;
        }

        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        Assert.All(match.UnitsInsideOf(mill), unit => Assert.True(unit.TicksToMeal > 0));
        Assert.Null(match.FindGoodsError());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NobodyGetsOutOfACellarBeforeTheStormIsOver(bool isStorm)
    {
        Match match = TestColonies.Begin();
        match.StageTechnologies(SideId.Cyan, _stormCellars);
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-6f, 0f, 0f));
        EntityId[] crew = TestColonies.Crew(match, mill);
        AddStoneBeside(match, mill);
        Assert.Equal(OrderRejection.None, Dig(match, mill));
        TestMatches.RunTicks(match, 31 * TickRate.TicksPerSecond);
        match.StageWeather(isStorm ? WeatherPhase.Storm : WeatherPhase.Omen);

        if (isStorm)
        {
            Assert.Equal(OrderRejection.HatchShut, TestOrders.Submit(match, MatchOrderKind.ReleaseCrew, SideId.Cyan, [], mill).Rejection);
            match.StageTechnologies(SideId.Cyan, new DefinitionId("citizen_levy"));
            TestMatches.Order(match, SideId.Cyan, MatchOrder.CallLevy(SideId.Cyan));
            Assert.True(TestColonies.AreInside(match, mill, crew));
        }

        // A hit at so little HP lets everybody out, and the last one kills whoever is still inside.
        match.GetBuilding(mill).TakeDamage((int)(match.GetBuilding(mill).Hp * 0.9f), 0f);
        EntityId attacker = match.SpawnUnit(SideId.Orange, match.Definitions.Units.First(unit => unit is { Weapon.Magazine: not null, Gathering: null, Hero: null }).Id, match.GetBuilding(mill).Position + new Vector3(4f, 0f, 0f));
        match.SetAmmo(attacker, 1000);
        Assert.Equal(OrderRejection.None, TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Orange, [attacker], mill).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(mill, out _), 60f));

        Assert.Equal(isStorm ? 0 : crew.Length, match.Units.Count(unit => crew.Contains(unit.Id)));
    }

    /// <summary>One crew for two workshops doesn't change places through a shut hatch either, by itself or by an Order.</summary>
    [Fact]
    public void ASharedCrewStaysUnderAShutHatch()
    {
        Match match = TestColonies.Begin();
        match.StageTechnologies(SideId.Cyan, _stormCellars, new DefinitionId("swing_crews"));
        EntityId[] mills = [.. new[] { 6f, 12f, 18f }.Select(z => match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(0f, 0f, z)))];
        EntityId[] crew = TestColonies.Crew(match, mills[0]);
        EntityId[] others = TestColonies.Crew(match, mills[2]);
        match.StageGoods(match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(7f, 0f, 12f)), StoreRole.Depot, [new GoodAmount(TestColonies.Stone, 30)]);
        Assert.Equal(OrderRejection.None, Tie(match, mills[0], mills[1]));
        Assert.Equal(OrderRejection.None, Dig(match, mills[0]));
        Assert.Equal(OrderRejection.None, Dig(match, mills[2]));
        TestMatches.RunTicks(match, 31 * TickRate.TicksPerSecond);
        match.StageWeather(WeatherPhase.Storm);
        match.StageGoods(mills[1], StoreRole.InTray, [new GoodAmount(new DefinitionId("wood"), 4)]);
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        Assert.True(TestColonies.AreInside(match, mills[0], crew));

        Assert.Equal(OrderRejection.HatchShut, Tie(match, mills[0], mills[2]));
        Assert.True(TestColonies.AreInside(match, mills[2], others));
    }

    private static OrderRejection Tie(Match match, EntityId building, EntityId other) => TestMatches.Order(match, SideId.Cyan, MatchOrder.ShareCrew(SideId.Cyan, building, other)).Rejection;

    private static void AddStoneBeside(Match match, EntityId building) =>
        match.StageGoods(match.AddBuilding(SideId.Cyan, TestColonies.Depot, match.GetBuilding(building).Position + new Vector3(0f, 0f, 8f)), StoreRole.Depot, [new GoodAmount(TestColonies.Stone, 20)]);

    private static int StoneAt(Match match, EntityId building) => match.Goods.Available(SideId.Cyan, new GoodsContext(building, match.GetBuilding(building).Position))[TestColonies.Stone];

    private static OrderRejection Dig(Match match, EntityId building) => TestMatches.Order(match, SideId.Cyan, MatchOrder.DigCellar(SideId.Cyan, building)).Rejection;
}
