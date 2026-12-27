using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Heroes;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>What the key of an ability that needs a target does. settings.cfg keeps these names for a Hero or an ability.</summary>
public enum QuickCast
{
    /// <summary>It aims, and a click casts.</summary>
    Off,

    /// <summary>It casts at the cursor at once.</summary>
    OnPress,

    /// <summary>It aims for as long as it is held, and letting go casts at the cursor.</summary>
    OnRelease,
}

/// <summary>A Hero with the abilities that <see cref="QuickCast"/> means something for, for the list in the settings.</summary>
public sealed record QuickCastHero(UnitDefinition Hero, IReadOnlyList<AbilitySlot> Slots);

/// <summary>
/// How the player casts: one value for everything, which a Hero can have its own instead of, and an ability its own instead of that. Own values go by the ids of
/// Hero and ability, so those of a Hero this version doesn't know stay in the file. An ability has the same in a Match mode where it has a Second meaning.
/// </summary>
public sealed class QuickCastSettings
{
    private readonly Dictionary<string, QuickCast> _own = [];

    /// <summary>Raised when a Hero or an ability gets a value of its own or loses it; <see cref="General"/> tells of itself.</summary>
    public event Action? Changed;

    /// <summary>What goes for all that has no value of its own.</summary>
    public ChoiceSetting<QuickCast> General { get; } = new("quick_cast", QuickCast.Off, Enum.GetValues<QuickCast>());

    /// <summary>True when any Hero or ability has a value of its own.</summary>
    public bool HasOwn => _own.Count > 0;

    /// <summary>Every Hero of <paramref name="catalog"/> with an ability that is aimed, in its order. The rest would have nothing to set.</summary>
    public static IReadOnlyList<QuickCastHero> HeroesOf(UnitCatalog catalog) =>
        [.. catalog.All.Select(unit => new QuickCastHero(unit, [.. Enum.GetValues<AbilitySlot>().Where(slot => IsAimed(unit.AbilityIn(slot)))])).Where(hero => hero.Slots.Count > 0)];

    /// <summary>The own value of <paramref name="hero"/>, or of its ability in <paramref name="slot"/>; null when it uses the one above it.</summary>
    public QuickCast? OwnOf(UnitDefinition hero, AbilitySlot? slot = null) => _own.TryGetValue(KeyOf(hero, slot), out QuickCast own) ? own : null;

    /// <summary>Gives <paramref name="hero"/>, or its ability in <paramref name="slot"/>, a value of its own, or with null takes it away.</summary>
    public void SetOwn(UnitDefinition hero, AbilitySlot? slot, QuickCast? value)
    {
        if (OwnOf(hero, slot) == value)
        {
            return;
        }

        if (value is QuickCast own)
        {
            _own[KeyOf(hero, slot)] = own;
        }
        else
        {
            _own.Remove(KeyOf(hero, slot));
        }

        Changed?.Invoke();
    }

    /// <summary>What goes for <paramref name="hero"/>, or for its ability in <paramref name="slot"/>: the ability's own, else the Hero's own, else the general one.</summary>
    public QuickCast For(UnitDefinition hero, AbilitySlot? slot = null) => (slot == null ? null : OwnOf(hero, slot)) ?? OwnOf(hero) ?? General.Value;

    /// <summary>Has every Hero and ability use the general value again.</summary>
    public void ClearOwn()
    {
        if (HasOwn)
        {
            _own.Clear();
            Changed?.Invoke();
        }
    }

    /// <summary>Reads the own values from <paramref name="section"/>; one that is no <see cref="QuickCast"/> is left out.</summary>
    internal void ReadOwn(ConfigFile file, string section)
    {
        _own.Clear();
        foreach (string key in file.HasSection(section) ? file.GetSectionKeys(section) : [])
        {
            Variant saved = file.GetValue(section, key);
            if (saved.VariantType == Variant.Type.String && Enum.TryParse(saved.AsString(), out QuickCast own) && own.ToString() == saved.AsString())
            {
                _own[key] = own;
            }
        }
    }

    internal void WriteOwn(ConfigFile file, string section)
    {
        foreach ((string key, QuickCast own) in _own)
        {
            file.SetValue(section, key, own.ToString());
        }
    }

    private static bool IsAimed(AbilityDefinition? ability) =>
        ability != null && ((ability.Kind != AbilityKind.Passive && ability.Targeting != AbilityTargeting.Self) || IsAimed(ability.WithoutCombat));

    private static string KeyOf(UnitDefinition hero, AbilitySlot? slot) => slot is AbilitySlot its ? $"{hero.Id}/{hero.AbilityIn(its)?.Id}" : hero.Id;
}
