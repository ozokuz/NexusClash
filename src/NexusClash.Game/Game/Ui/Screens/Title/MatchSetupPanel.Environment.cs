using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;
using NexusClash.World.MapGeneration;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Match setup's Environment, above the Map preset. It decides which Clusters and Elevation levels the Map
/// controls offer, together with the Match mode, so picking one refits the Map settings, and the Map presets apply to whichever is picked.
/// With only one Environment the row is disabled but still says what it is.
/// </summary>
public sealed partial class MatchSetupPanel
{
    [Export] private MatchDropdownRow _environmentRow = null!;
    [Export] private WorldCard _worldCard = null!;

    /// <summary>The Environment and the Match mode that the Map controls, their limits and the preview are set to, and what the Map keeps places free for: Map events, Traders and Glades.</summary>
    private (DefinitionId Environment, DefinitionId Mode, MapEventSettings Events, bool HasTraders, GladeAmount Glades, GladeDangers Dangers)? _shownEnvironment;
    private MapGenerationRules? _mapRules;

    public MatchDropdownRow EnvironmentRow => _environmentRow;
    public WorldCard WorldCard => _worldCard;

    private void ShowEnvironmentChoices()
    {
        _environmentRow.SetItems([.. MatchConfig.AvailableEnvironments.Select(environment => environment.DisplayName)]);
        _environmentRow.SetReadOnly(IsGuestView || MatchConfig.AvailableEnvironments.Count < 2);
    }

    /// <summary>Selects the Environment and, when it or the Match mode changed, sets the Map controls and the preview to it.</summary>
    private void RefreshEnvironmentRow()
    {
        _environmentRow.Select(MatchConfig.AvailableEnvironments.ToList().FindIndex(environment => environment.Id == Settings.Environment.Value));
        EconomySettings economy = Settings.PlayedEconomy;
        (DefinitionId, DefinitionId, MapEventSettings, bool, GladeAmount, GladeDangers) shown = (Settings.Environment, Settings.Mode, economy.Events, economy.HasTraders, Settings.PlayedGlades, Settings.PlayedGladeDangers);
        if (_shownEnvironment == shown)
        {
            return;
        }

        _shownEnvironment = shown;
        MatchRulesResource matchRules = MatchConfig.LoadDefaultRules();
        var config = MatchConfig.FromRules(matchRules);
        config.Environment = Settings.Environment;
        config.Mode = Settings.Mode;
        config.Economy = economy;
        config.Glades = Settings.PlayedGlades;
        config.GladeDangers = Settings.PlayedGladeDangers;
        EnvironmentRecord world = config.PlayedEnvironmentRecord;
        RawResourceDefinition[] rawResources = [.. config.PlayedRawResources.Where(raw => !world.IsReplaced(new DefinitionId(raw.Good)))];
        _worldCard.Show(config.PlayedEnvironment, Settings.Mode);
        _environmentRow.SetDescriptions(index => MatchSettingsDescriptions.Environment(MatchConfig.AvailableEnvironments[index], Settings.Mode));
        _mapRules = MapGenerationRules.FromConfig(config);
        _preview.SetRules(_mapRules);
        FillDefinition? cover = _mapRules.Fill is { } played ? System.Array.Find(config.PlayedEnvironment.FillsIn(config.PlayedMode), fill => fill.Id == played.Id.Value) : null;
        _mapControls.ApplyLimits(_mapRules, good => rawResources.First(raw => raw.Good == good.Value).MaxClusters, cover);
        _mapControls.SetReadOnly(IsGuestView);
        _mapControls.ApplyDescriptions();
        _depositYieldRow.SetDescriptions(level => MatchSettingsDescriptions.DepositYield(matchRules, rawResources, (DepositYieldLevel)level));
    }

    private void OnEnvironmentChosen(int index) =>
        Choose(Presets.ApplyEnvironment(Settings, new DefinitionId(MatchConfig.AvailableEnvironments[index].Id)));
}
