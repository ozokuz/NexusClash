using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Matches with <see cref="TestBuyouts"/>'s whole economy in which every Side may have a test-only Hero. Its support abilities are for combat, and
/// mean what a test gives them where there is none; the cast is ready again after <see cref="CooldownSeconds"/>.
/// </summary>
internal static class TestTradingHero
{
    public const int HomeCredits = 300;
    public const int FromSeconds = 5;
    public const int CooldownSeconds = 8;

    public static readonly DefinitionId Id = new("test_trading_hero");
    public static readonly DefinitionId Home = new("test_hero_home");
    public static readonly DefinitionId SecondCast = new("test_support_without_combat");

    public static HeroRulesRecord Rules { get; } = new() { HomeCredits = HomeCredits, FromSeconds = FromSeconds, SupportCooldownSeconds = CooldownSeconds, RaceWeight = 2, AreSeenByAll = true };

    /// <summary>The definitions with the Hero, whose support abilities mean <paramref name="passive"/> and <paramref name="cast"/> without combat.</summary>
    public static MatchDefinitions Definitions(
        AbilityEffect? passive = null, AbilityEffect? cast = null, AbilityTargeting targeting = AbilityTargeting.Self, float range = 12f, System.Func<EconomyRecord, EconomyRecord>? edit = null)
    {
        MatchDefinitions from = TestBuyouts.WithDeals();
        return from.With(
            units: [.. from.Units, Hero(passive ?? new RetrainSpeed(1f), cast ?? new CallCombatUnits(1f, 1f), targeting, range)],
            buildings:
            [
                .. from.Buildings,
                from.GetBuilding(TestMatches.Shed) with { Id = Home, Places = 1, HeroHome = new HeroHomeRecord(Id, ShippedGoods.Of(metal: 5)), Cost = ShippedGoods.Of(wood: 45) },
            ],
            factions: [.. from.Factions.Select(faction => faction with { Buildings = [.. faction.Buildings, Home] })],
            modes: [.. from.Modes.Select(mode => mode.Economy is EconomyRecord economy ? WithRules(mode, (edit ?? (same => same))(economy with { Heroes = Rules })) : mode)]);
    }

    private static MatchModeRecord WithRules(MatchModeRecord mode, EconomyRecord economy) =>
        mode with { Economy = economy, Logistics = economy.Freight == null ? mode.Logistics : LogisticsKind.FreightedStockpile };

    /// <summary>A match on 32 m of flat ground in which every Side has 5000 Credits and 40 each of Wood, Ore and Crystal.</summary>
    public static Match OnFlatGround(MatchDefinitions definitions, MatchFormat format = MatchFormat.OneVsOne, bool fogOfWar = false)
    {
        Match match = TestNeighbourhood.OnFlatGround(format, definitions, fogOfWar);
        foreach (SideId side in MatchFormats.Sides(format))
        {
            TestDebt.Give(match, side, 5000, ShippedGoods.Of(wood: 40, ore: 40, crystal: 40));
        }

        return match;
    }

    public static UnitState Spawn(Match match, Vector3 at, SideId side = SideId.Cyan) => match.GetUnit(match.SpawnUnit(side, Id, at));

    private static UnitRecord Hero(AbilityEffect passive, AbilityEffect cast, AbilityTargeting targeting, float range)
    {
        static AbilityRecord Passive(string id, AbilityEffect effect) => new() { Id = new DefinitionId(id), Effect = effect };
        static AbilityRecord Cast(string id, AbilityEffect effect, AbilityTargeting targeting) =>
            new() { Id = new DefinitionId(id), Kind = AbilityKind.Castable, Targeting = targeting, CastRange = 12f, CooldownSeconds = 1f, Effect = effect };

        StickyBomb bomb = new(1f, 10, 1f, 5);
        return new UnitRecord
        {
            Id = Id,
            MaxHp = 300,
            Speed = 3.5f,
            SightRange = 12f,
            InteractionReach = 1.25f,
            Radius = 0.375f,
            Weapon = new WeaponRecord { Damage = 10, Interval = 1f, Range = 1.4f },
            Hero = new HeroRecord(
            [
                Passive("test_combat_passive", new Rhythm(60f, 1f, 1f)),
                Cast("test_combat_0", bomb, AbilityTargeting.EnemyUnit),
                Cast("test_combat_1", bomb, AbilityTargeting.EnemyUnit),
                Passive("test_support_passive", new RicherWrecks(ShippedGoods.Metal, 8f, 2f)) with { WithoutCombat = Passive("test_passive_without_combat", passive) },
                Cast("test_support", bomb, AbilityTargeting.EnemyUnit) with { WithoutCombat = Cast(SecondCast.Value, cast, targeting) with { CastRange = range } },
            ]),
        };
    }
}
