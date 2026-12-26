using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.World;
using NexusClash.World;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The placement preview's neighbours: what the new building would get from those it touches, for the placing hint, and
/// over each of them what the two would do for and to each other. Read from the view, so a LAN Guest sees the same.
/// </summary>
public sealed partial class BuildingPlacementController
{
    private const float NeighbourLabelHeight = 1.4f;

    private readonly List<NeighbourLabel> _neighbourLabels = new();

    /// <summary>The forecast the preview shows; null while it shows none.</summary>
    public NeighbourForecast? Neighbours { get; private set; }

    /// <summary>What it and each building it would touch would do to each other in a mode with such rules, whoever owns that one.</summary>
    public ValueList<NeighbourEffect> NeighbourEffects { get; private set; } = [];

    /// <summary>The bonus the new building would get from its neighbours, for the placing hint. What a Match mode's own rules do is only on the labels: the hint has no room.</summary>
    public string NeighbourText { get; private set; } = string.Empty;

    /// <summary>The labels shown now, one over each neighbour.</summary>
    public IEnumerable<NeighbourLabel> NeighbourLabels => _neighbourLabels.Where(label => GodotObject.IsInstanceValid(label) && label.Visible);

    private void ShowNeighbours(MatchController? match, SideId side)
    {
        ClearNeighbours();
        if (_previewState == PlacementPreviewState.Invalid || match is not { LastView: MatchView view, Definitions: { } definitions, Config: { } config })
        {
            return;
        }

        System.Numerics.Vector3 at = _lastValidation.PlacementPosition.ToNumerics();
        MatchModeRecord mode = definitions.ModeOrDefault(config.Mode);
        NeighbourhoodRecord? rule = mode.Economy?.Neighbourhood;
        Neighbours = NeighbourForecast.Of(view, definitions, side, _activeBuildingType, at, _rotation) is { Neighbours.Count: > 0 } forecast ? forecast : null;
        NeighbourEffects = rule == null ? [] : NeighbourhoodForecast.Of(view, definitions, match.StartSettings(), side, _activeBuildingType, at, _rotation);
        NeighbourText = Ui.Hud.SelectionPanel.NeighbourText.Bonus(Neighbours?.Bonus, mode.IsCombatOff);

        int shown = 0;
        foreach (BuildingView building in view.Buildings)
        {
            List<string> lines = [];
            bool isGood = false;
            foreach (NeighbourGain gain in (Neighbours?.Neighbours ?? []).Where(gain => gain.Building == building.Id))
            {
                lines.Add(Ui.Hud.SelectionPanel.NeighbourText.Gain(gain, mode.IsCombatOff));
                isGood |= gain.Fits && lines[^1].Length > 0;
            }

            NeighbourEffect[] effects = [.. NeighbourEffects.Where(effect => effect.Building == building.Id)];
            lines.AddRange(effects.Select(effect => NeighbourhoodText.Of(effect, rule!, building.Side, config.Goods)));
            string text = string.Join("\n", lines.Where(line => line.Length > 0));
            if (text.Length > 0)
            {
                ShowLabel(shown++, building.Position.ToGodot() + (Vector3.Up * NeighbourLabelHeight), text, isGood || effects.Length > 0, effects.Any(effect => effect.IsBad));
            }
        }
    }

    private void ShowLabel(int index, Vector3 position, string text, bool isGood, bool isBad)
    {
        if (_previewObject == null || !GodotObject.IsInstanceValid(_previewObject))
        {
            return;
        }

        // The labels of an earlier ghost went with it.
        _neighbourLabels.RemoveAll(label => !GodotObject.IsInstanceValid(label) || label.GetParent() != _previewObject);
        while (_neighbourLabels.Count <= index)
        {
            _neighbourLabels.Add(NeighbourLabel.Create(_previewObject));
        }

        _neighbourLabels[index].ShowAt(position, text, isGood, isBad);
    }

    private void ClearNeighbours()
    {
        Neighbours = null;
        NeighbourEffects = [];
        NeighbourText = string.Empty;
        foreach (NeighbourLabel label in _neighbourLabels)
        {
            if (GodotObject.IsInstanceValid(label))
            {
                label.Visible = false;
            }
        }
    }

    /// <summary>Takes every mark the preview put on the match's Units and buildings off again.</summary>
    private void ClearMarks()
    {
        ClearUnitsToMove();
        ClearNeighbours();
        ClearDepotCircle();
        ClearPower();
        ClearChargeReach();
        LeeText = string.Empty;
        SiteRecipe = null;
    }
}
