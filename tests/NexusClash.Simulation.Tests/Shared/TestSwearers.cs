using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// A test-only Faction that swears Oaths, the Swearers: at a Stone they swear for Honour. In a Ring their
/// Workers Retrain into Brawlers, who strike faster the more they are hurt, and Pipers, who have no weapon
/// and strengthen the Units near them.
/// </summary>
internal static class TestSwearers
{
    public static readonly DefinitionId Swearers = new("test_swearers");
    public static readonly DefinitionId Honour = new("test_honour");
    public static readonly DefinitionId Stone = new("test_stone");
    public static readonly DefinitionId Ring = new("test_ring");
    public static readonly DefinitionId Brawler = new("test_brawler");
    public static readonly DefinitionId Piper = new("test_piper");

    public const float RestSeconds = 2f;
    public const float BrokenSeconds = 3f;
    public const float AuraRadius = 6f;

    /// <summary>One Oath of each kind, with the numbers of the Gorrakai's.</summary>
    public static readonly ValueList<OathRecord> AllOaths =
    [
        new OathRecord { Id = new("test_tear"), Task = OathTask.DestroyBuildings, Count = 1, Seconds = 120f, Reward = 20 },
        new OathRecord { Id = new("test_blood"), Task = OathTask.DefeatCombatUnits, Count = 3, Seconds = 90f, Reward = 15 },
        new OathRecord { Id = new("test_nobody"), Task = OathTask.LoseNobody, Seconds = 60f, Reward = 12 },
        new OathRecord { Id = new("test_ground"), Task = OathTask.HoldGround, Count = 4, Seconds = 120f, HoldSeconds = 40f, Reward = 15 },
        new OathRecord { Id = new("test_arms"), Task = OathTask.RetrainFighters, Count = 4, Seconds = 90f, Reward = 8 },
        new OathRecord { Id = new("test_hall"), Task = OathTask.FinishBuildings, Count = 2, Seconds = 120f, Reward = 8 },
    ];

    public static OathRecord OathOf(OathTask task) => AllOaths.First(oath => oath.Task == task);

    public static MatchDefinitions AddTo(MatchDefinitions definitions, params OathRecord[] oaths)
    {
        BuildingRecord plain = definitions.GetBuilding(TestMatches.Station) with { StationGood = null, Cost = [], ConstructionSeconds = 1f };
        UnitRecord worker = definitions.GetUnit(TestMatches.Worker);
        UnitRecord brawler = worker with
        {
            Id = Brawler,
            BuildCost = [],
            MaxHp = 100,
            Gathering = null,
            CanBuild = false,
            Weapon = new WeaponRecord { Damage = 20, Interval = 1f, Range = 1.25f, PicksTargets = true, WoundedAttackSpeed = 1.5f },
        };
        return definitions.With(
            goods: [.. definitions.Goods, new GoodRecord { Id = Honour }],
            units:
            [
                .. definitions.Units,
                brawler,
                brawler with
                {
                    Id = Piper,
                    Weapon = null,
                    Aura = new AuraRecord
                    {
                        Radius = AuraRadius,
                        Units = [TestMatches.Worker, Brawler, Piper],
                        Effects = [new AuraEffect(UnitConditionKind.DamageDealt, 1.5f), new AuraEffect(UnitConditionKind.MoveSpeed, 1.1f)],
                        StandBehind = 3f,
                        EscortSlack = 0.5f,
                        EscortReach = 2f,
                    },
                },
            ],
            buildings:
            [
                .. definitions.Buildings,
                plain with { Id = Stone, MaxPerSide = 1 },
                plain with
                {
                    Id = Ring,
                    Places = 4,
                    Retrains =
                    [
                        new RetrainRecord { From = TestMatches.Worker, To = Brawler, Seconds = 1f },
                        new RetrainRecord { From = TestMatches.Worker, To = Piper, Seconds = 1f },
                        new RetrainRecord { From = Brawler, To = TestMatches.Worker, Seconds = 1f },
                    ],
                },
            ],
            factions:
            [
                .. definitions.Factions,
                new FactionRecord
                {
                    Id = Swearers,
                    Hq = TestMatches.Hq,
                    Buildings = [TestMatches.Hq, TestMatches.Station, Stone, Ring],
                    UnitCap = 32,
                    Oaths = new OathsRecord
                    {
                        SwornAt = Stone,
                        Good = Honour,
                        Oaths = oaths.Length > 0 ? [.. oaths] : AllOaths,
                        SecondsBetween = RestSeconds,
                        BrokenDamageFactor = 0.8f,
                        BrokenSeconds = BrokenSeconds,
                    },
                },
            ]);
    }

    /// <summary>
    /// A match on 40 m of flat ground in which Cyan plays the Swearers, with an HQ in the west, and the rest the
    /// Clankers, the first enemy with one in the east. The Swearers know only <paramref name="oaths"/>, or all of them.
    /// </summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.OneVsOne, bool fogOfWar = false, int seed = 7, params OathRecord[] oaths)
    {
        int others = MatchFormats.Sides(format).Count - 1;
        MatchStartSettings settings = new(format, seed)
        {
            FogOfWar = fogOfWar,
            MapSize = new Vector2(40f, 40f),
            Factions = [Swearers, .. Enumerable.Repeat(TestFactions.Clankers, others)],
        };
        Match match = new(settings, AddTo(TestMatches.Definitions(), oaths), TestMaps.FlatPathfinder(40, 40));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-16f, 0f, 0f));
        match.AddBuilding(MatchFormats.EnemiesOf(format, SideId.Cyan)[0], TestMatches.Hq, new Vector3(16f, 0f, 0f));
        return match;
    }

    public static SideOaths OathsOf(Match match) => match.OathsOf(SideId.Cyan)!;

    public static int HonourOf(Match match) => match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, Honour);

    /// <summary>Gives Cyan a finished Stone and runs the tick that brings its first offers.</summary>
    public static EntityId RaiseStone(Match match)
    {
        EntityId stone = match.AddBuilding(SideId.Cyan, Stone, new Vector3(-16f, 0f, 15f));
        TestMatches.RunTicks(match, 1);
        Assert.NotEmpty(OathsOf(match).Offers);
        return stone;
    }

    /// <summary>Cyan swears <paramref name="oath"/>, the first tick of whose time runs with it.</summary>
    public static void Swear(Match match, DefinitionId oath)
    {
        OrderOutcome outcome = TestMatches.Order(match, SideId.Cyan, MatchOrder.Choose(SideId.Cyan, oath));
        Assert.True(outcome.Succeeded, $"The Oath was refused: {outcome.Rejection}.");
    }

    /// <summary>Spawns <paramref name="count"/> Units for <paramref name="side"/> in a row from <paramref name="at"/> on.</summary>
    public static List<EntityId> Spawn(Match match, SideId side, DefinitionId unit, Vector3 at, int count = 1) =>
        [.. Enumerable.Range(0, count).Select(i => match.SpawnUnit(side, unit, at + new Vector3(0f, 0f, i)))];
}
