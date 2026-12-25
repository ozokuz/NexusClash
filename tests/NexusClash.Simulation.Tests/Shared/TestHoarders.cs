using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// A test-only Faction with a Hoard, the Hoarders, who play with the buildings and Units of <see cref="TestMatches"/>
/// and a Digger, who strikes in melee for a round 100 and lives long. Metal and Crystal weigh 3 each, any other Good 1.
/// </summary>
internal static class TestHoarders
{
    public static readonly DefinitionId Hoarders = new("test_hoarders");
    public static readonly DefinitionId Digger = new("test_digger");

    public static readonly HoardRecord Rule = new() { WeightPerLevel = 40, MaxLevel = 6, DamagePerLevel = 0.05f, ProtectionPerLevel = 0.04f };

    /// <summary><paramref name="definitions"/> with the Hoarders as their last Faction.</summary>
    public static MatchDefinitions AddTo(MatchDefinitions definitions, int diggerDamage = 100, HoardRecord? rule = null) => definitions.With(
        goods: [.. definitions.Goods.Select(good => good with { HoardWeight = good.Id == ShippedGoods.Metal || good.Id == ShippedGoods.Crystal ? 3 : 1 })],
        units:
        [
            .. definitions.Units,
            definitions.GetUnit(TestMatches.Worker) with
            {
                Id = Digger,
                MaxHp = 100_000,
                Gathering = null,
                CanBuild = false,
                Weapon = new WeaponRecord { Damage = diggerDamage, Interval = 1f, Range = 1.25f, PicksTargets = true },
            },
        ],
        factions: [.. definitions.Factions, definitions.Factions[0] with { Id = Hoarders, OpeningGoods = [], Hoard = rule ?? Rule }]);

    /// <summary>
    /// A match on 40 m of flat ground in which Cyan plays the Hoarders, with an HQ in the west, and the rest the
    /// Clankers, or the Hoarders too when <paramref name="isMirror"/>; the first enemy has an HQ in the east.
    /// </summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.OneVsOne, bool fogOfWar = false, bool isMirror = false, int diggerDamage = 100)
    {
        int others = MatchFormats.Sides(format).Count - 1;
        MatchStartSettings settings = new(format, 7)
        {
            FogOfWar = fogOfWar,
            MapSize = new Vector2(40f, 40f),
            Factions = [Hoarders, .. Enumerable.Repeat(isMirror ? Hoarders : TestFactions.Clankers, others)],
        };
        Match match = new(settings, AddTo(TestMatches.Definitions(), diggerDamage), TestMaps.FlatPathfinder(40, 40));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-16f, 0f, 0f));
        match.AddBuilding(MatchFormats.EnemiesOf(format, SideId.Cyan)[0], TestMatches.Hq, new Vector3(16f, 0f, 0f));
        TestMatches.SetGoods(match, SideId.Cyan, []);
        return match;
    }

    /// <summary>Takes <paramref name="amount"/> of <paramref name="good"/> from one Stockpile and puts it in another, as a thief does.</summary>
    public static void Steal(Match match, SideId from, SideId to, DefinitionId good, int amount)
    {
        Assert.True(match.Goods.TryCharge(from, GoodsContext.SideWide, good, amount));
        match.Goods.Deposit(to, GoodsContext.SideWide, good, amount);
    }

    /// <summary>Has two Units strike each other until told otherwise.</summary>
    public static void Duel(Match match, EntityId one, EntityId other)
    {
        Attack(match, one, other);
        Attack(match, other, one);
    }

    public static void Attack(Match match, EntityId unit, EntityId target) =>
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [unit], target).Succeeded);

    /// <summary>The next hit between the two each way: what <paramref name="one"/> deals, then what it takes.</summary>
    public static (int Dealt, int Taken) NextHits(Match match, EntityId one, EntityId other)
    {
        int? dealt = null;
        int? taken = null;
        for (int i = 0; i < 3 * TickRate.TicksPerSecond && (dealt == null || taken == null); i++)
        {
            foreach (EntityDamaged hit in ScenarioKeyframes.Step(match).Events.OfType<EntityDamaged>())
            {
                dealt ??= hit.Source == one && hit.Target == other ? hit.Amount : null;
                taken ??= hit.Source == other && hit.Target == one ? hit.Amount : null;
            }
        }

        return (dealt ?? -1, taken ?? -1);
    }
}
