using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// A test-only Hero, Foreman-01 with other casts, for what an ability may name when it is cast. Its
/// abilities do what shipped ones do, so a test sees that the cast reached its target.
/// </summary>
internal static class TargetCaster
{
    public static readonly DefinitionId Id = new("target_caster");

    /// <summary>The seconds every cast of the caster is unavailable after it went off.</summary>
    public const float Cooldown = 10f;

    /// <summary>How far every targeted cast of the caster reaches, in metres.</summary>
    public const float Range = 8f;

    /// <summary>What a friendly Unit named by a cast gets: four seconds at twice its speed.</summary>
    public static readonly OverclockBurst Haste = new(0f, 4f, 2f, 2f, 1f, []);

    /// <summary>What an enemy Unit named by a cast gets: dragged to the Hero.</summary>
    public static readonly MagnetPull Drag = new(0f, 1f, 4f);

    /// <summary>What an enemy building named by a cast gets: it does no work for four seconds.</summary>
    public static readonly BraceBuilding Halt = new(4f);

    /// <summary>The shipped definitions with the caster among the Units, its first combat ability being <paramref name="cast"/>.</summary>
    public static MatchDefinitions With(AbilityRecord cast)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        UnitRecord foreman = shipped.GetUnit(ShippedHeroes.Foreman);
        AbilityRecord[] abilities = [.. foreman.Hero!.Abilities.Select(ability => ability with { Id = new DefinitionId($"test_{ability.Id}") })];
        abilities[(int)AbilitySlot.FirstCombat] = cast;
        return shipped.With(units: [.. shipped.Units, foreman with { Id = Id, Hero = new HeroRecord([.. abilities]) }]);
    }

    public static AbilityRecord Cast(AbilityEffect effect, AbilityTargeting targeting, AbilityTargetLimits limits = AbilityTargetLimits.None) => new()
    {
        Id = new DefinitionId("test_cast"),
        Kind = AbilityKind.Castable,
        CooldownSeconds = Cooldown,
        Targeting = targeting,
        TargetLimits = limits,
        CastRange = Range,
        Effect = effect,
    };
}
