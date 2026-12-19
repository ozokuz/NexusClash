using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The Map settings controls of Match setup, authored in match_setup.tscn: a dropdown or a slider
/// for every Map setting, wherever the scene lays them out. <see cref="Display"/> shows a
/// <see cref="MapSettings"/>; a change by the player raises <see cref="Changed"/> with the new Map
/// settings. Width and Depth take their limits from the generator rules.
/// </summary>
public sealed partial class MapSettingsControls : Node
{
    [Export] private MatchDropdownRow _shapeRow = null!;
    [Export] private MatchSliderRow _widthRow = null!;
    [Export] private MatchSliderRow _depthRow = null!;
    [Export] private MatchDropdownRow _elevationLevelsRow = null!;
    [Export] private MatchSliderRow _elevationCoverageRow = null!;
    [Export] private MatchSliderRow _obstacleDensityRow = null!;
    [Export] private MatchSliderRow _obstacleBiasRow = null!;
    [Export] private MatchSliderRow _woodClustersRow = null!;
    [Export] private MatchSliderRow _oreClustersRow = null!;
    [Export] private MatchSliderRow _crystalClustersRow = null!;
    [Export] private MatchSliderRow _starterClustersRow = null!;
    [Export] private MatchSliderRow _clusterSpreadRow = null!;
    [Export] private MatchDropdownRow _crystalHighGroundRow = null!;

    private MapSettings? _shown;

    /// <summary>The Map settings on show; the default (Standard) ones until <see cref="Display"/> is called.</summary>
    private MapSettings Shown => _shown ??= MatchSettings.Default.Map;

    /// <summary>Raised with the new Map settings when the player changes one of them.</summary>
    public event Action<MapSettings>? Changed;

    public MatchDropdownRow ShapeRow => _shapeRow;
    public MatchSliderRow WidthRow => _widthRow;
    public MatchSliderRow DepthRow => _depthRow;
    public MatchDropdownRow ElevationLevelsRow => _elevationLevelsRow;
    public MatchSliderRow ElevationCoverageRow => _elevationCoverageRow;
    public MatchSliderRow ObstacleDensityRow => _obstacleDensityRow;
    public MatchSliderRow ObstacleBiasRow => _obstacleBiasRow;
    public MatchSliderRow WoodClustersRow => _woodClustersRow;
    public MatchSliderRow OreClustersRow => _oreClustersRow;
    public MatchSliderRow CrystalClustersRow => _crystalClustersRow;
    public MatchSliderRow StarterClustersRow => _starterClustersRow;
    public MatchSliderRow ClusterSpreadRow => _clusterSpreadRow;
    public MatchDropdownRow CrystalHighGroundRow => _crystalHighGroundRow;

    private MatchDropdownRow[] Dropdowns => [_shapeRow, _elevationLevelsRow, _crystalHighGroundRow];

    private MatchSliderRow[] Sliders =>
    [
        _widthRow, _depthRow, _elevationCoverageRow, _obstacleDensityRow, _obstacleBiasRow,
        _woodClustersRow, _oreClustersRow, _crystalClustersRow, _starterClustersRow, _clusterSpreadRow
    ];

    public override void _Ready()
    {
        _shapeRow.ItemChosen += index => Choose(Shown with { Shape = (MapShape)index });
        _elevationLevelsRow.ItemChosen += index => Choose(Shown with { ElevationLevels = index });
        _crystalHighGroundRow.ItemChosen += index => Choose(Shown with { CrystalPrefersHighGround = index == 1 });
        _widthRow.ValueChosen += value => Choose(Shown with { Width = value });
        _depthRow.ValueChosen += value => Choose(Shown with { Depth = value });
        _elevationCoverageRow.ValueChosen += value => Choose(Shown with { ElevationCoverage = value });
        _obstacleDensityRow.ValueChosen += value => Choose(Shown with { ObstacleDensity = value });
        _obstacleBiasRow.ValueChosen += value => Choose(Shown with { ObstacleBias = value });
        _woodClustersRow.ValueChosen += value => Choose(Shown with { WoodClusters = value });
        _oreClustersRow.ValueChosen += value => Choose(Shown with { OreClusters = value });
        _crystalClustersRow.ValueChosen += value => Choose(Shown with { CrystalClusters = value });
        _starterClustersRow.ValueChosen += value => Choose(Shown with { StarterClustersPerSide = value });
        _clusterSpreadRow.ValueChosen += value => Choose(Shown with { ClusterSpread = value / 100f });
    }

    /// <summary>Takes the Width, Depth and Elevation coverage limits from the generator rules.</summary>
    public void ApplyLimits(MapGenerationRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _widthRow.SetRange(rules.MinMapSide, rules.MaxMapSide);
        _depthRow.SetRange(rules.MinMapSide, rules.MaxMapSide);
        _elevationCoverageRow.SetRange(0, rules.MaxElevationCoverage);
        Display(Shown);
    }

    /// <summary>Shows <paramref name="map"/> on every control without raising <see cref="Changed"/>.</summary>
    public void Display(MapSettings map)
    {
        ArgumentNullException.ThrowIfNull(map);
        _shown = map;
        _shapeRow.Select((int)map.Shape);
        _widthRow.Display(map.Width);
        // A Square ignores Depth: the row shows the Width it will use and can't be moved.
        _depthRow.Display(map.EffectiveDepth);
        _depthRow.SetInactive(map.Shape == MapShape.Square);
        _elevationLevelsRow.Select(map.ElevationLevels);
        _elevationCoverageRow.Display(map.ElevationCoverage);
        _obstacleDensityRow.Display(map.ObstacleDensity);
        _obstacleBiasRow.Display(map.ObstacleBias);
        _woodClustersRow.Display(map.WoodClusters);
        _oreClustersRow.Display(map.OreClusters);
        _crystalClustersRow.Display(map.CrystalClusters);
        _starterClustersRow.Display(map.StarterClustersPerSide);
        _clusterSpreadRow.Display((int)Math.Round(map.ClusterSpread * 100f));
        _crystalHighGroundRow.Select(map.CrystalPrefersHighGround ? 1 : 0);
    }

    public void SetReadOnly(bool readOnly)
    {
        foreach (MatchDropdownRow row in Dropdowns)
        {
            row.SetReadOnly(readOnly);
        }

        foreach (MatchSliderRow row in Sliders)
        {
            row.SetReadOnly(readOnly);
        }

        _depthRow.SetInactive(Shown.Shape == MapShape.Square);
    }

    /// <summary>Tints each row whose setting differs between <paramref name="previous"/> and <paramref name="current"/>.</summary>
    public void HighlightChanges(MapSettings previous, MapSettings current)
    {
        HighlightIf(_shapeRow, previous.Shape != current.Shape);
        HighlightIf(_widthRow, previous.Width != current.Width);
        HighlightIf(_depthRow, previous.EffectiveDepth != current.EffectiveDepth);
        HighlightIf(_elevationLevelsRow, previous.ElevationLevels != current.ElevationLevels);
        HighlightIf(_elevationCoverageRow, previous.ElevationCoverage != current.ElevationCoverage);
        HighlightIf(_obstacleDensityRow, previous.ObstacleDensity != current.ObstacleDensity);
        HighlightIf(_obstacleBiasRow, previous.ObstacleBias != current.ObstacleBias);
        HighlightIf(_woodClustersRow, previous.WoodClusters != current.WoodClusters);
        HighlightIf(_oreClustersRow, previous.OreClusters != current.OreClusters);
        HighlightIf(_crystalClustersRow, previous.CrystalClusters != current.CrystalClusters);
        HighlightIf(_starterClustersRow, previous.StarterClustersPerSide != current.StarterClustersPerSide);
        HighlightIf(_clusterSpreadRow, !previous.ClusterSpread.Equals(current.ClusterSpread));
        HighlightIf(_crystalHighGroundRow, previous.CrystalPrefersHighGround != current.CrystalPrefersHighGround);
    }

    public void ClearHighlights()
    {
        foreach (MatchDropdownRow row in Dropdowns)
        {
            row.ClearHighlight();
        }

        foreach (MatchSliderRow row in Sliders)
        {
            row.ClearHighlight();
        }
    }

    /// <summary>Adds a tooltip to every Map setting saying what it does.</summary>
    public void ApplyDescriptions()
    {
        _shapeRow.SetDescriptions(index => MapSettingsDescriptions.Shape((MapShape)index));
        _elevationLevelsRow.SetDescriptions(MapSettingsDescriptions.ElevationLevels);
        _crystalHighGroundRow.SetDescriptions(MapSettingsDescriptions.CrystalHighGround);
        _widthRow.SetDescription(MapSettingsDescriptions.Width);
        _depthRow.SetDescription(MapSettingsDescriptions.Depth);
        _elevationCoverageRow.SetDescription(MapSettingsDescriptions.ElevationCoverage);
        _obstacleDensityRow.SetDescription(MapSettingsDescriptions.ObstacleDensity);
        _obstacleBiasRow.SetDescription(MapSettingsDescriptions.ObstacleBias);
        _woodClustersRow.SetDescription(MapSettingsDescriptions.WoodClusters);
        _oreClustersRow.SetDescription(MapSettingsDescriptions.OreClusters);
        _crystalClustersRow.SetDescription(MapSettingsDescriptions.CrystalClusters);
        _starterClustersRow.SetDescription(MapSettingsDescriptions.StarterClusters);
        _clusterSpreadRow.SetDescription(MapSettingsDescriptions.ClusterSpread);
    }

    private void Choose(MapSettings map)
    {
        if (map == _shown)
        {
            return;
        }

        Display(map);
        Changed?.Invoke(map);
    }

    private static void HighlightIf(MatchDropdownRow row, bool changed)
    {
        if (changed)
        {
            row.Highlight();
        }
    }

    private static void HighlightIf(MatchSliderRow row, bool changed)
    {
        if (changed)
        {
            row.Highlight();
        }
    }
}
