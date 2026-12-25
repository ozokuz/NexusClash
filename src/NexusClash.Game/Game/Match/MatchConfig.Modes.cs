using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Entities.Units;
using NexusClash.Heroes;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Match;

public sealed partial class MatchConfig
{
    /// <summary>Every Match mode this build has, the default one first, whether or not it is offered.</summary>
    public static IReadOnlyList<MatchModeDefinition> AvailableModes => LoadDefaultRules().ModeCatalog?.Modes ?? [];

    /// <summary>The Match modes the Host may pick in Match setup.</summary>
    public static IReadOnlyList<MatchModeDefinition> OfferedModes => [.. Array.FindAll([.. AvailableModes], mode => mode.Offered)];

    /// <summary>The Match mode <paramref name="id"/>, offered or not; null when this build has none.</summary>
    public static MatchModeDefinition? FindMode(DefinitionId id) => Array.Find([.. AvailableModes], mode => mode.Id == id.Value);

    /// <summary>The Match mode's name for the player, or its id when this build doesn't have it.</summary>
    public static string GetModeDisplayName(DefinitionId id) => FindMode(id)?.DisplayName ?? id.Value;

    /// <summary>The Match mode this match is played in; null plays the default one.</summary>
    public DefinitionId? Mode;

    /// <summary>The id of the Match mode this match is played in, also when it is the default one.</summary>
    public DefinitionId PlayedMode => Mode ?? new DefinitionId(AvailableModes[0].Id);

    private (DefinitionId Mode, DefinitionId? Environment, MapSettings Map, IReadOnlyList<DefinitionId> SideFactions, ValueList<FactionRecord> Factions)? _playedFactions;

    /// <summary>True when nobody can fight in this match.</summary>
    public bool IsCombatOff => Mode is DefinitionId mode && FindMode(mode) is { CombatOff: true };

    /// <summary><see cref="FactionOf"/> as the Match mode of this match plays it: without what is only for fighting when nobody can, and with the buildings the mode adds.</summary>
    private FactionRecord PlayedFactionOf(SideId side)
    {
        FactionRecord faction = FactionOf(side);
        if (Mode is not DefinitionId mode)
        {
            return faction;
        }

        if (_playedFactions is not { } played || played.Mode != mode || played.Environment != Environment || played.Map != MapSettings || !ReferenceEquals(played.SideFactions, SideFactions))
        {
            _playedFactions = played = (mode, Environment, MapSettings, SideFactions, BuildMatchDefinitions().Factions);
        }

        return played.Factions.First(one => one.Id == faction.Id);
    }

    /// <summary>What Heroes cost and count for in this match; null in a Match mode in which they are what they are elsewhere.</summary>
    public HeroRulesDefinition? HeroRules => Mode is DefinitionId mode ? FindMode(mode)?.Economy?.Heroes : null;

    /// <summary>What building <paramref name="id"/> costs in Credits in this match; 0 for one paid for in Goods.</summary>
    public int GetBuildingCredits(DefinitionId id) => Buildings.Find(id) is { IsHeroHome: true } ? HeroRules?.HomeCredits ?? 0 : 0;

    private readonly Dictionary<(AbilityDefinition Ability, float Cooldown), AbilityDefinition> _slowed = [];

    /// <summary>
    /// The ability <paramref name="hero"/> has in <paramref name="slot"/> in this match, as it is in its Match mode; null for none, and for one the mode leaves out.
    /// </summary>
    public AbilityDefinition? AbilityOf(UnitDefinition hero, AbilitySlot slot)
    {
        AbilityDefinition? ability = hero.AbilityIn(slot);
        if (ability == null || Mode is not DefinitionId mode || FindMode(mode) is not { } played)
        {
            return ability;
        }

        ability = played.CombatOff ? ability.WithoutCombat ?? ability : ability;
        if (!played.ToRecord().Allows(ability.ToRecord(), slot))
        {
            return null;
        }

        return ability.Kind != AbilityKind.Passive && played.Economy?.Heroes is { } rules ? Slowed(ability, rules.SupportCooldownSeconds) : ability;
    }

    /// <summary><paramref name="ability"/> with the cooldown of the Match mode; the same one each time.</summary>
    private AbilityDefinition Slowed(AbilityDefinition ability, float cooldown)
    {
        if (!_slowed.TryGetValue((ability, cooldown), out AbilityDefinition? slowed))
        {
            slowed = (AbilityDefinition)ability.Duplicate();
            slowed.CooldownSeconds = cooldown;
            _slowed.Add((ability, cooldown), slowed);
        }

        return slowed;
    }

    /// <summary>The Match modes as definition records; match rules that list none take the shipped ones.</summary>
    private static MatchModeRecord[] ModeRecords(MatchRulesResource rules) =>
        Array.ConvertAll((rules.ModeCatalog ?? LoadDefaultRules().ModeCatalog)?.Modes ?? [], mode => mode.ToRecord());
}
