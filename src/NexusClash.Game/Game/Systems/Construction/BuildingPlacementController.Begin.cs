using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Systems.Construction;

/// <summary>What begins the placement mode: a building to build, or one of the Side's own that folds up and opens, or is carried, where the player clicks.</summary>
public sealed partial class BuildingPlacementController
{
    private EntityId? _moving;

    /// <summary>True while the ghost stands for a building the Side already has.</summary>
    public bool IsMoving => _moving != null;

    /// <summary>True when that is one its crew packs and carries there, rather than one that folds up.</summary>
    public bool IsCarried { get; private set; }

    /// <summary>Lets the player pick where <paramref name="building"/> is to open; again for the same one stops that.</summary>
    public void BeginMove(BuildingView building)
    {
        System.ArgumentNullException.ThrowIfNull(building);
        MatchController? match = ActiveMatch;
        if (match?.Config?.Buildings.Find(building.Definition) is not BuildingDefinition definition || match.HasMatchEnded || match.IsSpectating)
        {
            return;
        }

        if (_moving == building.Id)
        {
            CancelPlacement();
            return;
        }

        StartPreview(match, definition, BuildRotations.Nearest(building.Yaw), building.Id);
    }

    public void BeginPlacement(DefinitionId type)
    {
        if (RoadTools.IsTool(type))
        {
            BeginRoad(type);
            return;
        }

        MatchController? match = ActiveMatch;
        MatchConfig? config = match?.Config;
        if ((config?.Buildings ?? BuildingCatalog.Default).Find(type) is not { Buildable: true } definition)
        {
            return;
        }

        if (match != null && (match.HasMatchEnded || match.IsSpectating))
        {
            return;
        }

        if (match?.ControlledSide is SideId side && RefusalFor(match, side, type) is string refusal)
        {
            CancelPlacement();
            PlacementRefusedAtCursor?.Invoke(refusal, GetViewport()?.GetMousePosition() ?? Vector2.Zero);
            return;
        }

        if (_isPlacing && !IsMoving && _activeBuildingType == type)
        {
            CancelPlacement();
            return;
        }

        StartPreview(match, definition, BuildRotation.Deg0, moving: null);
    }

    private void StartPreview(MatchController? match, BuildingDefinition definition, BuildRotation rotation, EntityId? moving)
    {
        ClearPreviewObject();
        PutRoadToolDown();

        _activeBuildingType = definition.DefinitionId;
        _previewState = PlacementPreviewState.Valid;
        _rotation = rotation;
        _isPlacing = true;
        _moving = moving;
        IsCarried = moving != null && definition.Expedition != null;

        float previewRange = 0f;
        if (definition.IsResourceStation)
        {
            previewRange = match?.Config?.ResourceStationDepositRange ?? 12f;
        }
        else if (definition.IsTurret)
        {
            previewRange = definition.WeaponRange;
        }
        else if (definition.Expedition is { } expedition)
        {
            previewRange = expedition.Reach + (Mathf.Min(definition.FootprintSize.X, definition.FootprintSize.Y) * 0.5f);
        }

        _previewObject = BuildingPlacementPreview.CreatePlacementPreview(_activeBuildingType, definition.FootprintSize, previewRange, out _previewRenderers);
        Node previewParent = match?.BuildingsContainer?.GetParent() ?? GetParent() ?? this;
        previewParent.AddChild(_previewObject);
        _previewObject.Visible = false;
        _gridOverlay = new BuildGridOverlay();
        previewParent.AddChild(_gridOverlay.Root);
        _gridOverlay.Hide();

        PlacementModeChanged?.Invoke(true, _activeBuildingType);
    }

    private bool TryConfirmMove(MatchController match, Vector2 screenPos)
    {
        if (!_lastValidation.IsValid || _moving is not EntityId building)
        {
            PlacementRefusedAtCursor?.Invoke(_lastValidation.Message, screenPos);
            return false;
        }

        _pendingPlacementScreenPos = screenPos;
        SideId side = match.LocalSide;
        DefinitionId type = _activeBuildingType;
        PlacementValidationResult asked = _lastValidation;
        match.Submit(
            IsCarried ? MatchOrder.MoveLaboratory(side, building, asked.Placement) : MatchOrder.MoveBuilding(side, building, asked.Placement),
            outcome => ApplyPlacementOutcome(BuildingPlacementService.ResultOf(match, side, type, outcome, asked.PlacementPosition, asked.Placement), keepPlacing: false));
        return true;
    }
}
