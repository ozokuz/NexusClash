using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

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

    /// <summary>The Match modes as definition records; match rules that list none take the shipped ones.</summary>
    private static MatchModeRecord[] ModeRecords(MatchRulesResource rules) =>
        Array.ConvertAll((rules.ModeCatalog ?? LoadDefaultRules().ModeCatalog)?.Modes ?? [], mode => mode.ToRecord());
}
