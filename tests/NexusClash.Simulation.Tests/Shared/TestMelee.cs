using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Test-only melee fighters: a Swordsman that charges, and a Shieldbearer that also blocks shots.</summary>
internal static class TestMelee
{
    public const float WeaponRange = 1.25f;
    public const float EngageRange = 8f;
    public const float Leash = 12f;
    public const float BlockChance = 0.4f;

    public static readonly DefinitionId Swordsman = new("test_swordsman");

    /// <summary>A Swordsman with a shield, tough enough to outlast hundreds of shots.</summary>
    public static readonly DefinitionId Shieldbearer = new("test_shieldbearer");

    /// <summary>The test match's definitions, or <paramref name="from"/>, with the melee fighters added.</summary>
    public static MatchDefinitions Definitions(MatchDefinitions? from = null)
    {
        MatchDefinitions definitions = from ?? TestMatches.Definitions();
        UnitRecord swordsman = new()
        {
            Id = Swordsman,
            MaxHp = 150,
            Speed = 3.5f,
            SightRange = 12f,
            Weapon = new WeaponRecord
            {
                Damage = 15,
                Interval = 1f,
                Range = WeaponRange,
                PicksTargets = true,
                Charge = new ChargeRecord(EngageRange, Leash),
            },
            InteractionReach = 1.25f,
        };
        return definitions.With(units:
        [
            .. definitions.Units,
            swordsman,
            swordsman with { Id = Shieldbearer, MaxHp = 1_000_000, ShieldBlockChance = BlockChance },
        ]);
    }
}
