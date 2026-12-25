using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>The Bot of a Faction that swears Oaths, and one against it, on a staged base of the shipped Gorrakai.</summary>
public sealed class BotOathTests
{
    private static readonly Vector3 _hq = new(-30f, 0f, 0f);
    private static readonly Vector3 _enemyHq = new(30f, 0f, 0f);
    private static readonly GoodAmounts _plenty = ShippedGoods.Of(wood: 200, ore: 200);

    [Fact]
    public void ItSwearsTheOfferedOathItIsMostLikelyToKeep()
    {
        Stage rich = Staged(_plenty, workers: 4, cleavers: 0, ShippedGorrakai.TearItDown, ShippedGorrakai.HoldTheGround, ShippedGorrakai.RaiseTheHall);
        rich.Run(1f);
        Assert.Equal(ShippedGorrakai.RaiseTheHall, OathsOf(rich.Match).Sworn);

        Stage strong = Staged([], workers: 3, cleavers: 8, ShippedGorrakai.RaiseTheHall, ShippedGorrakai.CallToArms, ShippedGorrakai.HoldTheGround);
        strong.Run(1f);
        Assert.Equal(ShippedGorrakai.HoldTheGround, OathsOf(strong.Match).Sworn);
    }

    [Fact]
    public void ItWaitsWhileItIsLikelyToKeepNone()
    {
        Stage stage = Staged([], workers: 3, cleavers: 1, ShippedGorrakai.TearItDown, ShippedGorrakai.FirstBlood, ShippedGorrakai.NobodyFalls);
        Match match = stage.Match;

        stage.Run(5f);

        Assert.Null(OathsOf(match).Sworn);
        Assert.Equal(3, OathsOf(match).Offers.Count);
    }

    [Theory]
    [InlineData("raise_the_hall", 8, 5)]
    [InlineData("call_to_arms", 8, 0)]
    [InlineData("hold_the_ground", 4, 7)]
    [InlineData("tear_it_down", 4, 7)]
    public void ItKeepsAnOathItSwears(string oath, int workers, int cleavers)
    {
        Stage stage = Staged(_plenty, workers, cleavers, new DefinitionId(oath));
        Match match = stage.Match;
        match.AddBuilding(SideId.Orange, ShippedGorrakai.HideTent, _enemyHq + new Vector3(-8f, 0f, 3f));

        stage.Run(2f);
        Assert.Equal(oath, OathsOf(match).Sworn?.Value);
        int paid = 0;
        stage.Run(120f, () => paid = paid == 0 ? GloryOf(match) : paid);

        Assert.Equal(match.FactionOf(SideId.Cyan).Oaths!.OathOf(new DefinitionId(oath))!.Reward, paid);
    }

    [Fact]
    public void HoldingGroundItStandsPastTheMiddleAndGoesNoFurther()
    {
        Stage stage = Staged([], workers: 3, cleavers: 7, ShippedGorrakai.HoldTheGround);
        Match match = stage.Match;
        float furthest = float.MinValue;

        stage.Run(45f, () => furthest = Math.Max(furthest, match.Units.Where(unit => unit.Side == SideId.Cyan).Max(unit => unit.Position.X)));

        Assert.InRange(furthest, 2f, 14f);
    }

    [Fact]
    public void OnceAnEnemyIsHurtNobodyFightsOnWhileNobodyMayFall()
    {
        Stage stage = Staged([], workers: 3, cleavers: 9, ShippedGorrakai.NobodyFalls);
        Match match = stage.Match;
        EntityId tent = match.AddBuilding(SideId.Orange, ShippedGorrakai.HideTent, _enemyHq + new Vector3(-12f, 0f, 0f));
        bool isHurt = false;
        for (int second = 0; second < 60 && !isHurt; second++)
        {
            stage.Run(1f, () => isHurt |= match.GetBuilding(tent).IsDamaged);
        }

        Assert.True(isHurt, "Nobody was hurt.");
        Assert.Equal(ShippedGorrakai.NobodyFalls, OathsOf(match).Sworn);

        stage.Run(15f);
        Assert.All(match.Units.Where(unit => unit.Side == SideId.Cyan), unit => Assert.True(unit.Position.X < 5f, $"{unit.Definition} is still at {unit.Position}."));

        stage.Run(60f);
        Assert.True(OathsOf(match).LastKept);
    }

    [Fact]
    public void ItSpendsItsGloryOnElites()
    {
        // Enough for three Elites and one Glory more.
        int each = ShippedDefinitions.Retrain(ShippedGorrakai.MootStone, ShippedGorrakai.Cleaver, ShippedGorrakai.EliteCleaver).Cost.Glory;
        Stage stage = Staged(ShippedGoods.Of(glory: (3 * each) + 1), workers: 3, cleavers: 6, ShippedGorrakai.FirstBlood);
        Match match = stage.Match;
        match.SpawnUnit(SideId.Cyan, ShippedGorrakai.Drummer, _hq + new Vector3(3f, 0f, 6f));

        stage.Run(40f);

        Assert.Equal(2, CountOf(match, ShippedGorrakai.EliteCleaver));
        Assert.Equal(1, CountOf(match, ShippedGorrakai.EliteDrummer));
        Assert.Equal(1, GloryOf(match));
    }

    [Fact]
    public void ItTrainsOneDrummerForEveryFourCleaversWhoGoesAlongBehindThem()
    {
        Stage stage = Staged([], workers: 14, cleavers: 0, ShippedGorrakai.FirstBlood);
        Match match = stage.Match;
        bool drummerWasOut = false;
        stage.Run(75f, () =>
        {
            UnitState[] cleavers = [.. match.Units.Where(unit => unit.Side == SideId.Cyan && unit.Definition == ShippedGorrakai.Cleaver)];
            if (match.Units.FirstOrDefault(unit => unit.Definition == ShippedGorrakai.Drummer && unit.Position.X > 0f) is UnitState drummer)
            {
                drummerWasOut = true;
                Assert.Contains(cleavers, cleaver => cleaver.Position.X > drummer.Position.X);
            }
        });

        int all = CountOf(match, ShippedGorrakai.Cleaver);
        Assert.InRange(all, 5, 9);
        Assert.InRange(CountOf(match, ShippedGorrakai.Drummer), 1, 2);
        Assert.True(drummerWasOut, "No Drummer went along.");
    }

    [Fact]
    public void ItCrewsAForgeForTheMetalOfItsHeroBuildingAndNoLonger()
    {
        Stage stage = Staged(_plenty, workers: 8, cleavers: 0, ShippedGorrakai.FirstBlood);
        Match match = stage.Match;

        stage.Run(110f);

        Assert.Contains(match.Buildings, building => building.Side == SideId.Cyan && building.Definition == ShippedHeroes.TuskHall);
        EntityId forge = match.Buildings.First(building => building.Definition == ShippedGorrakai.Forge).Id;
        Assert.Equal(0, match.CountInside(forge));
    }

    [Theory]
    [InlineData("first_blood", false)]
    [InlineData("tear_it_down", false)]
    [InlineData("call_to_arms", true)]
    public void ItKeepsItsFightersHomeWhenAnEnemyNeedsThemForItsOath(string enemyOath, bool attacks)
    {
        Stage stage = Staged([], workers: 3, cleavers: 8, []);
        Match match = stage.Match;
        SwearForEnemy(match, new DefinitionId(enemyOath));

        stage.Run(20f);

        Assert.Equal(attacks, stage.Bot.LaunchCount > 0);
    }

    [Theory]
    [InlineData("raise_the_hall")]
    [InlineData("call_to_arms")]
    [InlineData("nobody_falls")]
    public void ItGoesForWhatAnEnemysOathDependsOn(string enemyOath)
    {
        Stage stage = Staged([], workers: 3, cleavers: 9, []);
        Match match = stage.Match;
        EntityId ring = match.AddBuilding(SideId.Orange, ShippedGorrakai.FightingRing, new Vector3(12f, 0f, -9f));
        EntityId site = match.AddBuilding(SideId.Orange, ShippedGorrakai.HideTent, new Vector3(12f, 0f, 9f), underConstruction: true);
        EntityId worker = match.SpawnUnit(SideId.Orange, ShippedGorrakai.Worker, new Vector3(16f, 0f, 0f));
        SwearForEnemy(match, new DefinitionId(enemyOath));
        EntityId first = EntityId.None;

        for (int tick = 0; tick < 40 * TickRate.TicksPerSecond && first.IsNone; tick++)
        {
            first = stage.Runner.Step().Events.OfType<EntityDamaged>().FirstOrDefault(hit => hit.Side == SideId.Orange)?.Target ?? EntityId.None;
        }

        Assert.Equal(enemyOath switch { "raise_the_hall" => site, "call_to_arms" => ring, _ => worker }, first);
    }

    private static SideOaths OathsOf(Match match) => match.OathsOf(SideId.Cyan)!;

    private static int GloryOf(Match match) => match.Goods.Available(SideId.Cyan, GoodsContext.SideWide).Glory;

    private static int CountOf(Match match, DefinitionId unit) =>
        match.Units.Count(each => each.Side == SideId.Cyan && each.IsAlive && each.Definition == unit);

    /// <summary>Orange swears <paramref name="oath"/> by itself; no Bot plays it.</summary>
    private static void SwearForEnemy(Match match, DefinitionId oath)
    {
        match.AddBuilding(SideId.Orange, ShippedGorrakai.MootStone, _enemyHq + new Vector3(0f, 0f, 10f));
        match.Step();
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.Choose(SideId.Orange, oath)).Succeeded);
    }

    /// <summary>
    /// A Gorrakai base in the west, with a Moot Stone when it can swear one of <paramref name="oaths"/>, and a bare
    /// enemy HQ in the east. Every Oath of the Faction is offered when none is named, but only to one with a Stone.
    /// </summary>
    private static Stage Staged(GoodAmounts goods, int workers, int cleavers, params DefinitionId[] oaths)
    {
        MatchDefinitions shipped = ShippedDefinitions.For(ShippedGorrakai.Id);
        FactionRecord faction = shipped.GetFaction(ShippedGorrakai.Id);
        OathsRecord rule = faction.Oaths! with { Offers = 6 };
        if (oaths.Length > 0)
        {
            rule = rule with { Oaths = [.. rule.Oaths.Where(oath => oaths.Contains(oath.Id))] };
        }

        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(80f, 64f), Factions = [faction.Id, faction.Id] };
        Match match = new(settings, shipped.With(factions: [faction with { Oaths = rule }]), TestMaps.FlatPathfinder(80, 64));
        match.AddBuilding(SideId.Cyan, ShippedGorrakai.Hq, _hq);
        match.AddBuilding(SideId.Orange, ShippedGorrakai.Hq, _enemyHq);
        AddStation(match, ShippedGorrakai.WoodStation, ShippedGoods.Wood, _hq + new Vector3(2f, 0f, 12f));
        AddStation(match, ShippedGorrakai.OreStation, ShippedGoods.Ore, _hq + new Vector3(2f, 0f, -12f));
        match.AddBuilding(SideId.Cyan, ShippedGorrakai.FightingRing, _hq + new Vector3(10f, 0f, 8f));
        if (oaths.Length > 0)
        {
            match.AddBuilding(SideId.Cyan, ShippedGorrakai.MootStone, _hq + new Vector3(10f, 0f, -8f));
        }

        for (int i = 0; i < workers; i++)
        {
            match.SpawnUnit(SideId.Cyan, ShippedGorrakai.Worker, _hq + new Vector3(4f + (i % 4), 0f, -3f + (i / 4)));
        }

        for (int i = 0; i < cleavers; i++)
        {
            match.SpawnUnit(SideId.Cyan, ShippedGorrakai.Cleaver, _hq + new Vector3(9f + (i % 3), 0f, -1f + (i / 3)));
        }

        TestMatches.SetGoods(match, SideId.Cyan, goods);
        TestMatches.SetGoods(match, SideId.Orange, []);
        MatchBot bot = new(SideId.Cyan);
        return new Stage(match, bot, new MatchRunner(match, [bot], record: false));
    }

    private static void AddStation(Match match, DefinitionId station, DefinitionId good, Vector3 at)
    {
        match.AddBuilding(SideId.Cyan, station, at);
        match.AddDeposit(good, at + new Vector3(-6f, 0f, 0f), 200);
    }

    /// <summary>A match Cyan's Bot plays alone.</summary>
    private sealed record Stage(Match Match, MatchBot Bot, MatchRunner Runner)
    {
        public void Run(float seconds, Action? eachTick = null)
        {
            for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
            {
                Runner.Step();
                eachTick?.Invoke();
            }
        }
    }
}
