using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The words for what a home can be made, which the Match mode's <see cref="PeopleDefinition"/> has.</summary>
public static class HomeText
{
    /// <summary>What a home can be made in <paramref name="config"/>'s mode; nothing in one without people.</summary>
    public static HomeUpgradeDefinition[] UpgradesIn(MatchConfig? config) =>
        config is { Mode: DefinitionId mode } ? MatchConfig.FindMode(mode)?.People?.HomeUpgrades ?? [] : [];

    public static HomeUpgradeDefinition? Find(UpgradeKind kind, MatchConfig? config) => Array.Find(UpgradesIn(config), upgrade => upgrade.Kind == kind);

    /// <summary>"Upper floor" for the word that opens it; null for any other word.</summary>
    public static string? NameOf(DefinitionId word, MatchConfig? config) => Array.Find(UpgradesIn(config), upgrade => BuildRights.IdOf(upgrade.Kind) == word)?.DisplayName;

    /// <summary>"Upper floor: 12s to go, people stay inside", then what it does; empty for a home that wasn't upgraded and for any other building.</summary>
    public static string Of(UpgradeView? upgrade, MatchConfig? config) => upgrade == null || Find(upgrade.Kind, config) is not HomeUpgradeDefinition made ? string.Empty
        : upgrade.IsClosed ? $"{made.DisplayName}: {Mathf.CeilToInt(upgrade.SecondsLeft)}s to go. People go on living here"
        : $"{made.DisplayName}. {made.Describe()}";
}
