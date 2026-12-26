using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Units that lie wounded instead of dying (<see cref="RescueWounded"/>), and those who carry them home.</summary>
public sealed class StretcherTests
{
    private static readonly DefinitionId _technology = new("stretcher_teams");
    private static readonly Vector3 _field = new(12f, 0f, 14f);

    /// <summary>One falls and nobody comes: it can neither be ordered nor shot at, counts as lost only when its time is up, and then as any other.</summary>
    [Fact]
    public void AFallenUnitLiesWoundedAndIsLostOnlyWhenItsTimeIsUp()
    {
        Match match = Begin();
        EntityId fallen = Fall(match, _field);
        Assert.Equal(0, LossesOf(match));
        Assert.DoesNotContain(match.Units, unit => unit.Id == fallen);
        Assert.Equal(OrderRejection.NoUnits, TestOrders.Move(match, SideId.Cyan, [fallen], Vector3.Zero).Rejection);
        WoundedView seen = Assert.Single(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Wounded);
        Assert.Equal((fallen, SideId.Cyan), (seen.Id, seen.Side));

        Match resumed = Begin();
        resumed.RestoreKeyframe(match.CaptureKeyframe());
        foreach (Match each in new[] { match, resumed })
        {
            TestResearch.Run(each, RuleOf(each).Seconds - 5);
            Assert.True(TestInfirmaries.Anywhere(each, fallen).IsAlive);
            TestResearch.Run(each, 7);
            Assert.DoesNotContain(each.UnitsInside, unit => unit.Id == fallen);
            Assert.Equal(1, LossesOf(each));
        }

        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());
    }

    /// <summary>A Worker brings one to a bed. It needs Medicine there, and is as good as new with it.</summary>
    [Fact]
    public void AWorkerCarriesItToABedWhereMedicineMakesItWhole()
    {
        Match match = Begin();
        EntityId infirmary = TestInfirmaries.AddInfirmary(match, new Vector3(-8f, 0f, 14f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(4f, 0f, 12f));
        EntityId fallen = Fall(match, _field);
        Assert.Equal(OrderRejection.CannotCarry, Fetch(match, fallen, match.SpawnUnit(SideId.Cyan, TestWatches.FighterOf(match), Vector3.Zero)));
        Assert.Equal(OrderRejection.None, Fetch(match, fallen, worker));
        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, infirmary, fallen), 50f), "Nobody brought it in.");

        TestResearch.Run(match, 60);
        Assert.True(TestInfirmaries.LiesIn(match, infirmary, fallen), "It got well without Medicine.");
        Assert.Equal(TestInfirmaries.Medicine, Received(match).Buildings.Single(building => building.Id == infirmary).Detail!.Interior!.Units.Single(unit => unit.Id == fallen).WaitsFor);
        match.StageGoods(infirmary, StoreRole.InTray, [new GoodAmount(TestInfirmaries.Medicine, 1)]);
        TestMatches.RunTicks(match, 2);
        UnitState whole = match.GetUnit(fallen);
        Assert.Equal((whole.MaxHp, null, true), (whole.Hp, whole.Hurt, whole.Inside.IsNone));
        Assert.Equal(0, LossesOf(match));
        Assert.Null(match.FindGoodsError());
        Assert.Equal(OrderRejection.None, TestOrders.Move(match, SideId.Cyan, [fallen], Vector3.Zero).Rejection);
        TestResearch.Run(match, 4);
        Assert.True(match.GetUnit(fallen).Position.Z < whole.Position.Z + 0.01f && match.GetUnit(fallen).Mover.NavigationEnabled);
    }

    /// <summary>In a Storm it would run inside by itself, hurt as it is, but not with somebody to bring in.</summary>
    [Fact]
    public void ABadlyHurtWorkerLeavesNobodyBehindInAStorm()
    {
        Match match = Begin();
        EntityId infirmary = TestInfirmaries.AddInfirmary(match, new Vector3(-8f, 0f, 14f));
        UnitState worker = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _field + new Vector3(2f, 0f, 0f)));
        EntityId fallen = Fall(match, _field);
        worker.TakeDamage((worker.MaxHp / 2) + 1);
        match.StageWeather(WeatherPhase.Storm, 100f);
        Assert.Equal(OrderRejection.None, Fetch(match, fallen, worker.Id));
        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, infirmary, fallen), 60f), "It was left out in the Storm.");
        Assert.True(TestMatches.RunUntil(match, () => match.IsSheltering(worker.Id), 5f), "Whoever brought it in stayed out.");
    }

    /// <summary>Whoever carries can fall too: both lie there then, and the next one fetches one after the other. Haulers keep Medicine in the Camp for them.</summary>
    [Fact]
    public void WhenItsCarrierFallsBothLieThereAndTheNextFetchesBoth()
    {
        Match match = Begin(haulers: 2);
        EntityId camp = match.AddBuilding(SideId.Cyan, new DefinitionId("field_camp"), new Vector3(-13f, 0f, 8f));
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(TestInfirmaries.Medicine, 10)]);
        EntityId fallen = Fall(match, _field);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _field + new Vector3(2f, 0f, 0f));
        Assert.Equal(OrderRejection.None, Fetch(match, fallen, worker));
        Assert.True(TestMatches.RunUntil(match, () => WoundedIn(match).Any(each => each.Carrier == worker), 10f), "It never picked it up.");
        TestResearch.Run(match, 2);
        Shoot(match, worker);
        Assert.Equal([true, true], WoundedIn(match).Select(each => each.Carrier.IsNone));

        EntityId next = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _field);
        Assert.Equal(OrderRejection.None, Fetch(match, fallen, next));
        Assert.True(TestMatches.RunUntil(match, () => new[] { fallen, worker }.All(id => match.Units.Any(unit => unit.Id == id && unit is { Hurt: null, IsDamaged: false })), 90f), "One of them was left behind.");
        Assert.True(TestColonies.In(match, camp, StoreRole.InTray)[TestInfirmaries.Medicine] > 0);
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>Robots are repaired with Parts, and the nearest Worker goes when nobody says who.</summary>
    [Fact]
    public void TheNearestWorkerBringsARobotWherePartsRepairIt()
    {
        Match match = Begin(TestFactions.Clankers);
        EntityId bay = match.AddBuilding(SideId.Cyan, TestInfirmaries.ServiceBay, new Vector3(-13f, 0f, 8f));
        match.StageGoods(bay, StoreRole.InTray, [new GoodAmount(new DefinitionId("parts"), 1)]);
        EntityId fallen = Fall(match, new Vector3(0f, 0f, 10f));
        Assert.Equal(OrderRejection.None, Fetch(match, fallen));
        Assert.True(TestMatches.RunUntil(match, () => match.Units.Any(unit => unit.Id == fallen && unit is { Hurt: null, IsDamaged: false }), 60f), "It was never repaired.");
    }

    /// <summary>A Defeated Side leaves nobody behind: neither those who lay there already nor those who fall with it.</summary>
    [Fact]
    public void NobodyLiesWoundedOnceTheirSideIsDefeated()
    {
        Match match = Begin();
        Fall(match, _field);
        match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _field);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, TestColonies.HqOf(match)));
        TestMatches.RunTicks(match, 2);
        Assert.True(match.IsDefeated(SideId.Cyan));
        Assert.DoesNotContain(match.EveryUnit(), unit => unit.Side == SideId.Cyan);
    }

    /// <summary>Its Breakthrough: only those an enemy kills count.</summary>
    [Fact]
    public void ManyLostToAnEnemyInOneFightTeachIt()
    {
        Match match = TestColonies.Begin();
        TestResearch.LoseWorker(match);
        Assert.Equal(0, TestResearch.NoteOf(match, _technology).Progress);
        Shoot(match, match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _field));
        Assert.Equal(1, TestResearch.NoteOf(match, _technology).Progress);
    }

    private static Match Begin(DefinitionId? faction = null, int haulers = 0)
    {
        Match match = TestColonies.Begin(faction, haulers: haulers);
        match.StageTechnologies(SideId.Cyan, [_technology]);
        return match;
    }

    private static RescueWounded RuleOf(Match match) => match.RightsOf(SideId.Cyan).Research!.Technologies.SelectMany(technology => technology.Effects).OfType<RescueWounded>().First();

    private static int LossesOf(Match match) => match.MoodOf(SideId.Cyan)!.Lost;

    private static ValueList<WoundedView> WoundedIn(Match match) => Observer.Observe(match, Viewer.Of(SideId.Cyan)).Wounded;

    /// <summary>What Cyan's player sees in a LAN match.</summary>
    private static MatchView Received(Match match)
    {
        PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(SideId.Cyan)));
        return MatchViewCodec.Read(new PacketReader(writer.ToArray()));
    }

    private static OrderRejection Fetch(Match match, EntityId wounded, params EntityId[] workers) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.FetchWounded(SideId.Cyan, workers, wounded)).Rejection;

    /// <summary>A fighter of the Side at <paramref name="place"/> whom an enemy shoots.</summary>
    private static EntityId Fall(Match match, Vector3 place)
    {
        EntityId fallen = match.SpawnUnit(SideId.Cyan, TestWatches.FighterOf(match), place);
        Shoot(match, fallen);
        Assert.True(TestInfirmaries.Anywhere(match, fallen) is { IsAlive: true, Hurt.IsWounded: true });
        return fallen;
    }

    private static void Shoot(Match match, EntityId unit)
    {
        match.StageHurt(unit, 1);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestWatches.FighterOf(match), match.GetUnit(unit).Position + new Vector3(2f, 0f, 0f));
        Assert.True(TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Orange, [enemy], unit).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Units.All(each => each.Id != unit), 20f), "The enemy never hit it.");
        TestMatches.Order(match, SideId.Orange, MatchOrder.DebugDestroy(SideId.Orange, enemy));
    }
}
