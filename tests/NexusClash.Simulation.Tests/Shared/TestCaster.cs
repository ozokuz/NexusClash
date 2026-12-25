using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// A test-only Hero whose three casts are whatever effects a test gives it, ready again at once. Both
/// Sides have it, so a test can turn what one of them casts on the other. The Worker and the Combat robot are those of
/// <see cref="TestMatches"/>, so the numbers a test names are a test's own.
/// </summary>
internal static class TestCaster
{
    public static readonly DefinitionId Id = new("test_caster");

    /// <summary>A 1v1 of Clankers on 64 m of flat ground, or on <paramref name="map"/>, in which <see cref="Id"/> casts <paramref name="casts"/> from the first castable slot on.</summary>
    public static Match Match(IReadOnlyList<AbilityEffect> casts, GeneratedMap? map = null, bool fogOfWar = false)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchDefinitions test = TestMatches.Definitions();
        IEnumerable<UnitRecord> units = shipped.Units.Select(unit => unit.Id == TestMatches.Worker || unit.Id == TestMatches.CombatRobot ? test.GetUnit(unit.Id) : unit);
        MatchDefinitions definitions = shipped.With(units: [.. units, Record(casts)]);
        if (map == null)
        {
            return TestHeroes.Match(TestHeroes.Clankers, fogOfWar: fogOfWar, definitions: definitions);
        }

        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { Map = map, FogOfWar = fogOfWar, Factions = [TestHeroes.Clankers, TestHeroes.Clankers] };
        return new Match(settings, TestDamage.WithAttackers(definitions), TestMaps.Pathfinder(map.Terrain));
    }

    /// <summary>Spawns the Hero for <paramref name="side"/>.</summary>
    public static UnitState Spawn(Match match, Vector3 at, SideId side = SideId.Cyan) => match.GetUnit(match.SpawnUnit(side, Id, at));

    /// <summary>Spawns a Combat robot with a full Magazine: 10 damage a second up to 7 m away.</summary>
    public static EntityId Shooter(Match match, SideId side, Vector3 at)
    {
        EntityId robot = match.SpawnUnit(side, TestMatches.CombatRobot, at);
        match.SetAmmo(robot, 24);
        return robot;
    }

    /// <summary>Gives every enemy within 8 m <paramref name="conditions"/>.</summary>
    public static AffectUnits OnEnemies(params UnitCondition[] conditions) => new(AffectedUnits.Enemies, 8f, [], [.. conditions]);

    /// <summary>The damage of each hit <paramref name="attacker"/> lands on <paramref name="target"/> in <paramref name="seconds"/> of an Attack.</summary>
    public static int[] HitsOf(Match match, EntityId attacker, EntityId target, float seconds)
    {
        SideId side = match.GetUnit(attacker).Side;
        match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.Attack, side, [attacker], target));
        return HitsBy(match, attacker, seconds);
    }

    /// <summary>The damage of each hit <paramref name="attacker"/> lands in the next <paramref name="seconds"/>.</summary>
    public static int[] HitsBy(Match match, EntityId attacker, float seconds)
    {
        List<int> hits = [];
        for (int i = 0; i < seconds * TickRate.TicksPerSecond; i++)
        {
            hits.AddRange(ScenarioKeyframes.Step(match).Events.OfType<EntityDamaged>().Where(hit => hit.Source == attacker).Select(hit => hit.Amount));
        }

        return [.. hits];
    }

    private static UnitRecord Record(IReadOnlyList<AbilityEffect> casts)
    {
        AbilityRecord Cast(int slot) => new()
        {
            Id = new DefinitionId($"test_cast_{slot}"),
            Kind = AbilityKind.Castable,
            Targeting = casts.ElementAtOrDefault(slot) is LeapToPoint ? AbilityTargeting.Point : AbilityTargeting.Self,
            CastRange = 30f,
            Effect = casts.ElementAtOrDefault(slot) ?? new AffectUnits(AffectedUnits.Self, 0f, [], [new UnitCondition(UnitConditionKind.MoveSpeed, 1f)]),
        };

        static AbilityRecord Passive(string id) => new() { Id = new DefinitionId(id), Effect = new RetrainSpeed(1f) };

        return new UnitRecord
        {
            Id = Id,
            MaxHp = 300,
            Speed = 3f,
            SightRange = 12f,
            InteractionReach = 1.25f,
            Radius = 0.375f,
            Weapon = new WeaponRecord { Damage = 10, Interval = 1f, Range = 1.4f },
            Hero = new HeroRecord([Passive("test_passive_0"), Cast(0), Cast(1), Passive("test_passive_1"), Cast(2)]),
        };
    }
}
