using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>
/// The checks every shipped Faction passes. They take the Factions from
/// <see cref="ShippedDefinitions.Factions"/>, so one listed there is covered without a test of its own.
/// </summary>
public sealed class ShippedFactionTests
{
    /// <summary>How far from the Hero the buildings of the cast stage stand: near enough for every cast range.</summary>
    private const float StageRadius = 9f;

    public static TheoryData<string> Factions() => [.. ShippedDefinitions.Factions().Select(shipped => shipped.Faction.Id.Value)];

    public static TheoryData<string, string> Heroes()
    {
        TheoryData<string, string> heroes = [];
        foreach (ShippedFaction shipped in ShippedDefinitions.Factions())
        {
            foreach (UnitRecord hero in shipped.Units.Where(unit => unit.Hero != null))
            {
                heroes.Add(shipped.Faction.Id.Value, hero.Id.Value);
            }
        }

        return heroes;
    }

    public static TheoryData<string, string, AbilitySlot> Casts()
    {
        TheoryData<string, string, AbilitySlot> casts = [];
        foreach (ShippedFaction shipped in ShippedDefinitions.Factions())
        {
            foreach (UnitRecord hero in shipped.Units.Where(unit => unit.Hero != null))
            {
                foreach (AbilitySlot slot in Enum.GetValues<AbilitySlot>().Where(slot => hero.Hero!.AbilityIn(slot)!.Kind != AbilityKind.Passive))
                {
                    casts.Add(shipped.Faction.Id.Value, hero.Id.Value, slot);
                }
            }
        }

        return casts;
    }

    /// <summary>On its own a Faction has all it needs, two Heroes (but for a known gap) and a Bot plan it can follow.</summary>
    [Theory]
    [MemberData(nameof(Factions))]
    public void AFactionsDefinitionsAreValidByThemselves(string id)
    {
        MatchDefinitions definitions = ShippedDefinitions.For(new DefinitionId(id));

        FactionRecord faction = Assert.Single(definitions.Factions);
        Assert.NotEmpty(faction.OpeningUnits);
        Assert.True(faction.UnitCap > 0);
        Assert.Equal(ShippedGaps.HeroesOf(faction.Id), faction.Buildings.Count(building => definitions.GetBuilding(building).HeroHome != null));
        Assert.All(faction.Buildings, building => Assert.True(definitions.GetBuilding(building).Buildable, $"\"{building}\" can't be placed."));
        Assert.NotEmpty(faction.BotPlan.Opening);
        Assert.All(faction.BotPlan.Opening, building => Assert.True(faction.CanPlace(building), $"The Bot plan opens with \"{building}\", which the Faction can't place."));
        Assert.All(faction.BotPlan.Expansions, expansion => Assert.True(faction.CanPlace(expansion.Building), $"The Bot plan expands with \"{expansion.Building}\", which the Faction can't place."));
    }

    /// <summary>A gap names a Faction that ships and lacks something; one that lacks nothing any more has to go.</summary>
    [Fact]
    public void EveryKnownGapIsOfAShippedFactionThatStillLacksHeroes()
    {
        Assert.Equal(ShippedGaps.Heroes.Count, ShippedGaps.Heroes.Select(gap => gap.Faction).Distinct().Count());
        Assert.All(ShippedGaps.Heroes, gap =>
        {
            Assert.InRange(gap.Missing, 1, ShippedGaps.HeroesPerFaction);
            ShippedFaction shipped = ShippedDefinitions.Factions().Single(each => each.Faction.Id == gap.Faction);
            Assert.Equal(ShippedGaps.HeroesPerFaction - gap.Missing, shipped.Units.Count(unit => unit.Hero != null));
        });
    }

    /// <summary>What a Faction adds to the catalogue is in reach of a Side that plays it; a recipe for a Deposit, in an Environment that has it.</summary>
    [Fact]
    public void EveryFactionReachesAllItAdds()
    {
        MatchDefinitions catalogue = ShippedDefinitions.Create();
        foreach (ShippedFaction shipped in ShippedDefinitions.Factions())
        {
            MatchDefinitions definitions = ShippedDefinitions.For(shipped.Faction.Id);
            FactoryRecipeRecord[] recipes =
            [
                .. definitions.Recipes,
                .. catalogue.Environments.SelectMany(world => catalogue.ReachableBy([shipped.Faction.Id], world.RawResources.Select(raw => raw.Good)).Recipes)
                    .Where(recipe => recipe.OnDeposit != null),
            ];
            Assert.All(shipped.Goods, good => Assert.Contains(good, definitions.Goods));
            // By id: a match narrows what a Worker gathers.
            Assert.All(shipped.Units, unit => Assert.Contains(definitions.Units, reached => reached.Id == unit.Id));
            // A crew shared with other Factions is narrowed to the Units this match has.
            Assert.All(shipped.Buildings, building => Assert.Contains(WithCrewOf(definitions, building), definitions.Buildings));
            Assert.All(shipped.Recipes, recipe => Assert.Contains(recipe, recipes));
        }
    }

    private static BuildingRecord WithCrewOf(MatchDefinitions definitions, BuildingRecord building) => building.Crew is CrewRecord crew
        ? building with { Crew = crew with { Members = [.. crew.Members.Where(member => definitions.Units.Any(unit => unit.Id == member.Unit))] } }
        : building;

    [Fact]
    public void AbilityIdsAreUniqueAcrossAllFactions()
    {
        IEnumerable<DefinitionId> abilities = ShippedDefinitions.Factions()
            .SelectMany(shipped => shipped.Units).SelectMany(unit => unit.Hero?.Abilities ?? []).Select(ability => ability.Id);

        Assert.Empty(abilities.GroupBy(id => id).Where(same => same.Count() > 1).Select(same => same.Key));
    }

    /// <summary>
    /// The limits: half a cell (ADR 0016), and three quarters of one for a Hero (ADR 0019). A Unit meant to be wider
    /// is a new decision: this test should fail when one is added, and get an exception made on purpose.
    /// </summary>
    [Theory]
    [MemberData(nameof(Factions))]
    public void AUnitIsAtMostHalfABuildGridCellWideAndAHeroThreeQuarters(string id)
    {
        MatchDefinitions shipped = ShippedDefinitions.For(new DefinitionId(id));
        Assert.All(shipped.Units, unit =>
            Assert.True(
                unit.Radius * 2f <= BuildGrid.CellSize * (TestHeroes.IsHeroBody(shipped, unit) ? 0.75f : 0.5f),
                $"\"{unit.Id}\" is {unit.Radius * 2f} m wide."));
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public void AHeroSpawnsDiesAndReturns(string faction, string hero)
    {
        Match match = OnFlatGround(new DefinitionId(faction));
        DefinitionId home = match.FactionOf(SideId.Cyan).Buildings
            .Single(building => match.Definitions.GetBuilding(building).HeroHome?.Hero.Value == hero);
        EntityId site = match.AddBuilding(SideId.Cyan, home, Vector3.Zero, underConstruction: true);
        Assert.Null(TestHeroes.HeroOf(match));

        match.FinishConstruction(site);
        RunSeconds(match, 1f);
        UnitState first = Assert.IsType<UnitState>(TestHeroes.HeroOf(match));
        Assert.Equal(hero, first.Definition.Value);

        TestHeroes.Kill(match, first.Id);
        Assert.Null(TestHeroes.HeroOf(match));
        RunSeconds(match, match.Definitions.Rules.HeroRespawnSeconds + 1f);
        UnitState second = Assert.IsType<UnitState>(TestHeroes.HeroOf(match));
        Assert.Equal(hero, second.Definition.Value);
        Assert.NotEqual(first.Id, second.Id);
    }

    /// <summary>
    /// With one of each of the Side's Units and buildings, a Construction site of each Side and an enemy of each Unit
    /// around the Hero, some target lets every cast go off.
    /// </summary>
    [Theory]
    [MemberData(nameof(Casts))]
    public void EveryCastCanBeOrdered(string faction, string hero, AbilitySlot slot)
    {
        Match match = OnFlatGround(new DefinitionId(faction));
        AbilityRecord ability = match.Definitions.GetUnit(new DefinitionId(hero)).Hero!.AbilityIn(slot)!;
        UnitState caster = StageCast(match, new DefinitionId(hero));

        List<OrderRejection> refusals = [];
        foreach ((Vector3 point, EntityId target) in TargetsOf(match, ability))
        {
            match.Submit(SideId.Cyan, MatchOrder.CastAbility(SideId.Cyan, caster.Id, slot, point, target, ability.Choices.Count));
            TickResult result = match.Step();
            if (result.Outcomes[0].Succeeded)
            {
                Assert.Contains(result.Events.OfType<AbilityCast>(), cast => cast.Ability == ability.Id && cast.Caster == caster.Id);
                return;
            }

            refusals.Add(result.Outcomes[0].Rejection);
        }

        Assert.Fail($"\"{ability.Id}\" was refused everywhere: {string.Join(", ", refusals.Distinct())}.");
    }

    /// <summary>Plain ticks, without the Keyframe checks of <see cref="TestMatches.RunTicks"/>: these checks run for every Hero there is.</summary>
    private static void RunSeconds(Match match, float seconds)
    {
        for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
        {
            match.Step();
        }
    }

    /// <summary>A 1v1 of <paramref name="faction"/> against itself on 64 m of flat ground, on its own definitions alone, each HQ in a far corner.</summary>
    private static Match OnFlatGround(DefinitionId faction)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(64f, 64f), Factions = [faction, faction] };
        Match match = new(settings, ShippedDefinitions.For(settings.Factions), TestMaps.FlatPathfinder(64, 64));
        match.AddBuilding(SideId.Cyan, match.FactionOf(SideId.Cyan).Hq, new Vector3(-28f, 0f, -28f));
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(28f, 0f, 28f));
        return match;
    }

    /// <summary>Puts <paramref name="hero"/> in the middle of everything a cast could need, and fills the Stockpile.</summary>
    private static UnitState StageCast(Match match, DefinitionId hero)
    {
        TestMatches.SetGoods(match, SideId.Cyan, [.. match.Definitions.Goods.Select(good => new GoodAmount(good.Id, 200))]);
        EntityId caster = match.SpawnUnit(SideId.Cyan, hero, Vector3.Zero);
        DefinitionId[] buildings =
        [
            .. match.FactionOf(SideId.Cyan).Buildings.Where(id => match.Definitions.GetBuilding(id) is { IsHq: false, HeroHome: null }),
        ];
        for (int i = 0; i <= buildings.Length; i++)
        {
            // The one more is a site of the first.
            match.AddBuilding(SideId.Cyan, buildings[i % buildings.Length], Around(i, buildings.Length + 1, StageRadius), underConstruction: i == buildings.Length);
        }

        match.AddBuilding(SideId.Orange, buildings[0], new Vector3(4f, 0f, 0f), underConstruction: true);
        // A finished one to rob, break or spoil; only a factory can be spoiled.
        DefinitionId[] factories = [.. buildings.Where(id => match.Definitions.GetBuilding(id).IsAutomaticFactory)];
        match.AddBuilding(SideId.Orange, factories is [DefinitionId factory, ..] ? factory : buildings[0], new Vector3(-4f, 0f, 0f));
        match.AddDeposit(match.Definitions.Goods[0].Id, new Vector3(0f, 0f, StageRadius + 6f), 100);
        DefinitionId[] units = [.. match.Definitions.Units.Where(unit => unit.Hero == null).Select(unit => unit.Id)];
        for (int i = 0; i < units.Length; i++)
        {
            match.SpawnUnit(SideId.Cyan, units[i], Around(i, units.Length, 1.5f));
            match.SpawnUnit(SideId.Orange, units[i], Around(i, units.Length, 2.5f));
        }

        if (match.OathsOf(SideId.Cyan) is SideOaths oaths)
        {
            match.Step(); // It may take a sworn Oath.
            match.Submit(SideId.Cyan, MatchOrder.Choose(SideId.Cyan, oaths.Offers[0]));
            match.Step();
        }

        return match.GetUnit(caster);
    }

    /// <summary>What to try <paramref name="ability"/> on, by its targeting: nothing, points round the Hero, or whatever Units, buildings or Deposits there are.</summary>
    private static List<(Vector3 Point, EntityId Target)> TargetsOf(Match match, AbilityRecord ability)
    {
        const int directions = 16;
        return ability.Targeting switch
        {
            AbilityTargeting.Self => [(default, EntityId.None)],
            AbilityTargeting.FriendlyUnit or AbilityTargeting.EnemyUnit => [.. match.Units.Select(unit => (unit.Position, unit.Id))],
            AbilityTargeting.Building or AbilityTargeting.EnemyBuilding => [.. match.Buildings.Select(building => (building.Position, building.Id))],
            AbilityTargeting.Deposit => [.. match.Deposits.Select(deposit => (deposit.Position, deposit.Id))],
            _ =>
            [
                .. new[] { 0.6f, 0.9f, 0.3f }.SelectMany(share => Enumerable.Range(0, directions)
                    .Select(i => (Around(i, directions, share * (ability.CastRange > 0f ? ability.CastRange : StageRadius)), EntityId.None))),
            ],
        };
    }

    /// <summary>Place <paramref name="index"/> of <paramref name="count"/> on a ring of <paramref name="radius"/> round the middle.</summary>
    private static Vector3 Around(int index, int count, float radius)
    {
        double angle = index * 2 * SimMath.Pi / count;
        return new Vector3(radius * (float)SimMath.Cos(angle), 0f, radius * (float)SimMath.Sin(angle));
    }
}
