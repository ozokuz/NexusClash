using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// A test-only Faction that steals, the Thieves: a Filcher takes up to 8 of a Good from an enemy building in 3 s and brings it to the
/// Thief HQ or a Stall. They deal in Wood, and any Good they don't use is delivered as Trinkets. Their Hook takes 2 from the
/// Magazine it hits, and a Filcher can Retrain into one at a Den.
/// </summary>
internal static class TestThieves
{
    public static readonly DefinitionId Thieves = new("test_thieves");
    public static readonly DefinitionId Trinkets = new("test_trinkets");
    public static readonly DefinitionId Hq = new("test_thief_hq");
    public static readonly DefinitionId Stall = new("test_stall");
    public static readonly DefinitionId Den = new("test_den");
    public static readonly DefinitionId Filcher = new("test_filcher");
    public static readonly DefinitionId Hook = new("test_hook");

    public const int Amount = 8;
    public const float Seconds = 3f;
    public const int Drain = 2;

    /// <summary><paramref name="definitions"/> with the Thieves as another Faction.</summary>
    public static MatchDefinitions AddTo(MatchDefinitions definitions)
    {
        BuildingRecord plain = definitions.GetBuilding(TestMatches.Station) with { StationGood = null };
        UnitRecord worker = definitions.GetUnit(TestMatches.Worker);
        UnitRecord hook = worker with
        {
            Id = Hook,
            Gathering = null,
            CanBuild = false,
            Speed = 4f,
            Weapon = worker.Weapon! with { Damage = 1, PicksTargets = true, MagazineDrain = Drain },
        };
        return definitions.With(
            goods: [.. definitions.Goods, new GoodRecord { Id = Trinkets }],
            units:
            [
                .. definitions.Units,
                hook,
                worker with { Id = Filcher, Gathering = null, CanBuild = false, Speed = 4f, Stealing = new StealingRecord(Amount, Seconds, 3) },
            ],
            buildings:
            [
                .. definitions.Buildings,
                definitions.GetBuilding(TestMatches.Hq) with { Id = Hq },
                plain with { Id = Stall, TakesStolenGoods = true },
                plain with
                {
                    Id = Den, Places = 1, Retrains = [new RetrainRecord { From = Filcher, To = Hook, Cost = [], Seconds = 1f }],
                },
            ],
            factions:
            [
                .. definitions.Factions,
                new FactionRecord
                {
                    Id = Thieves, Hq = Hq, Buildings = [Hq, TestMatches.Station, Stall, Den], OpeningUnits = [new OpeningUnits(Filcher, 1)],
                    UnitCap = 20, UnusedGoodsBecome = Trinkets,
                },
            ]);
    }

    /// <summary>
    /// A match on 40 m of flat ground without openings: Cyan plays the Thieves and the rest the Clankers;
    /// without Fog of war unless <paramref name="fogOfWar"/>.
    /// </summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.OneVsOne, bool fogOfWar = false)
    {
        int others = MatchFormats.Sides(format).Count - 1;
        MatchStartSettings settings = new(format, 7)
        {
            FogOfWar = fogOfWar,
            MapSize = new Vector2(40f, 40f),
            Factions = [Thieves, .. Enumerable.Repeat(TestFactions.Clankers, others)],
        };
        return new Match(settings, AddTo(TestMatches.Definitions()), TestMaps.FlatPathfinder(40, 40));
    }

    /// <summary>All of <paramref name="good"/> there is: in every Stockpile and carried by every Unit.</summary>
    public static int TotalOf(Match match, DefinitionId good) =>
        MatchFormats.Sides(match.Settings.Format).Sum(side => TestMatches.GoodsOf(match, side)[good])
        + match.Units.Sum(unit => unit.Stolen is { } stolen && stolen.Good == good ? stolen.Amount : 0);

    /// <summary>Gives <paramref name="thief"/> the Order to steal from <paramref name="building"/> and runs until it carries something.</summary>
    public static void StealFrom(Match match, EntityId thief, EntityId building, float maxSeconds = 20f)
    {
        Xunit.Assert.True(TestOrders.For(match, Simulation.Orders.MatchOrderKind.Steal, [thief], building).Succeeded);
        Xunit.Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(thief).Stolen != null, maxSeconds), "Nothing was stolen.");
    }

    /// <summary>The <typeparamref name="T"/> events of the next <paramref name="seconds"/>.</summary>
    public static List<T> EventsDuring<T>(Match match, float seconds)
        where T : TickEvent
    {
        List<T> found = [];
        for (int i = 0; i < seconds * TickRate.TicksPerSecond; i++)
        {
            found.AddRange(ScenarioKeyframes.Step(match).Events.OfType<T>());
        }

        return found;
    }
}
