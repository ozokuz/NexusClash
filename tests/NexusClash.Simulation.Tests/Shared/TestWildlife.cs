using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Colonies of <see cref="TestColonies"/> in a world whose only animals are those of one test, which puts each group where it needs it.</summary>
internal static class TestWildlife
{
    /// <summary>A strong animal that strikes what is beside it.</summary>
    public static readonly UnitRecord Strong = new()
    {
        Id = new DefinitionId("test_animal"),
        MaxHp = 200,
        Speed = 3f,
        SightRange = 10f,
        InteractionReach = 1.25f,
        Weapon = new WeaponRecord { Damage = 2, Interval = 1f, Range = 1.25f },
    };

    /// <summary>One that can't strike.</summary>
    public static readonly UnitRecord Shy = Strong with { Weapon = null };

    /// <summary>A match of two Elaran colonies, Cyan's HQ in the west, where <paramref name="animal"/> is what <paramref name="unit"/> does.</summary>
    public static Match Begin(UnitRecord unit, WildlifeRecord animal, params string[] changes) => TestColonies.BeginWith(whole => With(whole, unit, animal), changes: changes);

    public static MatchDefinitions With(MatchDefinitions whole, UnitRecord unit, WildlifeRecord animal) => whole.With(
        units: [.. whole.Units, unit],
        environments: [.. whole.Environments.Select(world => world with { Modes = [.. world.Modes.Select(mode => mode with { Wildlife = mode.Mode == TestColonies.Mode ? [animal] : [] })] })]);

    /// <summary>The animals alive, in Unit id order.</summary>
    public static UnitState[] Animals(Match match) => [.. match.Units.Where(unit => unit.Side == SideId.Neutral && unit.IsAlive)];

    /// <summary>Kills <paramref name="animal"/>.</summary>
    public static void Kill(Match match, UnitState animal)
    {
        match.StageHurt(animal.Id, 0);
        TestMatches.RunTicks(match, 1);
    }

    /// <summary>How much of <paramref name="good"/> lies on the ground.</summary>
    public static int OnGround(Match match, DefinitionId good) => match.Piles.Where(pile => pile.Good == good).Sum(pile => pile.Amount);
}
