using System;
using Godot;
using NexusClash.Match;
using NexusClash.World.MapGeneration;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The Map settings controls of Match setup, authored in match_setup.tscn: a dropdown or a slider
/// for every Map setting, wherever the scene lays them out. <see cref="Display"/> shows a
/// <see cref="MapSettings"/>; a change by the player raises <see cref="Changed"/> with the new Map
/// settings. Width and Depth take their limits from the generator rules.
/// </summary>
public sealed partial class MapSettingsControls : Node
{
    [Export] private MatchDropdownRow shapeRow = null!;
    [Export] private MatchSliderRow widthRow = null!;
    [Export] private MatchSliderRow depthRow = null!;
    [Export] private MatchDropdownRow elevationLevelsRow = null!;
    [Export] private MatchSliderRow elevationCoverageRow = null!;
    [Export] private MatchSliderRow obstacleDensityRow = null!;
    [Export] private MatchSliderRow obstacleBiasRow = null!;
    [Export] private MatchSliderRow woodClustersRow = null!;
    [Export] private MatchSliderRow oreClustersRow = null!;
    [Export] private MatchSliderRow crystalClustersRow = null!;
    [Export] private MatchSliderRow starterClustersRow = null!;
    [Export] private MatchSliderRow clusterSpreadRow = null!;
    [Export] private MatchDropdownRow crystalHighGroundRow = null!;

    private MapSettings? shown;

    /// <summary>The Map settings on show; the default (Standard) ones until <see cref="Display"/> is called.</summary>
    private MapSettings Shown => shown ??= MatchSettings.Default.Map;

    /// <summary>Raised with the new Map settings when the player changes one of them.</summary>
    public event Action<MapSettings>? Changed;

    public MatchDropdownRow ShapeRow => shapeRow;
    public MatchSliderRow WidthRow => widthRow;
    public MatchSliderRow DepthRow => depthRow;
    public MatchDropdownRow ElevationLevelsRow => elevationLevelsRow;
    public MatchSliderRow ElevationCoverageRow => elevationCoverageRow;
    public MatchSliderRow ObstacleDensityRow => obstacleDensityRow;
    public MatchSliderRow ObstacleBiasRow => obstacleBiasRow;
    public MatchSliderRow WoodClustersRow => woodClustersRow;
    public MatchSliderRow OreClustersRow => oreClustersRow;
    public MatchSliderRow CrystalClustersRow => crystalClustersRow;
    public MatchSliderRow StarterClustersRow => starterClustersRow;
    public MatchSliderRow ClusterSpreadRow => clusterSpreadRow;
    public MatchDropdownRow CrystalHighGroundRow => crystalHighGroundRow;

    private MatchDropdownRow[] Dropdowns => [shapeRow, elevationLevelsRow, crystalHighGroundRow];

    private MatchSliderRow[] Sliders =>
    [
        widthRow, depthRow, elevationCoverageRow, obstacleDensityRow, obstacleBiasRow,
        woodClustersRow, oreClustersRow, crystalClustersRow, starterClustersRow, clusterSpreadRow
    ];

    public override void _Ready()
    {
        shapeRow.ItemChosen += index => Choose(Shown with { Shape = (MapShape)index });
        elevationLevelsRow.ItemChosen += index => Choose(Shown with { ElevationLevels = index });
        crystalHighGroundRow.ItemChosen += index => Choose(Shown with { CrystalPrefersHighGround = index == 1 });
        widthRow.ValueChosen += value => Choose(Shown with { Width = value });
        depthRow.ValueChosen += value => Choose(Shown with { Depth = value });
        elevationCoverageRow.ValueChosen += value => Choose(Shown with { ElevationCoverage = value });
        obstacleDensityRow.ValueChosen += value => Choose(Shown with { ObstacleDensity = value });
        obstacleBiasRow.ValueChosen += value => Choose(Shown with { ObstacleBias = value });
        woodClustersRow.ValueChosen += value => Choose(Shown with { WoodClusters = value });
        oreClustersRow.ValueChosen += value => Choose(Shown with { OreClusters = value });
        crystalClustersRow.ValueChosen += value => Choose(Shown with { CrystalClusters = value });
        starterClustersRow.ValueChosen += value => Choose(Shown with { StarterClustersPerSide = value });
        clusterSpreadRow.ValueChosen += value => Choose(Shown with { ClusterSpread = value / 100f });
    }

    /// <summary>Takes the Width, Depth and Elevation coverage limits from the generator rules.</summary>
    public void ApplyLimits(MapGenerationRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        widthRow.SetRange(rules.MinMapSide, rules.MaxMapSide);
        depthRow.SetRange(rules.MinMapSide, rules.MaxMapSide);
        elevationCoverageRow.SetRange(0, rules.MaxElevationCoverage);
        Display(Shown);
    }

    /// <summary>Shows <paramref name="map"/> on every control without raising <see cref="Changed"/>.</summary>
    public void Display(MapSettings map)
    {
        ArgumentNullException.ThrowIfNull(map);
        shown = map;
        shapeRow.Select((int)map.Shape);
        widthRow.Display(map.Width);
        // A Square ignores Depth: the row shows the Width it will use and can't be moved.
        depthRow.Display(map.EffectiveDepth);
        depthRow.SetInactive(map.Shape == MapShape.Square);
        elevationLevelsRow.Select(map.ElevationLevels);
        elevationCoverageRow.Display(map.ElevationCoverage);
        obstacleDensityRow.Display(map.ObstacleDensity);
        obstacleBiasRow.Display(map.ObstacleBias);
        woodClustersRow.Display(map.WoodClusters);
        oreClustersRow.Display(map.OreClusters);
        crystalClustersRow.Display(map.CrystalClusters);
        starterClustersRow.Display(map.StarterClustersPerSide);
        clusterSpreadRow.Display((int)Math.Round(map.ClusterSpread * 100f));
        crystalHighGroundRow.Select(map.CrystalPrefersHighGround ? 1 : 0);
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

        depthRow.SetInactive(Shown.Shape == MapShape.Square);
    }

    /// <summary>Tints each row whose setting differs between <paramref name="previous"/> and <paramref name="current"/>.</summary>
    public void HighlightChanges(MapSettings previous, MapSettings current)
    {
        HighlightIf(shapeRow, previous.Shape != current.Shape);
        HighlightIf(widthRow, previous.Width != current.Width);
        HighlightIf(depthRow, previous.EffectiveDepth != current.EffectiveDepth);
        HighlightIf(elevationLevelsRow, previous.ElevationLevels != current.ElevationLevels);
        HighlightIf(elevationCoverageRow, previous.ElevationCoverage != current.ElevationCoverage);
        HighlightIf(obstacleDensityRow, previous.ObstacleDensity != current.ObstacleDensity);
        HighlightIf(obstacleBiasRow, previous.ObstacleBias != current.ObstacleBias);
        HighlightIf(woodClustersRow, previous.WoodClusters != current.WoodClusters);
        HighlightIf(oreClustersRow, previous.OreClusters != current.OreClusters);
        HighlightIf(crystalClustersRow, previous.CrystalClusters != current.CrystalClusters);
        HighlightIf(starterClustersRow, previous.StarterClustersPerSide != current.StarterClustersPerSide);
        HighlightIf(clusterSpreadRow, !previous.ClusterSpread.Equals(current.ClusterSpread));
        HighlightIf(crystalHighGroundRow, previous.CrystalPrefersHighGround != current.CrystalPrefersHighGround);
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
        shapeRow.SetDescriptions(index => MapSettingsDescriptions.Shape((MapShape)index));
        elevationLevelsRow.SetDescriptions(MapSettingsDescriptions.ElevationLevels);
        crystalHighGroundRow.SetDescriptions(MapSettingsDescriptions.CrystalHighGround);
        widthRow.SetDescription(MapSettingsDescriptions.Width);
        depthRow.SetDescription(MapSettingsDescriptions.Depth);
        elevationCoverageRow.SetDescription(MapSettingsDescriptions.ElevationCoverage);
        obstacleDensityRow.SetDescription(MapSettingsDescriptions.ObstacleDensity);
        obstacleBiasRow.SetDescription(MapSettingsDescriptions.ObstacleBias);
        woodClustersRow.SetDescription(MapSettingsDescriptions.WoodClusters);
        oreClustersRow.SetDescription(MapSettingsDescriptions.OreClusters);
        crystalClustersRow.SetDescription(MapSettingsDescriptions.CrystalClusters);
        starterClustersRow.SetDescription(MapSettingsDescriptions.StarterClusters);
        clusterSpreadRow.SetDescription(MapSettingsDescriptions.ClusterSpread);
    }

    private void Choose(MapSettings map)
    {
        if (map == shown)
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
