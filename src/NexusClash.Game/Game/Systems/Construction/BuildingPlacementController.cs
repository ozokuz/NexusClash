using System;
using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.World;

namespace NexusClash.Systems.Construction;

/// <summary>
/// Manages the player's building placement preview, live validation feedback,
/// left-click confirmation, Shift multi-place, and right-click / Esc cancellation.
/// The ghost snaps to the Build grid cells under the cursor, turns a quarter with R and stands
/// over a local grid overlay tinting each cell free or blocked (ADR 0014).
/// </summary>
public sealed partial class BuildingPlacementController : Node
{
    private Camera3D? _mainCamera;
    [Export] private MatchController? _matchController;

    private bool _isPlacing;
    private DefinitionId _activeBuildingType;
    private Node3D? _previewObject;
    private MeshInstance3D[]? _previewRenderers;
    private BuildGridOverlay? _gridOverlay;
    private readonly List<BuildGridOverlayCell> _overlayCells = new();
    private BuildRotation _rotation;
    private Vector3 _lastGroundPoint;
    private Vector2 _lastScreenPos;
    private PlacementValidationResult _lastValidation;
    private bool _hasGroundPoint;
    private PlacementPreviewState _previewState = PlacementPreviewState.Valid;
    private Vector2 _pendingPlacementScreenPos;

    public event Action<bool, DefinitionId>? PlacementModeChanged;
    public event Action<string, Vector2>? CursorMessageShown;
    public event Action<bool>? CursorMessageHidden;
    public event Action<string, Vector2>? PlacementRefusedAtCursor;

    public bool IsPlacing => _isPlacing;
    public DefinitionId ActiveBuildingType => _activeBuildingType;
    public PlacementValidationResult LastValidation => _lastValidation;
    /// <summary>The ghost's tint after the last preview update (amber = waiting for goods).</summary>
    public PlacementPreviewState PreviewState => _previewState;
    /// <summary>The ghost's root (null when not placing). For verifiers.</summary>
    public Node3D? PreviewObject => _previewObject;

    /// <summary>The quarter turn the ghost is placed with; back to none for each new placement.</summary>
    public BuildRotation Rotation => _rotation;

    /// <summary>The Build grid drawn under the ghost (null when not placing). For verifiers.</summary>
    public BuildGridOverlay? GridOverlay => _gridOverlay;

    private MatchController? ActiveMatch => _matchController ?? MatchController.FindFor(this);

    /// <summary>
    /// What the Stockpile still lacks for the building being placed ("12 Ore",
    /// "5 Wood and 12 Ore"); empty when not placing or when the cost is covered.
    /// Independent of the spot under the cursor.
    /// </summary>
    public string MissingGoods
    {
        get
        {
            if (!_isPlacing)
            {
                return string.Empty;
            }

            MatchController? match = ActiveMatch;
            SideId localSide = match != null ? match.LocalSide : SideId.Cyan;
            if (match == null || match.Config == null)
            {
                return string.Empty;
            }

            return match.Config.Goods.FormatMissing(match.Config.GetBuildingCost(_activeBuildingType), match.LastView?.SideOf(localSide)?.Goods ?? default);
        }
    }

    /// <summary>True while placing a building the Stockpile can't pay for yet.</summary>
    public bool IsWaitingForGoods => !string.IsNullOrEmpty(MissingGoods);

    public void ConfigureReferences(Camera3D? cam, MatchController? match = null)
    {
        if (cam != null)
        {
            _mainCamera = cam;
        }

        if (match != null)
        {
            _matchController = match;
        }
    }

    public override void _ExitTree()
    {
        ClearPreviewObject();
    }

    public override void _Process(double delta)
    {
        MatchController? match = ActiveMatch;
        if (match != null && match.HasMatchEnded)
        {
            if (_isPlacing)
            {
                CancelPlacement();
            }
            return;
        }

        if (!_isPlacing || _mainCamera == null || !IsInsideTree())
        {
            return;
        }

        Viewport? viewport = GetViewport();
        if (viewport == null)
        {
            return;
        }

        bool overHud = viewport.GuiGetHoveredControl() != null;
        if (overHud)
        {
            if (_previewObject != null && GodotObject.IsInstanceValid(_previewObject))
            {
                _previewObject.Visible = false;
            }
            _gridOverlay?.Hide();
            ClearMarks();
            CursorMessageHidden?.Invoke(false);
            return;
        }

        Vector2 mousePos = viewport.GetMousePosition();
        UpdatePreviewAtScreenPoint(mousePos);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        MatchController? match = ActiveMatch;
        if (match != null && match.HasMatchEnded)
        {
            if (_isPlacing)
            {
                CancelPlacement();
            }
            return;
        }

        if (!_isPlacing)
        {
            return;
        }

        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            if (keyEvent.Keycode == Key.Escape)
            {
                CancelPlacement();
                GetViewport()?.SetInputAsHandled();
            }
            else if (keyEvent.Keycode == ControlBindings.RotatePlacement)
            {
                RotatePlacement();
                GetViewport()?.SetInputAsHandled();
            }
            return;
        }

        if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed)
        {
            if (mouseButton.ButtonIndex == MouseButton.Right)
            {
                CancelPlacement();
                GetViewport()?.SetInputAsHandled();
                return;
            }

            if (mouseButton.ButtonIndex == MouseButton.Left)
            {
                Viewport? viewport = GetViewport();
                if (viewport != null && viewport.GuiGetHoveredControl() != null)
                {
                    return;
                }

                if (_mainCamera != null)
                {
                    UpdatePreviewAtScreenPoint(mouseButton.Position);
                }

                TryConfirmPlacement(mouseButton.Position, mouseButton.ShiftPressed);
                viewport?.SetInputAsHandled();
            }
            return;
        }

        if (@event is InputEventMouseMotion mouseMotion && _mainCamera != null)
        {
            Viewport? viewport = GetViewport();
            if (viewport != null && viewport.GuiGetHoveredControl() != null)
            {
                return;
            }

            UpdatePreviewAtScreenPoint(mouseMotion.Position);
        }
    }

    public void BeginPlacement(DefinitionId type)
    {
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

        if (match != null && match.OwnerOf(match.LocalSide) != match.LocalSide)
        {
            CancelPlacement();
            PlacementRefusedAtCursor?.Invoke("A Branch builds nothing new", GetViewport()?.GetMousePosition() ?? Vector2.Zero);
            return;
        }

        if (match?.ControlledSide is SideId side
            && BuildingPlacementService.IsAtBuildingLimit(match, side, type, out string limitMessage))
        {
            CancelPlacement();
            PlacementRefusedAtCursor?.Invoke(limitMessage, GetViewport()?.GetMousePosition() ?? Vector2.Zero);
            return;
        }

        if (_isPlacing && _activeBuildingType == type)
        {
            CancelPlacement();
            return;
        }

        ClearPreviewObject();

        _activeBuildingType = type;
        _previewState = PlacementPreviewState.Valid;
        _rotation = BuildRotation.Deg0;
        _isPlacing = true;

        float previewRange = 0f;
        if (definition.IsResourceStation)
        {
            previewRange = config != null ? config.ResourceStationDepositRange : 12f;
        }
        else if (definition.IsTurret)
        {
            previewRange = definition.WeaponRange;
        }

        _previewObject = BuildingPlacementPreview.CreatePlacementPreview(type, definition.FootprintSize, previewRange, out _previewRenderers);
        Node previewParent = match?.BuildingsContainer?.GetParent() ?? GetParent() ?? this;
        previewParent.AddChild(_previewObject);
        _previewObject.Visible = false;
        _gridOverlay = new BuildGridOverlay();
        previewParent.AddChild(_gridOverlay.Root);
        _gridOverlay.Hide();

        PlacementModeChanged?.Invoke(true, _activeBuildingType);
    }

    /// <summary>Turns the ghost a quarter turn and re-validates it where it stands (the R key).</summary>
    public void RotatePlacement()
    {
        if (!_isPlacing)
        {
            return;
        }

        _rotation = _rotation.Next();
        if (_hasGroundPoint)
        {
            UpdatePreviewAtGroundPoint(_lastGroundPoint, _lastScreenPos);
        }
    }

    public bool TryCancelPlacement()
    {
        if (!_isPlacing)
        {
            return false;
        }

        CancelPlacement();
        return true;
    }

    public void CancelPlacement()
    {
        if (!_isPlacing && _previewObject == null)
        {
            return;
        }

        _isPlacing = false;
        _hasGroundPoint = false;
        SetsStake = false;
        ClearPreviewObject();
        CursorMessageHidden?.Invoke(true);
        PlacementModeChanged?.Invoke(false, _activeBuildingType);
    }

    private void UpdatePreviewAtScreenPoint(Vector2 screenPos)
    {
        if (_mainCamera == null || !_mainCamera.IsInsideTree())
        {
            return;
        }

        if (!PlayerWorldPicking.TryIntersectGround(_mainCamera, screenPos, ActiveMatch?.Map?.Terrain, out Vector3 groundPoint))
        {
            _hasGroundPoint = false;
            if (_previewObject != null && GodotObject.IsInstanceValid(_previewObject))
            {
                _previewObject.Visible = false;
            }
            _gridOverlay?.Hide();
            ClearMarks();
            CursorMessageHidden?.Invoke(false);
            return;
        }

        UpdatePreviewAtGroundPoint(groundPoint, screenPos);
    }

    private void UpdatePreviewAtGroundPoint(Vector3 groundPoint, Vector2 screenPos)
    {
        _hasGroundPoint = true;
        _lastGroundPoint = groundPoint;
        _lastScreenPos = screenPos;

        MatchController? match = ActiveMatch;
        SideId localSide = match != null ? match.LocalSide : SideId.Cyan;
        SetsStake = StakePlacement.IsNeeded(match, localSide, _activeBuildingType, groundPoint, _rotation);
        _lastValidation = BuildingPlacementService.ValidatePlacement(
            localSide, _activeBuildingType, groundPoint, match, _rotation, SetsStake ? PlacementPurpose.Stake : PlacementPurpose.Site);
        MarkUnitsToMove(match, _lastValidation.UnitsToMove);

        // Cost is checked last, so InsufficientResources means the spot itself is fine:
        // the ghost turns amber and the hint chip says what it waits for (no cursor box,
        // so the message isn't shown twice). Any other failure is about the spot: red
        // ghost and the reason next to the cursor.
        _previewState = _lastValidation.IsValid
            ? PlacementPreviewState.Valid
            : _lastValidation.Reason == PlacementRejection.InsufficientResources
                ? PlacementPreviewState.WaitingForGoods
                : PlacementPreviewState.Invalid;

        if (_previewObject != null && GodotObject.IsInstanceValid(_previewObject))
        {
            _previewObject.Visible = true;
            _previewObject.GlobalPosition = _lastValidation.PlacementPosition;
            _previewObject.Rotation = new Vector3(0f, _rotation.Yaw(), 0f);
            BuildingPlacementPreview.SetPreviewState(_previewRenderers, _previewState);
        }

        ShowGridOverlay(match, localSide);
        ShowNeighbours(match, localSide);
        SiteRecipe = SiteRecipeOf(match);

        if (_previewState == PlacementPreviewState.Invalid)
        {
            CursorMessageShown?.Invoke(_lastValidation.Message, screenPos);
        }
        else
        {
            CursorMessageHidden?.Invoke(false);
        }
    }

    /// <summary>
    /// Moves the ghost to <paramref name="groundPoint"/> (cursor at <paramref name="screenPos"/>)
    /// and re-validates, as the game does every frame. For verifiers.
    /// </summary>
    public void UpdatePreviewAt(Vector3 groundPoint, Vector2 screenPos)
    {
        if (!_isPlacing)
        {
            return;
        }

        UpdatePreviewAtGroundPoint(groundPoint, screenPos);
    }

    /// <summary>
    /// A placement click at <paramref name="groundPoint"/> (cursor at <paramref name="screenPos"/>),
    /// as if the pointer were there; <paramref name="keepPlacing"/> = Shift held. For
    /// verifiers; the game uses the mouse.
    /// </summary>
    public bool TryConfirmPlacementAt(Vector3 groundPoint, Vector2 screenPos, bool keepPlacing = false)
    {
        if (!_isPlacing)
        {
            return false;
        }

        UpdatePreviewAtGroundPoint(groundPoint, screenPos);
        return TryConfirmPlacement(screenPos, keepPlacing);
    }

    private bool TryConfirmPlacement(Vector2 screenPos, bool keepPlacing)
    {
        if (!_hasGroundPoint)
        {
            PlacementRefusedAtCursor?.Invoke("Unbuildable ground", screenPos);
            return false;
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return false;
        }

        MatchController? match = ActiveMatch;
        if (SetsStake && match != null)
        {
            return TryConfirmStake(match, screenPos, keepPlacing);
        }

        if (lan != null && lan.IsLanGuest && match != null)
        {
            // Until the Host's first view arrives the Guest knows no Build grid cell to name.
            if (match.LastView == null)
            {
                PlacementRefusedAtCursor?.Invoke(_lastValidation.Message, screenPos);
                return false;
            }

            // The Guest can't check the Host's match, so the order goes as is and its outcome decides.
            _pendingPlacementScreenPos = screenPos;
            SideId side = match.LocalSide;
            DefinitionId type = _activeBuildingType;
            Vector3 position = _lastValidation.PlacementPosition;
            BuildPlacement placement = _lastValidation.Placement;
            match.Submit(MatchOrders.PlaceBuilding(side, type, placement), outcome =>
                ApplyPlacementOutcome(BuildingPlacementService.ResultOf(match, side, type, outcome, position, placement), keepPlacing));
            return true;
        }

        SideId localSide = match != null ? match.LocalSide : SideId.Cyan;
        if (BuildingPlacementService.TryPlaceBuilding(
            localSide,
            _activeBuildingType,
            _lastValidation.PlacementPosition,
            out PlacementValidationResult result,
            match,
            _rotation))
        {
            NexusClashAudio.PlayCue(this, AudioCue.Build);
            if (keepPlacing)
            {
                // Shift: stay in placement mode; the next preview update re-validates
                // (the spot just taken now reads "Blocked by building").
                PlacementModeChanged?.Invoke(true, _activeBuildingType);
            }
            else
            {
                CancelPlacement();
            }
            return true;
        }

        // Refused: keep the preview active, leave the Stockpile intact, flash the
        // cursor box with the reason (no second message box).
        _lastValidation = result;
        ClearMarks();
        _previewState = result.Reason == PlacementRejection.InsufficientResources
            ? PlacementPreviewState.WaitingForGoods
            : PlacementPreviewState.Invalid;
        BuildingPlacementPreview.SetPreviewState(_previewRenderers, _previewState);
        string reason = string.IsNullOrEmpty(result.Message) ? "Cannot place here" : result.Message;
        PlacementRefusedAtCursor?.Invoke(reason, screenPos);
        return false;
    }

    /// <summary>
    /// Applies the outcome of a LAN Guest's placement order, or of anyone's Order to set a stake, as the match gave it.
    /// Accepted clears placement mode (unless Shift-kept); refused shows the cursor
    /// reason, leaves the Stockpile intact, and keeps the placement preview active.
    /// </summary>
    public void ApplyPlacementOutcome(PlacementValidationResult result, bool keepPlacing)
    {
        if (result.IsValid)
        {
            if (!_isPlacing)
            {
                return;
            }

            NexusClashAudio.PlayCue(this, AudioCue.Build);
            if (keepPlacing)
            {
                PlacementModeChanged?.Invoke(true, _activeBuildingType);
            }
            else
            {
                CancelPlacement();
            }
            return;
        }

        if (!_isPlacing)
        {
            return;
        }

        _lastValidation = result;
        ClearMarks();
        _previewState = result.Reason == PlacementRejection.InsufficientResources
            ? PlacementPreviewState.WaitingForGoods
            : PlacementPreviewState.Invalid;
        if (_previewRenderers != null)
        {
            BuildingPlacementPreview.SetPreviewState(_previewRenderers, _previewState);
        }

        string displayReason = string.IsNullOrEmpty(result.Message) ? "Cannot place here" : result.Message;
        PlacementRefusedAtCursor?.Invoke(displayReason, _pendingPlacementScreenPos);
    }

    /// <summary>
    /// Draws the Build grid round the checked placement: the footprint's cells and a ring of one cell
    /// round them, each tinted by whether that cell alone is free for <paramref name="side"/>.
    /// </summary>
    private void ShowGridOverlay(MatchController? match, SideId side)
    {
        if (_gridOverlay == null || match?.Config == null || !match.IsInitialized)
        {
            _gridOverlay?.Hide();
            return;
        }

        BuildGrid grid = match.Simulation?.BuildGrid ?? BuildGrid.For(match.StartSettings());
        MapTerrain? terrain = match.Map?.Terrain;
        Vector2I footprintCells = match.Config.Buildings.Find(_activeBuildingType)?.FootprintCells ?? Vector2I.One;
        (int cellsX, int cellsZ) = BuildGrid.CellsOf(footprintCells.X, footprintCells.Y, _rotation);
        BuildPlacement placement = _lastValidation.Placement;
        _overlayCells.Clear();
        for (int z = placement.GridZ - 1; z <= placement.GridZ + cellsZ; z++)
        {
            for (int x = placement.GridX - 1; x <= placement.GridX + cellsX; x++)
            {
                System.Numerics.Vector3 center = grid.CellCenter(x, z);
                if (terrain != null)
                {
                    center = terrain.OnGround(center);
                }

                bool isFootprint = x >= placement.GridX && x < placement.GridX + cellsX && z >= placement.GridZ && z < placement.GridZ + cellsZ;
                bool isFree = BuildingPlacementService.CheckCell(side, _activeBuildingType, x, z, match) == PlacementRejection.None;
                _overlayCells.Add(new BuildGridOverlayCell(center.ToGodot(), isFootprint, isFree));
            }
        }

        _gridOverlay.Show(_overlayCells);
    }

    /// <summary>
    /// Hides the ghost and queues it for deletion. Never frees it at once: placement can be
    /// cancelled while the match scene leaves the tree (the match ends as its HQs go), when the
    /// ghost's parent is busy removing children and can neither remove nor free it.
    /// </summary>
    private void ClearPreviewObject()
    {
        if (_previewObject != null && GodotObject.IsInstanceValid(_previewObject) && !_previewObject.IsQueuedForDeletion())
        {
            _previewObject.Visible = false;
            _previewObject.QueueFree();
        }
        _previewObject = null;
        _previewRenderers = null;
        ClearMarks();
        if (_gridOverlay != null && GodotObject.IsInstanceValid(_gridOverlay.Root) && !_gridOverlay.Root.IsQueuedForDeletion())
        {
            _gridOverlay.Root.Visible = false;
            _gridOverlay.Root.QueueFree();
        }
        _gridOverlay = null;
    }
}
