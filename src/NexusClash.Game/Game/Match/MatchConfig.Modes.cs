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

    /// <summary>The ability <paramref name="hero"/> has in <paramref name="slot"/> in this match; null for none, and for one the Match mode leaves out.</summary>
    public AbilityDefinition? AbilityOf(UnitDefinition hero, AbilitySlot slot) =>
        hero.AbilityIn(slot) is AbilityDefinition ability && !(Mode is DefinitionId mode && FindMode(mode) is { } played && !played.ToRecord().Allows(ability.ToRecord(), slot)) ? ability : null;

    /// <summary><paramref name="definitions"/> without what the Match mode of this match leaves out.</summary>
    private MatchDefinitions PlayedInMode(MatchDefinitions definitions) =>
        Mode is DefinitionId mode ? definitions.PlayedIn(definitions.ModeOrDefault(mode)) : definitions;

    /// <summary>The Match modes as definition records; match rules that list none take the shipped ones.</summary>
    private static MatchModeRecord[] ModeRecords(MatchRulesResource rules) =>
        Array.ConvertAll((rules.ModeCatalog ?? LoadDefaultRules().ModeCatalog)?.Modes ?? [], mode => mode.ToRecord());
}
