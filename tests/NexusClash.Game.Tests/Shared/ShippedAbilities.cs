using System.Globalization;
using Godot;
using NexusClash.Data;
using NexusClash.Heroes;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Tests.Shared;

/// <summary>What the shipped Heroes' abilities are set to, for tests of the texts that show it.</summary>
internal static class ShippedAbilities
{
    /// <summary>The effect of the shipped <paramref name="hero"/>'s ability of that kind.</summary>
    public static T Effect<T>(DefinitionId hero)
        where T : AbilityEffect => UnitCatalog.Default.Find(hero)!.ToRecord().Hero!.EffectOf<T>()!;

    /// <summary>What the button of the ability in <paramref name="slot"/> says right after it was used.</summary>
    public static string Cooldown(DefinitionId hero, AbilitySlot slot) => WholeSeconds(UnitCatalog.Default.Find(hero)!.AbilityIn(slot)!.FullCooldown);

    /// <summary>Seconds as a countdown shows them.</summary>
    public static string WholeSeconds(float seconds) => Mathf.CeilToInt(seconds).ToString(CultureInfo.InvariantCulture);

    /// <summary>A bonus as a button shows it, 0.2 as "+20%".</summary>
    public static string Bonus(float share) => $"+{Mathf.RoundToInt(share * 100f)}%";
}
