using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The Map settings controls of Match setup, authored in match_setup.tscn: a dropdown or a slider
/// for every Map setting, wherever the scene lays them out. <see cref="Display"/> shows a
/// <see cref="MapSettings"/>; a change by the player raises <see cref="Changed"/> with the new Map
/// settings. The generator rules set the limits of Width, Depth and Elevation, and <see cref="ApplyLimits"/> adds
/// one Cluster slider for each Raw resource they list.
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
    [Export] private Container _clusterRows = null!;
    [Export] private PackedScene _clusterRowScene = null!;
    [Export] private MatchSliderRow _starterClustersRow = null!;
    [Export] private MatchSliderRow _clusterSpreadRow = null!;
    [Export] private MatchDropdownRow _highGroundRow = null!;
    [Export] private MatchDropdownRow _fillDensityRow = null!;

    private readonly List<(RawResourceRules Raw, MatchSliderRow Row)> _clusters = [];
    private MapSettings? _shown;
    private string[]? _elevationLevelNames;
    private FillDefinition? _fill;
    private FillRecord? _fillRules;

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
    public MatchSliderRow StarterClustersRow => _starterClustersRow;
    public MatchSliderRow ClusterSpreadRow => _clusterSpreadRow;
    public MatchDropdownRow HighGroundRow => _highGroundRow;
    public MatchDropdownRow FillDensityRow => _fillDensityRow;

    /// <summary>The Cluster slider of <paramref name="good"/>, one of the Raw resources in the generator rules.</summary>
    public MatchSliderRow ClustersRow(DefinitionId good) => _clusters.First(c => c.Raw.Good == good).Row;

    private MatchDropdownRow[] Dropdowns => [_shapeRow, _elevationLevelsRow, _highGroundRow, _fillDensityRow];

    private MatchSliderRow[] Sliders =>
    [
        _widthRow, _depthRow, _elevationCoverageRow, _obstacleDensityRow, _obstacleBiasRow,
        _starterClustersRow, _clusterSpreadRow, .. _clusters.Select(c => c.Row)
    ];

    public override void _Ready()
    {
        _shapeRow.ItemChosen += index => Choose(Shown with { Shape = (MapShape)index });
        _elevationLevelsRow.ItemChosen += index => Choose(Shown with { ElevationLevels = index });
        _highGroundRow.ItemChosen += index => Choose(Shown with { PreferHighGround = index == 1 });
        _fillDensityRow.ItemChosen += index => Choose(Shown with { FillDensity = (FillDensity)index == _fillRules?.UsualDensity ? null : (FillDensity)index });
        _widthRow.ValueChosen += value => Choose(Shown with { Width = value });
        _depthRow.ValueChosen += value => Choose(Shown with { Depth = value });
        _elevationCoverageRow.ValueChosen += value => Choose(Shown with { ElevationCoverage = value });
        _obstacleDensityRow.ValueChosen += value => Choose(Shown with { ObstacleDensity = value });
        _obstacleBiasRow.ValueChosen += value => Choose(Shown with { ObstacleBias = value });
        _starterClustersRow.ValueChosen += value => Choose(Shown with { StarterClustersPerSide = value });
        _clusterSpreadRow.ValueChosen += value => Choose(Shown with { ClusterSpread = value / 100f });
    }

    /// <summary>
    /// Takes the Width, Depth and Elevation limits and the Raw resources to show from the
    /// generator rules, and the most Clusters to offer of each from <paramref name="maxClusters"/>. The Map is covered with
    /// <paramref name="fill"/>; null for open country, which has no density to choose.
    /// </summary>
    public void ApplyLimits(MapGenerationRules rules, Func<DefinitionId, int> maxClusters, FillDefinition? fill = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(maxClusters);
        _widthRow.SetRange(rules.MinMapSide, rules.MaxMapSide);
        _depthRow.SetRange(rules.MinMapSide, rules.MaxMapSide);
        _elevationCoverageRow.SetRange(0, rules.MaxElevationCoverage);
        _elevationLevelNames ??= _elevationLevelsRow.ItemNames;
        _elevationLevelsRow.SetItems(_elevationLevelNames[..(rules.MaxElevationLevels + 1)]);
        AddClusterRows(rules.RawResources, maxClusters);
        _fill = fill;
        _fillRules = rules.Fill;
        _fillDensityRow.Visible = fill != null;
        _fillDensityRow.SetOptionName(fill?.DisplayName ?? string.Empty);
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
        foreach ((RawResourceRules raw, MatchSliderRow row) in _clusters)
        {
            row.Display(map.ClustersOf(raw.Good));
        }

        _starterClustersRow.Display(map.StarterClustersPerSide);
        _clusterSpreadRow.Display((int)Math.Round(map.ClusterSpread * 100f));
        _highGroundRow.Select(map.PreferHighGround ? 1 : 0);
        _fillDensityRow.Select((int)(map.FillDensity ?? _fillRules?.UsualDensity ?? FillDensity.Dense));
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
        foreach ((RawResourceRules raw, MatchSliderRow row) in _clusters)
        {
            HighlightIf(row, previous.ClustersOf(raw.Good) != current.ClustersOf(raw.Good));
        }

        HighlightIf(_starterClustersRow, previous.StarterClustersPerSide != current.StarterClustersPerSide);
        HighlightIf(_clusterSpreadRow, !previous.ClusterSpread.Equals(current.ClusterSpread));
        HighlightIf(_highGroundRow, previous.PreferHighGround != current.PreferHighGround);
        HighlightIf(_fillDensityRow, previous.FillDensity != current.FillDensity);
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
        _highGroundRow.SetDescriptions(index => MapSettingsDescriptions.HighGround(index, NamesOf(raw => raw.PrefersHighGround)));
        if (_fill is { } fill && _fillRules is { } rules)
        {
            _fillDensityRow.SetDescriptions(index => MapSettingsDescriptions.Fill(fill, rules, (FillDensity)index));
        }

        _widthRow.SetDescription(MapSettingsDescriptions.Width);
        _depthRow.SetDescription(MapSettingsDescriptions.Depth);
        _elevationCoverageRow.SetDescription(MapSettingsDescriptions.ElevationCoverage);
        _obstacleDensityRow.SetDescription(MapSettingsDescriptions.ObstacleDensity);
        _obstacleBiasRow.SetDescription(MapSettingsDescriptions.ObstacleBias);
        foreach ((RawResourceRules raw, MatchSliderRow row) in _clusters)
        {
            row.SetDescription(MapSettingsDescriptions.Clusters(GoodCatalog.GetDisplayName(raw.Good), raw.FormsStarterClusters));
        }

        _starterClustersRow.SetDescription(MapSettingsDescriptions.StarterClusters(NamesOf(raw => raw.FormsStarterClusters)));
        _clusterSpreadRow.SetDescription(MapSettingsDescriptions.ClusterSpread);
    }

    /// <summary>One slider for each of <paramref name="rawResources"/>, replacing any already shown.</summary>
    private void AddClusterRows(IEnumerable<RawResourceRules> rawResources, Func<DefinitionId, int> maxClusters)
    {
        foreach ((_, MatchSliderRow row) in _clusters)
        {
            _clusterRows.RemoveChild(row);
            row.QueueFree();
        }

        _clusters.Clear();
        foreach (RawResourceRules raw in rawResources)
        {
            MatchSliderRow row = _clusterRowScene.Instantiate<MatchSliderRow>();
            row.Name = $"{raw.Good.Value.ToPascalCase()}ClustersRow";
            row.OptionName = $"{GoodCatalog.GetDisplayName(raw.Good)} Clusters";
            row.MaxValue = maxClusters(raw.Good);
            row.ValueChosen += value => Choose(Shown.WithClusters(raw.Good, value));
            _clusterRows.AddChild(row);
            _clusters.Add((raw, row));
        }

        string highGroundNames = NamesOf(raw => raw.PrefersHighGround);
        _highGroundRow.Visible = highGroundNames.Length > 0;
        _highGroundRow.SetOptionName($"{highGroundNames} on");
    }

    /// <summary>The Raw resources that <paramref name="matches"/>, in running text: "Wood and Ore".</summary>
    private string NamesOf(Func<RawResourceRules, bool> matches) =>
        MatchSettingsDescriptions.JoinList([.. _clusters.Where(c => matches(c.Raw)).Select(c => GoodCatalog.GetDisplayName(c.Raw.Good))]);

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
