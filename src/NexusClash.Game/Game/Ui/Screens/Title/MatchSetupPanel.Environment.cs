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
/// controls offer, so picking one refits the Map settings, and the Map presets apply to whichever is picked.
/// With only one Environment the row is disabled but still says what it is.
/// </summary>
public sealed partial class MatchSetupPanel
{
    [Export] private MatchDropdownRow _environmentRow = null!;

    /// <summary>The Environment the Map controls, their limits and the preview are set to.</summary>
    private DefinitionId? _shownEnvironment;
    private MapGenerationRules? _mapRules;

    public MatchDropdownRow EnvironmentRow => _environmentRow;

    private void ShowEnvironmentChoices()
    {
        _environmentRow.SetItems([.. MatchConfig.AvailableEnvironments.Select(environment => environment.DisplayName)]);
        _environmentRow.SetDescriptions(index => MatchSettingsDescriptions.Environment(MatchConfig.AvailableEnvironments[index]));
        _environmentRow.SetReadOnly(IsGuestView || MatchConfig.AvailableEnvironments.Count < 2);
    }

    /// <summary>Selects the Environment and, when it changed, sets the Map controls and the preview to it.</summary>
    private void RefreshEnvironmentRow()
    {
        _environmentRow.Select(MatchConfig.AvailableEnvironments.ToList().FindIndex(environment => environment.Id == Settings.Environment.Value));
        if (_shownEnvironment == Settings.Environment)
        {
            return;
        }

        _shownEnvironment = Settings.Environment;
        MatchRulesResource matchRules = MatchConfig.LoadDefaultRules();
        var config = MatchConfig.FromRules(matchRules);
        config.Environment = Settings.Environment;
        EnvironmentDefinition environment = config.PlayedEnvironment;
        _mapRules = MapGenerationRules.FromConfig(config);
        _preview.SetRules(_mapRules);
        _mapControls.ApplyLimits(_mapRules, environment.MaxClustersOf);
        _mapControls.SetReadOnly(IsGuestView);
        _mapControls.ApplyDescriptions();
        _depositYieldRow.SetDescriptions(level => MatchSettingsDescriptions.DepositYield(matchRules, environment, (DepositYieldLevel)level));
    }

    private void OnEnvironmentChosen(int index) =>
        Choose(Presets.ApplyEnvironment(Settings, new DefinitionId(MatchConfig.AvailableEnvironments[index].Id)));
}
