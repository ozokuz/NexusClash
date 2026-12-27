using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>What Robots want instead of meals: charge, a dry place and Maintenance Kits, and what comes of it when they don't get it.</summary>
public sealed class NeedTests
{
    private const int CareSeconds = 60;
    private const int GraceSeconds = 20;

    private static readonly DefinitionId _kits = new("maintenance_kits");

    /// <summary>One kit lasts a minute here, so that a test needn't last for hours.</summary>
    private static readonly string[] _short = [$"factions.clankers.Needs.2.Seconds={CareSeconds}", $"factions.clankers.Needs.2.GraceSeconds={GraceSeconds}"];

    [Fact]
    public void AColonyOfRobotsGrowsFromOutpostToCapitalWithoutAnyFood()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, haulers: 2, tier: LongTiers.Outpost, changes: ["modes.long_combined.Tiers.UpgradeSeconds=3", .. _short]);
        EntityId hq = TestColonies.HqOf(match);
        Station(match);
        match.StageSafeStorms(SideId.Cyan, 1);
        ValueList<TierRecord> steps = match.Mode.Tiers!.Steps;
        for (int tier = LongTiers.Settlement; tier <= LongTiers.Capital; tier++)
        {
            GoodAmounts bill = [.. steps[tier].Bill.Select(line => line.Choices[0]), new GoodAmount(_kits, 12)];
            TestMatches.SetGoods(match, SideId.Cyan, bill);
            Assert.True(TestMatches.RunUntil(match, () => TestTiers.Start(match, hq) == OrderRejection.None, 60f), $"Tier {tier} never began: {Causes(match)}.");
            Assert.True(TestMatches.RunUntil(match, () => TestTiers.TierOf(match) == tier, 200f), $"Tier {tier} never came: {TestTiers.Paid(match)}.");
        }

        TestMatches.RunTicks(match, 2 * CareSeconds * TickRate.TicksPerSecond);

        Assert.All(match.TierOf(SideId.Cyan)!.Needs, need => Assert.True(match.IsMet(SideId.Cyan, need), $"{need.Kind}: {Causes(match)}."));
        Assert.Null(match.FoodOf(SideId.Cyan));
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));
    }

    [Fact]
    public void HaulersFillTheTrayAndEachRobotUsesOneKitInItsTime()
    {
        Match match = Begin(haulers: 1);
        EntityId station = Station(match);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(_kits, 100)]);
        int robots = match.UnitCountOf(SideId.Cyan);
        TestMatches.RunTicks(match, CareSeconds * 2 * TickRate.TicksPerSecond);
        Assert.True(TestColonies.In(match, station, StoreRole.InTray)[_kits] > 0);
        long before = Used(match);

        TestMatches.RunTicks(match, CareSeconds * 3 * TickRate.TicksPerSecond);

        Assert.InRange(Used(match) - before, robots * 2, robots * 4);
        Assert.Equal(new NeedState(robots, robots), match.NeedOf(SideId.Cyan, NeedKind.Care));
        Assert.All(match.Units, unit => Assert.False(unit.HasSeized));
    }

    [Fact]
    public void WithoutKitsRobotsGetSlowerThenAFifthStopsUntilThereAreSomeAgain()
    {
        Match match = Begin(robots: 10);
        EntityId station = Station(match);
        TestMatches.RunTicks(match, ((CareSeconds * 3 / 2) + GraceSeconds + 1) * TickRate.TicksPerSecond);
        Assert.Equal(MoodStep.Low, match.MoodStepIs());
        UnitState worker = match.GetUnit(TestColonies.WorkersOf(match)[0]);
        Assert.True(match.WorkerSpeedOf(worker) < 1f);
        MoodCause cause = Seen(match).Causes.Single(cause => cause.Kind == MoodCauseKind.NeedMissing);
        Assert.Equal((NeedKind.Care, _kits, 10), (cause.Wants, cause.Good, cause.OutOf));

        ReasonStep why = match.WhyStopped(match.GetBuilding(TestColonies.HqOf(match)))!.Cause;
        Assert.Equal((ReasonKind.NobodyMakes, _kits), (why.Kind, why.Good));

        List<TickEvent> events = Seize(match);

        UnitState[] seized = [.. match.Units.Where(unit => unit.HasSeized)];
        Assert.Equal(ShareThatSeizes(match, 10), seized.Length);
        Assert.Equal(seized.Length, Assert.Single(events.OfType<UnitsSeized>(), seen => seen.Side == SideId.Cyan).Count);
        Vector3 at = seized[0].Position;
        Assert.Equal(OrderRejection.HasSeized, TestOrders.Move(match, [seized[0].Id], Vector3.Zero).Rejection);

        match.StageGoods(station, StoreRole.InTray, [new GoodAmount(_kits, 20)]);
        Assert.True(TestMatches.RunUntil(match, () => match.Units.All(unit => !unit.HasSeized), 60f), Causes(match));
        Assert.Equal(at, seized[0].Position);
        Assert.True(TestOrders.Move(match, [seized[0].Id], Vector3.Zero).Succeeded);
    }

    /// <summary>A mode without batteries never gives back what a flat Robot was taken from, so whoever stops there hauls for no Depot any more. <see cref="ScenarioKeyframes"/> compares each tick with a restored match.</summary>
    [Fact]
    public void AHaulerThatSeizesInAModeWithoutBatteriesLeavesItsDepotAlsoAfterAKeyframe()
    {
        Match match = ScenarioBuilder.OnGeneratedMap(1).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld).WithFactions(TestFactions.Clankers, TestFactions.Clankers).WithoutFogOfWar()
            .WithChangedDefinitions(shipped => DefinitionOverrides.With(shipped.With(modes: [.. shipped.Modes.Select(mode => mode with { Batteries = null })]), _short)).Build().Match;
        match.StageTier(SideId.Cyan, LongTiers.Settlement);
        match.Stores!.At(TestColonies.HqOf(match))!.Haulers = 100;
        TestMatches.RunTicks(match, ((CareSeconds * 3 / 2) + GraceSeconds + 1) * TickRate.TicksPerSecond);
        EntityId[] haulers = [.. TestColonies.WorkersOf(match).Where(match.IsHauler)];

        for (int i = 0; i < 6 && match.Units.All(unit => !unit.HasSeized); i++)
        {
            match.StageWeather(WeatherPhase.Calm);
            TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
            match.StageWeather(WeatherPhase.Storm, 2f); // Long enough for a restored match to start in it and see it end.
            TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        }

        UnitState[] stopped = [.. match.Units.Where(unit => unit.HasSeized && haulers.Contains(unit.Id))];
        Assert.NotEmpty(stopped);
        Assert.All(stopped, unit => Assert.True(unit.Served.IsNone));
    }

    /// <summary>Who has seized can't hear the bell, so it calls them once they go on.</summary>
    [Fact]
    public void SomebodyStaysAtWorkInASmallColonyAndTheBellCallsThoseWhoGoOn()
    {
        Match match = Begin();
        foreach (EntityId id in TestColonies.WorkersOf(match).Skip(1))
        {
            TestHeroes.Kill(match, id);
        }

        UnitState fighter = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-10f, 0f, 4f)));
        fighter.TicksOfCare = int.MaxValue; // So the Worker would be the first to stop.
        Seize(match);
        Assert.True(fighter.HasSeized, Causes(match));
        UnitState worker = match.GetUnit(TestColonies.WorkersOf(match)[0]);
        Assert.False(worker.HasSeized);

        match.StageWeather(WeatherPhase.Omen, 60f);
        Assert.True(TestWeather.Ring(match).Succeeded);
        match.StageCare(SideId.Cyan, CareSeconds);
        Assert.True(TestMatches.RunUntil(match, () => !fighter.HasSeized && fighter.Refuge != null, 10f), Causes(match));
    }

    [Fact]
    public void WhenOthersAreLostNoMoreThanTheirShareStandsStill()
    {
        Match match = Begin(robots: 20);
        Seize(match);
        UnitState[] seized = [.. match.Units.Where(unit => unit.HasSeized)];
        Assert.Equal(ShareThatSeizes(match, 20), seized.Length);
        foreach (UnitState other in match.Units.Where(unit => unit.Side == SideId.Cyan && !unit.HasSeized).ToArray())
        {
            TestHeroes.Kill(match, other.Id);
        }

        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);

        Assert.Single(seized, unit => unit.HasSeized);
        Assert.Equal(MoodStep.Worst, match.MoodStepIs());
    }

    [Fact]
    public void TooFewDryPlacesOrPadsCostAStepEach()
    {
        Match match = Begin(robots: 8);
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));

        More(match, 12);
        Assert.Equal(MoodStep.Low, TestMoods.StepOf(match));
        Assert.Contains(Seen(match).Causes, cause => cause is { Wants: NeedKind.DryPlace, Steps: -1, OutOf: 20 });
        TestWeather.AddShelter(match, new Vector3(-20f, 0f, -14f));
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));

        TestWeather.AddShelter(match, new Vector3(-20f, 0f, 14f));
        TestWeather.AddShelter(match, new Vector3(-10f, 0f, 14f));
        More(match, 12);
        Assert.Equal(MoodStep.Low, TestMoods.StepOf(match));
        Assert.Contains(Seen(match).Causes, cause => cause is { Wants: NeedKind.Charge, Steps: -1, OutOf: 32 });
    }

    [Fact]
    public void RainHarmsRobotsMoreThanPeopleAndStopsThemForAWhile()
    {
        (float Harm, bool Stopped) InTheRain(DefinitionId faction)
        {
            Match match = TestColonies.Begin(faction);
            UnitState worker = match.GetUnit(TestColonies.WorkersOf(match)[0]);
            TestOrders.Move(match, [worker.Id], new Vector3(26f, 0f, 20f));
            match.StageWeather(WeatherPhase.Storm);
            bool stopped = false;
            for (int i = 0; i < 16; i++)
            {
                Vector3 before = worker.Position;
                TestMatches.RunTicks(match, TickRate.TicksPerSecond);
                stopped |= worker.Mover.IsMoving && worker.Position == before;
            }

            return (1f - (((float)worker.Hp / worker.MaxHp)), stopped);
        }

        (float robot, bool robotStopped) = InTheRain(TestFactions.Clankers);
        (float elf, bool elfStopped) = InTheRain(ShippedElarans.Id);
        Assert.True(robot > elf && elf > 0f, $"Rain took {robot:P1} off a Robot and {elf:P1} off an elf.");
        Assert.Equal((true, false), (robotStopped, elfStopped));
    }

    /// <summary>A Faction of the test's own that eats nothing and wants songs, a Good of the test's own, from a Commons. No rule knows either of them.</summary>
    [Fact]
    public void AMadeUpNeedWorksThroughDataAlone()
    {
        DefinitionId songs = new("test_songs");
        DefinitionId singers = new("test_singers");
        MatchDefinitions shipped = ShippedDefinitions.Create();
        FactionRecord elarans = shipped.GetFaction(ShippedElarans.Id);
        MatchDefinitions all = shipped.With(
            goods: [.. shipped.Goods, new GoodRecord { Id = songs }],
            buildings: [.. shipped.Buildings.Select(building => building.Id == TestMoods.Commons ? building with { CareBatch = 4 } : building)],
            recipes: [.. shipped.Recipes, shipped.Recipes.First(recipe => recipe.Factory == TestColonies.Sawmill) with { Id = songs, Outputs = [new GoodAmount(songs, 1)] }],
            factions: [.. shipped.Factions, elarans with
            {
                Id = singers,
                Upkeep = null,
                Needs = [new NeedRecord(NeedKind.Care) { Choices = [new GoodAmount(songs, 2)], Seconds = 30, GraceSeconds = 5 }],
                Mood = new MoodRecord { Steps = [new(), new() { WorkSpeed = 0.5f }, new(), new() { WorkSpeed = 2f }] },
            }]);
        EnvironmentRecord world = all.EnvironmentOrDefault(TestColonies.ForestWorld).PlayedIn(TestColonies.Mode);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { Mode = TestColonies.Mode, Environment = world.Id, Factions = [singers, singers], FogOfWar = false, MapSize = new Vector2(64f, 64f) };
        Match match = new(settings, all.ReachableBy([singers], world.RawResources.Select(raw => raw.Good), TestColonies.Mode), TestMaps.FlatPathfinder(64, 64));
        match.StageTier(SideId.Cyan, LongTiers.Capital);
        EntityId hq = match.AddBuilding(SideId.Cyan, elarans.Hq, new Vector3(-20f, 0f, 0f));
        EntityId commons = match.AddBuilding(SideId.Cyan, TestMoods.Commons, new Vector3(-20f, 0f, 9f));
        UnitState worker = match.GetUnit(TestColonies.WorkerBeside(match, hq, new Vector3(6f, 0f, 0f)));

        TestMatches.RunTicks(match, 60 * TickRate.TicksPerSecond);
        Assert.Equal((MoodStep.Low, 0.5f), (match.MoodStepIs(), match.WorkerSpeedOf(worker)));
        Assert.Contains(match.MoodCausesOf(SideId.Cyan), cause => cause is { Kind: MoodCauseKind.NeedMissing, Steps: -1 } && cause.Good == songs);

        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(songs, 20)]);
        Assert.True(TestColonies.Carry(match, [worker.Id], commons).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.MoodStepIs() == MoodStep.Best, 60f), Causes(match));
        Assert.Equal(2f, match.WorkerSpeedOf(worker));
        Assert.True(match.Stores!.Ledger[GoodsFlow.UsedOnUnits, match.Stores.IndexOf(songs)] >= 2);
        Assert.Null(match.NeedOf(SideId.Cyan, NeedKind.Charge));
        Assert.Null(match.FoodOf(SideId.Cyan));

        // One of a crew goes for its own too, and comes back.
        match.StageGoods(commons, StoreRole.InTray, [new GoodAmount(songs, 8)]);
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-6f, 0f, 9f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [worker.Id], sawmill).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => worker.Inside == sawmill, 30f));
        Assert.True(TestMatches.RunUntil(match, () => worker.NeedTrip is { Need: NeedKind.Care } trip && trip.Crew == sawmill, 40f));
        Assert.True(TestMatches.RunUntil(match, () => worker.Inside == sawmill && worker.TicksOfCare > 0, 40f));
    }

    /// <summary>The factory it has made Ammo so far, for itself.</summary>
    [Fact]
    public void ABotWithoutKitsHasSomeMade()
    {
        StagedMatch stage = WithTheGoodsForKits();

        Assert.True(stage.RunUntil(() => TestMatches.GoodsOf(stage.Match, SideId.Cyan)[_kits] > 0, 120f), "It made none.");
    }

    /// <summary>It has the Goods but no building for the kits, no road and no kits. The factory that makes them makes Ammo, for itself, until then, and may not fill the HQ with it.</summary>
    [Fact]
    [Trait("Category", "Soak")]
    public void ABotGivesItsRobotsKitsBeforeTheyStop()
    {
        StagedMatch stage = WithTheGoodsForKits();

        Assert.True(stage.RunUntil(() => Used(stage.Match) >= 3, 700f), $"{Causes(stage.Match)}; {TestMatches.GoodsOf(stage.Match, SideId.Cyan)}; {string.Join(", ", stage.Match.Buildings.Where(building => building.Side == SideId.Cyan).Select(building => building.Definition))}");
        stage.RunFor(1300f);
        Assert.DoesNotContain(stage.Match.MoodCausesOf(SideId.Cyan), cause => cause is { Wants: NeedKind.Care, Steps: < 0 });
    }

    private static StagedMatch WithTheGoodsForKits() => ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
        .WithFactions(TestFactions.Clankers, TestFactions.Clankers).AtTier(SideId.Cyan, LongTiers.Settlement)
        .WithBuilding(SideId.Cyan, TestMatches.MunitionsFactory).WithUnits(SideId.Cyan, TestMatches.Worker, 8)
        .WithGoods(SideId.Cyan, [new(ShippedGoods.Metal, 100), new(ShippedGoods.Crystal, 40), new(ShippedGoods.Ore, 40), new(TestColonies.Planks, 60), new(TestColonies.Stone, 40), new(new DefinitionId("tools"), 20)])
        .WithBot(SideId.Cyan).Build();

    private static int ShareThatSeizes(Match match, int robots) => robots * match.FactionOf(SideId.Cyan).Mood![MoodStep.Worst].SeizePercent / 100;

    private static Match Begin(int robots = 4, int haulers = 0)
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, haulers: haulers, tier: LongTiers.Settlement, changes: _short);
        More(match, robots - match.UnitCountOf(SideId.Cyan));
        return match;
    }

    /// <summary>Lets cycles go by until some have seized.</summary>
    private static List<TickEvent> Seize(Match match)
    {
        List<TickEvent> events = [];
        for (int i = 0; i < 6 && match.Units.All(unit => !unit.HasSeized); i++)
        {
            match.StageWeather(WeatherPhase.Calm);
            TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
            match.StageWeather(WeatherPhase.Storm, 0.05f);
            events.AddRange(TestBatteries.Watch(match, 0.2f));
        }

        return events;
    }

    private static void More(Match match, int count)
    {
        for (int i = 0; i < count; i++)
        {
            TestColonies.WorkerBeside(match, TestColonies.HqOf(match), new Vector3(8f + (match.Units.Count / 8), 0f, (i % 8) - 4f));
        }
    }

    /// <summary>A Charging Station with a road to the HQ, as Robots carry on roads only.</summary>
    private static EntityId Station(Match match)
    {
        BuildingState hq = match.GetBuilding(TestColonies.HqOf(match));
        BuildingState station = match.GetBuilding(match.AddBuilding(SideId.Cyan, TestBatteries.Station, new Vector3(-20f, 0f, 9f)));
        TestRoads.Lay(match, RoadKind.Dirt, hq.Position + new Vector3(0f, 0f, (hq.Footprint.Y / 2f) + 0.5f), station.Position - new Vector3(0f, 0f, (station.Footprint.Y / 2f) + 0.5f));
        return station.Id;
    }

    private static long Used(Match match) => match.Stores!.Ledger[GoodsFlow.UsedOnUnits, match.Stores.IndexOf(_kits)];

    private static string Causes(Match match) => string.Join(", ", match.MoodCausesOf(SideId.Cyan));

    /// <summary>The mood as a Guest gets it.</summary>
    private static MoodView Seen(Match match)
    {
        PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(SideId.Cyan)));
        return MatchViewCodec.Read(new PacketReader(writer.ToArray())).SideOf(SideId.Cyan)!.Mood!;
    }
}
