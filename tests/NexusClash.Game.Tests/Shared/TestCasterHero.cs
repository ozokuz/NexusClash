using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Heroes;
using NexusClash.Heroes.Effects;
using NexusClash.Simulation.Definitions;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Gives Foreman-01 test-only casts for as long as the returned token lives, so its building brings a Hero that names
/// a friendly Unit first, an enemy Unit or an enemy building second, and one of three choices as support.
/// </summary>
internal static class TestCasterHero
{
    public const float Range = 8f;

    public static IDisposable Install(AbilityTargeting second = AbilityTargeting.EnemyUnit)
    {
        UnitDefinition foreman = UnitCatalog.Default.Find(HeroIds.Foreman)!;
        Restore restore = new(foreman, foreman.Abilities);
        AbilityDefinition[] abilities = [.. foreman.Abilities];
        abilities[(int)AbilitySlot.FirstCombat] = Cast("test_haste", "Haste", AbilityTargeting.FriendlyUnit, AbilityTargetLimits.NoHeroes,
            new OverclockBurstDefinition { Seconds = 4f, MoveFactor = 2f, FireFactor = 2f, TiredFactor = 1f });
        abilities[(int)AbilitySlot.SecondCombat] = second == AbilityTargeting.EnemyBuilding
            ? Cast("test_halt", "Halt", second, AbilityTargetLimits.NoHqs, new BraceBuildingDefinition { Seconds = 4f })
            : Cast("test_drag", "Drag", second, AbilityTargetLimits.None, new MagnetPullDefinition { Seconds = 1f, Speed = 4f });
        AbilityDefinition spend = Cast("test_spend", "Spend", AbilityTargeting.Direction, AbilityTargetLimits.None,
            new PiercingLineDefinition { Width = 1f, Damage = 20, Length = 8f, Good = "metal", MaxGoods = 12, DamagePerGood = 3f });
        spend.Choices = [0.25f, 0.5f, 1f];
        spend.ChoiceNames = ["A quarter", "Half", "All"];
        abilities[(int)AbilitySlot.Support] = spend;
        foreman.Abilities = abilities;
        return restore;
    }

    private static AbilityDefinition Cast(string id, string name, AbilityTargeting targeting, AbilityTargetLimits limits, AbilityEffectDefinition effect) => new()
    {
        Id = id,
        DisplayName = name,
        Description = name,
        Icon = new PlaceholderTexture2D(),
        Kind = AbilityKind.Castable,
        Targeting = targeting,
        TargetLimits = limits,
        CooldownSeconds = 10f,
        CastRange = Range,
        Effect = effect,
    };

    private sealed class Restore(UnitDefinition hero, AbilityDefinition[] abilities) : IDisposable
    {
        public void Dispose() => hero.Abilities = abilities;
    }
}
