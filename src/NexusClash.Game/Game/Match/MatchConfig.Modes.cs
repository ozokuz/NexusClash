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
    public static IReadOnlyList<MatchModeDefinition> AvailableModes => ModesOf(LoadDefaultRules());

    /// <summary>The Match modes the Host may pick in Match setup.</summary>
    public static IReadOnlyList<MatchModeDefinition> OfferedModes => [.. Array.FindAll([.. AvailableModes], mode => mode.Offered)];

    /// <summary>The Match mode <paramref name="id"/>, offered or not; null when this build has none.</summary>
    public static MatchModeDefinition? FindMode(DefinitionId id) => Array.Find([.. AvailableModes], mode => mode.Id == id.Value);

    /// <summary>The Match mode's name for the player, or its id when this build doesn't have it.</summary>
    public static string GetModeDisplayName(DefinitionId id) => FindMode(id)?.DisplayName ?? id.Value;

    /// <summary>The characters a Bot can have in the Match mode <paramref name="mode"/>; empty when its Bots have none.</summary>
    public static IReadOnlyList<BotCharacterDefinition> CharactersIn(DefinitionId mode) => FindMode(mode)?.BusinessBot?.Characters ?? [];

    /// <summary>The character of the Bot that plays <paramref name="side"/>; null for a player and for a Bot without one.</summary>
    public DefinitionId? CharacterOf(SideId side) => (int)side < Characters.Count ? Characters[(int)side] : null;

    /// <summary>The name of <see cref="CharacterOf"/> for the player; empty for none.</summary>
    public string CharacterNameOf(SideId side) =>
        CharacterOf(side) is DefinitionId id ? CharactersIn(PlayedMode).FirstOrDefault(character => character.Id == id.Value)?.DisplayName ?? id.Value : string.Empty;

    /// <summary>The Match mode this match is played in; null plays the default one.</summary>
    public DefinitionId? Mode;

    /// <summary>The id of the Match mode this match is played in, also when it is the default one.</summary>
    public DefinitionId PlayedMode => Mode ?? new DefinitionId(ModesOf(_rules ?? LoadDefaultRules())[0].Id);

    /// <summary>What the Factions as played were worked out for.</summary>
    private sealed record PlayedFor(DefinitionId Mode, DefinitionId? Environment, MapSettings Map, IReadOnlyList<DefinitionId> SideFactions);

    /// <summary>True when nobody can fight in this match.</summary>
    public bool IsCombatOff => Mode is DefinitionId mode && FindMode(mode) is { CombatOff: true };

    private (PlayedFor For, ValueList<FactionRecord> Factions)? _playedFactions;

    /// <summary><see cref="FactionOf"/> as this match plays it: with the buildings its Match mode adds, and without those that have no use in it, such as what is only for fighting when nobody can.</summary>
    private FactionRecord PlayedFactionOf(SideId side)
    {
        PlayedFor now = new(PlayedMode, Environment, MapSettings, SideFactions);
        if (_playedFactions is not { } played || played.For != now)
        {
            _playedFactions = played = (now, BuildMatchDefinitions().Factions);
        }

        DefinitionId id = FactionOf(side).Id;
        return played.Factions.First(one => one.Id == id);
    }

    /// <summary>The ability <paramref name="hero"/> has in <paramref name="slot"/> in this match; null for none, and for one the Match mode leaves out.</summary>
    public AbilityDefinition? AbilityOf(UnitDefinition hero, AbilitySlot slot) =>
        hero.AbilityIn(slot) is AbilityDefinition ability && !(Mode is DefinitionId mode && FindMode(mode) is { } played && !played.ToRecord().Allows(ability.ToRecord(), slot)) ? ability : null;

    /// <summary>The Match modes of <paramref name="rules"/>; match rules that list none take the shipped ones.</summary>
    private static MatchModeDefinition[] ModesOf(MatchRulesResource rules) => (rules.ModeCatalog ?? LoadDefaultRules().ModeCatalog)?.Modes ?? [];
}
